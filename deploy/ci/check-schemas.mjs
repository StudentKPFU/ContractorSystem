#!/usr/bin/env node
// Проверка контрактов событий в CI (F-04).
//
// Схемы:
//   1. Все *.schema.json в docs/events/contracts и contracts/ — валидный JSON, у каждой есть $id.
//   2. Раскладка повторяет $id: …/contracts/<путь>/<файл> ↔ <каталог>/<путь>/<файл>.
//   3. Ссылки $ref разрешаются относительно самого каталога схем.
//   4. Копия в contracts/ совпадает с источником, лишних схем нет.
//
// Манифест deploy/ci/contracts.yml (генерируется generate-contracts.mjs):
//   5. События совпадают с docs/events/catalog.md один в один.
//   6. Потребители манифеста совпадают с каталогом (секции «Потребители:» + Audit).
//   7. Каждая схема на диске соответствует ровно одному событию манифеста.
//   8. implemented: true — у события есть схема и в C# есть класс контракта
//      (src/Contracts/Contracts.Events); всё реализованное в коде помечено.
//
// Запуск из корня репозитория: node deploy/ci/check-schemas.mjs
// Зависимости — только стандартная библиотека Node.js.

import { readFileSync, existsSync, readdirSync } from 'node:fs';
import { join, relative, dirname, resolve } from 'node:path';

const root = process.cwd();
const sourceDir = join(root, 'docs', 'events', 'contracts');
const copyDir = join(root, 'contracts');
const catalogPath = join(root, 'docs', 'events', 'catalog.md');
const manifestPath = join(root, 'deploy', 'ci', 'contracts.yml');
const contractsProjectDir = join(root, 'src', 'Contracts', 'Contracts.Events');

const errors = [];
const fail = (message) => errors.push(message);

const isSchema = (path) => path.endsWith('.schema.json');

// ── Схемы ───────────────────────────────────────────────────────────────────

function walk(dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) =>
    entry.isDirectory() ? walk(join(dir, entry.name)) : [join(dir, entry.name)],
  );
}

function loadSchemas(dir, label) {
  const schemas = new Map();
  for (const file of walk(dir).filter(isSchema)) {
    const rel = relative(dir, file).split('\\').join('/');
    try {
      schemas.set(rel, JSON.parse(readFileSync(file, 'utf8')));
    } catch (error) {
      fail(`${label}/${rel}: не JSON — ${error.message}`);
    }
  }
  return schemas;
}

const idPath = (schema) => {
  if (typeof schema.$id !== 'string') return null;
  const marker = '/contracts/';
  const index = schema.$id.indexOf(marker);
  return index < 0 ? null : schema.$id.slice(index + marker.length);
};

const sources = loadSchemas(sourceDir, 'docs/events/contracts');
const copies = loadSchemas(copyDir, 'contracts');

if (sources.size === 0) fail(`Нет схем в ${relative(root, sourceDir)}`);

for (const [rel, schema] of sources) {
  const declared = idPath(schema);
  if (declared === null) fail(`docs/events/contracts/${rel}: нет $id вида …/contracts/<путь>`);
  else if (declared !== rel) fail(`docs/events/contracts/${rel}: $id «${declared}» не совпадает с раскладкой`);

  if (!copies.has(rel)) fail(`contracts/${rel}: нет копии схемы из docs/events/contracts`);
  else if (readFileSync(join(sourceDir, rel), 'utf8') !== readFileSync(join(copyDir, rel), 'utf8')) {
    fail(`contracts/${rel}: копия расходится с docs/events/contracts/${rel}`);
  }

  for (const ref of JSON.stringify(schema).matchAll(/"\$ref":"([^"#]+)"/g)) {
    if (!existsSync(resolve(dirname(join(sourceDir, rel)), ref[1]))) {
      fail(`docs/events/contracts/${rel}: ссылка ${ref[1]} не разрешается`);
    }
  }
}

for (const rel of copies.keys()) {
  if (!sources.has(rel)) fail(`contracts/${rel}: схема без источника в docs/events/contracts`);
}

// Событие, которое объявляет схема ($…allOf[1].properties.eventType.const).
const schemaEvent = (schema) => schema?.allOf?.[1]?.properties?.eventType?.const ?? null;

// ── Манифест ────────────────────────────────────────────────────────────────

if (!existsSync(manifestPath)) {
  fail('deploy/ci/contracts.yml не найден');
} else {
  const manifest = readFileSync(manifestPath, 'utf8');
  const catalog = readFileSync(catalogPath, 'utf8');

  // Грубый, но достаточный разбор плоского YAML: поля верхнего уровня и
  // вложенные списки.
  const sections = { consumers: {}, events: [] };
  let block = null;
  let topic = null;

  for (const line of manifest.split('\n')) {
    if (line === 'consumers:') { block = 'consumers'; topic = null; continue; }
    if (line === 'events:') { block = 'events'; continue; }
    if (block === 'consumers') {
      const name = line.match(/^ {2}([\w.-]+):$/);
      const item = line.match(/^ {4}- (.+)$/);
      if (name) { topic = name[1]; sections.consumers[topic] ??= []; }
      else if (item && topic) sections.consumers[topic].push(item[1]);
    } else if (block === 'events') {
      const entry = line.match(/^ {2}- event: (\w+)$/);
      const field = line.match(/^ {4}(topic|implemented): (\S+)$/);
      const item = line.match(/^ {6}- (.+)$/);
      if (entry) sections.events.push({ name: entry[1], consumers: [], schemas: [], implemented: false });
      const current = sections.events.at(-1);
      if (!current) continue;
      if (field) {
        if (field[1] === 'topic') current.topic = field[2];
        if (field[1] === 'implemented') current.implemented = field[2] === 'true';
      }
      if (item) {
        if (line.startsWith('      - ') && current._list === 'schemas') current.schemas.push(item[1]);
        else if (current._list === 'consumers') current.consumers.push(item[1]);
        else { current.consumers.push(item[1]); }
      }
      const list = line.match(/^ {4}(schemas|consumers):$/);
      if (list) current._list = list[1];
      if (field) current._list = null;
    }
  }

  const catalogEvents = [...catalog.matchAll(/^### `(\w+)` \(v\d+\)/gm)].map((m) => m[1]);
  const manifestEvents = sections.events.map((event) => event.name);

  for (const event of catalogEvents) {
    if (!manifestEvents.includes(event)) fail(`contracts.yml: событие ${event} из catalog.md не указано`);
  }
  for (const event of manifestEvents) {
    if (!catalogEvents.includes(event)) fail(`contracts.yml: событие ${event} отсутствует в catalog.md`);
  }

  // Потребители в манифесте должны совпадать с каталогом: секции
  // «Потребители:» плюс Audit Service во всех топиках (BR-AUD-02).
  const catalogConsumers = new Map();
  let eventSection = null;
  let inConsumers = false;
  for (const line of catalog.split('\n')) {
    const heading = line.match(/^## (.+ Service)$/);
    if (heading) {
      eventSection = heading[1].toLowerCase().replace(/ service$/, '').replace(/ /g, '');
      inConsumers = false;
      continue;
    }
    if (/^\*\*Потребители:\*\*/.test(line)) { inConsumers = true; continue; }
    if (inConsumers) {
      const item = line.match(/^- (.+ Service)/);
      if (item) {
        const service = item[1].toLowerCase().replace(/ service$/, '').replace(/ /g, '');
        catalogConsumers.set(eventSection, [...(catalogConsumers.get(eventSection) ?? []), service]);
        continue;
      }
      inConsumers = false;
    }
  }

  // Владелец топика из раздела «Топики» каталога: «| `topic` | Owner |».
  const topicOwners = new Map(
    [...catalog.matchAll(/^\| `([\w.-]+\.events)` \| ([^|]+) \|/gm)].map((m) => [
      m[1],
      m[2].trim().toLowerCase().replace(/ service$/, '').replace(/ /g, ''),
    ]),
  );

  const knownServices = new Set([...catalogConsumers.values()].flat().concat(['audit']));

  for (const event of sections.events) {
    const owner = topicOwners.get(event.topic);
    const expected = [...new Set([...(catalogConsumers.get(owner) ?? []), 'audit'])].sort();
    const actual = [...event.consumers].sort();
    if (JSON.stringify(actual) !== JSON.stringify(expected)) {
      fail(`contracts.yml: ${event.name} — потребители [${actual.join(', ')}] не совпадают с каталогом [${expected.join(', ')}]`);
    }
    for (const consumer of actual) {
      if (!knownServices.has(consumer)) fail(`contracts.yml: ${event.name} — неизвестный потребитель «${consumer}»`);
    }
  }

  // Реализованные контракты: схема и C#-класс.
  const contractSources = walk(contractsProjectDir)
    .filter((file) => file.endsWith('.cs'))
    .map((file) => readFileSync(file, 'utf8'))
    .join('\n');

  for (const event of sections.events.filter((entry) => entry.implemented)) {
    if (event.schemas.length === 0) fail(`contracts.yml: ${event.name} — implemented, но schemas пуст`);
    for (const schema of event.schemas) {
      if (!sources.has(schema) && !copies.has(schema)) fail(`contracts.yml: ${event.name} — схема contracts/${schema} не найдена`);
    }
    if (!new RegExp(`\\b${event.name}V\\d+\\b`).test(contractSources)) {
      fail(`contracts.yml: ${event.name} — implemented, но в Contracts.Events нет класса ${event.name}V<n>`);
    }
  }

  // Каждая схема должна относиться к событию, которое её объявляет в манифесте.
  const declaredSchemas = new Map();
  for (const event of sections.events) {
    for (const schema of event.schemas) {
      if (declaredSchemas.has(schema)) fail(`contracts.yml: схема ${schema} заявлена дважды`);
      declaredSchemas.set(schema, event.name);
    }
  }

  for (const [rel, schema] of sources) {
    if (schemaEvent(schema) === null) continue; // общая схема конверта, не событие
    const event = declaredSchemas.get(rel);
    if (event === undefined) {
      fail(`contracts.yml: схема ${rel} не заявлена ни у одного события`);
    } else if (schemaEvent(schema) !== event) {
      fail(`contracts.yml: схема ${rel} объявляет событие ${schemaEvent(schema)}, а манифест — ${event}`);
    }
  }

  // Всё, что реализовано в коде, должно быть помечено в манифесте.
  for (const match of contractSources.matchAll(/public static string EventType => EventTypeNames\.(\w+)/g)) {
    const entry = sections.events.find((event) => event.name === match[1]);
    if (entry && !entry.implemented) fail(`contracts.yml: ${match[1]} реализован в коде, но implemented: false`);
  }
}

if (errors.length > 0) {
  console.error(`Проверка контрактов не пройдена (${errors.length}):`);
  for (const error of errors) console.error(`  ✗ ${error}`);
  process.exit(1);
}

console.log(`Проверка контрактов пройдена: ${sources.size} схем, ${copies.size} копий.`);
