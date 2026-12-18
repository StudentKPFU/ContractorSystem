import { readFile, writeFile } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const diagramsDir = resolve(root, 'docs/diagrams/database');
const generatedDir = resolve(root, 'docs/generated');
const names = [
  'incident-service',
  'dispatch-service',
  'billing-service',
  'nsi-service',
  'file-storage-service',
  'audit-service',
  'notify-service',
];
const labels = [
  'Incident Service',
  'Dispatch Service',
  'Billing Service',
  'NSI Service',
  'File Storage Service',
  'Audit Service',
  'Notify Service',
];
const diagrams = await Promise.all(
  names.map((name) => readFile(resolve(diagramsDir, `${name}.mmd`), 'utf8')),
);

const html = `<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Схемы БД по сервисам</title>
<script src="https://cdn.jsdelivr.net/npm/mermaid@11/dist/mermaid.min.js"></script>
<style>
:root{color-scheme:dark;font-family:system-ui,-apple-system,sans-serif}
body{margin:0;background:#111318;color:#e8eaf0}
header{position:sticky;top:0;z-index:5;display:flex;align-items:center;gap:12px;padding:10px 16px;background:#20232b;border-bottom:1px solid #3b404b}
h1{font-size:16px;margin:0 16px 0 0}
select,button{border:1px solid #5b6473;border-radius:6px;padding:8px 10px;background:#303642;color:inherit;font:inherit}
button{cursor:pointer}
#status{color:#bac3d0;font-size:13px}
main{height:calc(100vh - 55px);overflow:auto;padding:18px;box-sizing:border-box}
#canvas svg{max-width:none;height:auto}
.error{color:#ff9e9e;white-space:pre-wrap}
</style></head>
<body>
<header><h1>Схемы БД по сервисам</h1><select id="pick">${labels.map((label, index) => `<option value="${index}">${label}</option>`).join('')}</select><span id="status">Загрузка…</span><button id="save">Скачать SVG</button></header>
<main><div id="canvas"></div></main>
<script>
const names=${JSON.stringify(names)};
const diagrams=${JSON.stringify(diagrams)};
mermaid.initialize({startOnLoad:false,theme:'dark',securityLevel:'loose'});
let svg='';
async function draw(){const i=Number(document.getElementById('pick').value);const c=document.getElementById('canvas');const s=document.getElementById('status');s.textContent='Рендеринг…';c.innerHTML='';
try{const r=await mermaid.render('db-'+i+'-'+Date.now(),diagrams[i]);svg=r.svg;c.innerHTML=svg;s.textContent='Готово';}catch(e){s.textContent='Ошибка Mermaid';c.innerHTML='<pre class="error"></pre>';c.querySelector('.error').textContent=String(e);}}
document.getElementById('pick').addEventListener('change',draw);
document.getElementById('save').addEventListener('click',()=>{if(!svg)return;const u=URL.createObjectURL(new Blob([svg],{type:'image/svg+xml'}));const a=document.createElement('a');a.href=u;a.download=names[Number(document.getElementById('pick').value)]+'.svg';a.click();URL.revokeObjectURL(u);});
draw();
</script></body></html>
`;

await writeFile(resolve(generatedDir, 'diagrams.html'), html, 'utf8');
console.log(`Generated docs/generated/diagrams.html from ${names.length} Mermaid diagrams.`);
