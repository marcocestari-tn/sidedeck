// Checks the language files in `locales/`: node tools/check-locales.mjs
// (Controlla i file di lingua: i messaggi sono in inglese perché lo usa chi aggiunge una lingua.)
//
// L'inglese (en.json) è il riferimento. Per ogni altra lingua dice quali testi mancano (si vedrebbero in inglese),
// quali sono di troppo, e dove segnaposto ({nome}) o segni (<b>, <a1>) non coincidono con l'inglese. Poi cerca nel
// codice le chiavi usate che non esistono in nessun file. Esce con 1 se trova un errore: una lingua incompleta è
// solo un avviso, perché quello che manca si prende dall'inglese.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, extname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const folder = join(root, 'locales');
const PLURALS = ['zero', 'one', 'two', 'few', 'many', 'other'];

function flatten(node, prefix, into) {
  for (const [name, value] of Object.entries(node)) {
    const key = prefix ? `${prefix}.${name}` : name;
    if (typeof value === 'string') into.set(key, value);
    else if (value && typeof value === 'object' && !Array.isArray(value)) {
      const names = Object.keys(value);
      // Le forme del plurale sono un testo solo: lingue diverse ne hanno un numero diverso.
      if ('other' in value && names.every((n) => PLURALS.includes(n) && typeof value[n] === 'string')) into.set(key, names.map((n) => value[n]).join('\n'));
      else flatten(value, key, into);
    } else into.set(key, null);
  }
  return into;
}

const marks = (text) => [...new Set(text.match(/\{[a-zA-Z]+\}|<\/?(?:b|a\d)>/g) ?? [])].sort().join(' ');

let errors = 0;
const fail = (text) => (errors++, console.log(`  ERROR    ${text}`));
const warn = (text) => console.log(`  warning  ${text}`);

const codes = readdirSync(folder).filter((f) => f.endsWith('.json')).map((f) => f.slice(0, -5));
const all = new Map();
for (const code of codes) {
  if (!/^[a-z]{2,3}(-[A-Za-z]{2,4})?$/.test(code)) {
    console.log(`${code}.json`);
    fail('the file name is not a language code (it, en, pt-BR…): SideDeck ignores it');
    continue;
  }
  try {
    all.set(code, flatten(JSON.parse(readFileSync(join(folder, `${code}.json`), 'utf8')), '', new Map()));
  } catch (e) {
    console.log(`${code}.json`);
    fail(`not valid JSON: ${e.message}`);
  }
}
const english = all.get('en');
if (!english) {
  console.log('locales/en.json, the reference, is missing.');
  process.exit(1);
}

for (const [code, texts] of all) {
  console.log(`${code}.json  (${texts.size} texts)`);
  if (!texts.get('$language')) fail('"$language" is missing: the name of the language, written in that language');
  for (const [key, value] of texts) {
    if (value === null) fail(`${key}: not a text`);
    else if (!english.has(key)) fail(`${key}: not in en.json`);
    else if (key !== '$language' && marks(value) !== marks(english.get(key))) fail(`${key}: placeholders or marks differ from English (“${marks(value)}” instead of “${marks(english.get(key))}”)`);
  }
  const missing = [...english.keys()].filter((key) => !texts.has(key));
  if (missing.length) warn(`${missing.length} texts missing (they will show in English): ${missing.slice(0, 8).join(', ')}${missing.length > 8 ? '…' : ''}`);
}

// Le chiavi usate nel codice: tr('…') e <Rich key="…"> nelle pagine, Texts.T("…") in C#, "@…" nelle ricette.
function files(dir, exts, into = []) {
  for (const name of readdirSync(dir)) {
    if (name === 'node_modules' || name === 'bin' || name === 'obj' || name === 'wwwroot') continue;
    const path = join(dir, name);
    if (statSync(path).isDirectory()) files(path, exts, into);
    else if (exts.includes(extname(name))) into.push(path);
  }
  return into;
}
const used = new Map();
const note = (key, where) => used.has(key) || used.set(key, where);
for (const path of files(join(root, 'web', 'src'), ['.svelte', '.ts'])) {
  const text = readFileSync(path, 'utf8');
  for (const m of text.matchAll(/\b(?:tr|has)\(\s*'([^'$]+)'/g)) note(m[1], path);
  for (const m of text.matchAll(/<Rich\s+key="([^"]+)"/g)) note(m[1], path);
}
for (const path of files(join(root, 'src'), ['.cs'])) for (const m of readFileSync(path, 'utf8').matchAll(/Texts\.T\(\s*"([^"{]+)"/g)) note(m[1], path);
for (const path of files(join(root, 'src', 'SideDeck.Service', 'Layouts'), ['.json'])) for (const m of readFileSync(path, 'utf8').matchAll(/"@([^"]+)"/g)) note(m[1], path);

console.log(`code  (${used.size} keys in use)`);
for (const [key, where] of used) if (!english.has(key)) fail(`${key}: used in ${where.slice(root.length + 1)} but not in en.json`);
// Chiavi costruite a pezzi nel codice (tr(`type.${nome}.label`)) non si riconoscono: quelle sotto questi prefissi non si segnalano.
const built = ['type.', 'action.', 'sensor.', 'refusal.', 'lib.', 'widget.'];
const unused = [...english.keys()].filter((key) => key !== '$language' && !used.has(key) && !built.some((p) => key.startsWith(p)));
if (unused.length) warn(`${unused.length} texts the code doesn't seem to use: ${unused.slice(0, 12).join(', ')}${unused.length > 12 ? '…' : ''}`);

console.log(errors ? `\n${errors} errors.` : '\nAll good.');
process.exit(errors ? 1 : 0);
