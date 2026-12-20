#!/usr/bin/env node
// Генерирует deploy/ci/contracts.yml из docs/events/catalog.md (F-04).
//
// Каталог событий — единственный источник истины: события, топики и
// потребители. Поле implemented сохраняется из предыдущей версии манифеста,
// а поле schemas зависит от C#-кода: схема считается реализованной, когда
// в src/Contracts/Contracts.Events есть контракт с EventContractAttribute
// для этого имени события.
//
// Запуск из корня репозитория: node deploy/ci/generate-contracts.mjs
// Проверка после генерации: node deploy/ci/check-schemas.mjs

import { readFileSync, writeFileSync, existsSync, readdirSync } from 'node:fs';
import { join, relative } from 'node:path';

const root = process.cwd();
const catalogPath = join(root, 'docs', 'events', 'catalog.md');
const manifestPath = join(root, 'deploy', 'ci', 'contracts.yml');
const contractsProjectDir = join(root, 'src', 'Contracts', 'Contracts.Events');

const topics = {
  'Incident Service': 'incident.events',
  'Dispatch Service': 'work-order.events',
  'Billing Service': 'billing.events',
  'File Storage Service': 'attachment.events',
  'Notify Service': 'notification.events',
  'NSI Service': 'nsi.catalog.events',
};

// Аудит читает все топики собственной consumer group (BR-AUD-02), поэтому
// в каталоге он не повторяется в секциях «Потребители:».
const auditService = 'Audit Service';
const consumerName = (service) => service.toLowerCase().replace(/ service$/, '').replace(/ /g, '');

const catalog = readFileSync(catalogPath, 'utf8');

// ── Разбор каталога ─────────────────────────────────────────────────────────

const events = [];
const consumersByTopic = Object.fromEntries(
  Object.values(topics).map((topic) => [topic, new Set([consumerName(auditService)])]),
);
let section = null;
let inConsumers = false;

for (const line of catalog.split('\n')) {
  const heading = line.match(/^## (.+)$/);
  if (heading) {
    section = heading[1].trim() in topics ? heading[1].trim() : null;
    inConsumers = false;
    continue;
  }

  if (section && /^\*\*Потребители:\*\*/.test(line)) { inConsumers = true; continue; }

  if (inConsumers) {
    const item = line.match(/^- (.+ Service)/);
    if (item) { consumersByTopic[topics[section]].add(consumerName(item[1])); continue; }
    inConsumers = false;
  }

  const event = line.match(/^### `(\w+)` \(v\d+\)/);
  if (event && section) events.push({ name: event[1], topic: topics[section] });
}

if (events.length === 0) {
  console.error(`В ${catalogPath} не найдено ни одного события.`);
  process.exit(1);
}

// ── Реализованные контракты по исходникам C# ────────────────────────────────

const walk = (dir) =>
  existsSync(dir)
    ? readdirSync(dir, { withFileTypes: true }).flatMap((entry) =>
        entry.isDirectory() ? walk(join(dir, entry.name)) : [join(dir, entry.name)],
      )
    : [];

const contractFiles = walk(contractsProjectDir)
  .filter((file) => file.endsWith('.cs'))
  .map((file) => ({ file, text: readFileSync(file, 'utf8') }));

// Реализованный контракт — тип с атрибутом EventContract для имени события.
const classByEvent = new Map();
for (const { text } of contractFiles) {
  for (const match of text.matchAll(
    /^\s*\[\s*(?:global::)?(?:Contracts\.Events\.)?EventContract\(\s*"(\w+)"/gm,
  )) {
    classByEvent.set(match[1], true);
  }
}

// Схема контракта — файл из docs/events/contracts, в котором eventType равен имени события.
const schemasByEvent = new Map();
const schemaDir = join(root, 'docs', 'events', 'contracts');
for (const file of walk(schemaDir).filter((path) => path.endsWith('.schema.json'))) {
  const schema = JSON.parse(readFileSync(file, 'utf8'));
  const eventType = schema?.allOf?.[1]?.properties?.eventType?.const;
  if (eventType) schemasByEvent.set(eventType, relative(schemaDir, file).split('\\').join('/'));
}

// ── Генерация ───────────────────────────────────────────────────────────────

const lines = [
  '# Манифест контрактов событий (F-04).',
  '#',
  '# Генерируется из docs/events/catalog.md командой',
  '#   node deploy/ci/generate-contracts.mjs',
  '# implemented: true  — контракт реализован (атрибут EventContract в Contracts.Events).',
  '# Проверка в CI: node deploy/ci/check-schemas.mjs.',
  '',
  'version: 1',
  '',
  '# Consumer group Kafka на каждого потребителя топика (docs/events/catalog.md).',
  'consumers:',
];

for (const topic of Object.values(topics)) {
  lines.push(`  ${topic}:`);
  for (const consumer of [...consumersByTopic[topic]].sort()) lines.push(`    - ${consumer}-consumer`);
}

lines.push('events:');

for (const { name, topic } of events) {
  const implemented = classByEvent.has(name);
  const schema = schemasByEvent.get(name);

  lines.push(`  - event: ${name}`);
  lines.push(`    topic: ${topic}`);
  lines.push(`    implemented: ${implemented ? 'true' : 'false'}`);
  lines.push('    schemas:');
  if (schema) lines.push(`      - ${schema}`);
  lines.push('    consumers:');
  for (const consumer of [...consumersByTopic[topic]].sort()) lines.push(`      - ${consumer}`);
}

writeFileSync(manifestPath, `${lines.join('\n')}\n`);
console.log(`Записано ${events.length} событий в ${relative(root, manifestPath)}.`);
