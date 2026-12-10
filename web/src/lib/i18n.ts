// I testi delle pagine, nella lingua scelta nelle Impostazioni. Stanno nei file di `locales/` alla radice del
// progetto, uno per lingua: gli stessi che leggono il servizio e il programma di supporto.
//
// La lingua si carica PRIMA di montare la pagina (`start`, chiamata da main.ts ed editor.ts), e quando cambia la
// pagina si ricarica: così `tr()` si può usare dappertutto, anche nelle tabelle scritte una volta sola in cima a un
// modulo, senza che niente debba accorgersi del cambio.

type Tree = { [key: string]: string | Tree };

/** Un file per lingua; ognuno diventa un pezzo a parte, scaricato solo se serve. */
const files = import.meta.glob<{ default: Tree }>('../../../locales/*.json');
const codes = Object.keys(files).map((path) => path.slice(path.lastIndexOf('/') + 1, -'.json'.length));

/** La lingua da cui si prende quello che manca nelle altre. */
const FALLBACK = 'en';
const STORED = 'sidedeck.language';
const PLURALS = ['zero', 'one', 'two', 'few', 'many', 'other'];

type Entry = string | Record<string, string>;
let texts = new Map<string, Entry>();
let english = new Map<string, Entry>();
let current = FALLBACK;
let plural = new Intl.PluralRules(FALLBACK);

function flatten(node: Tree, prefix: string, into: Map<string, Entry>) {
  for (const [name, value] of Object.entries(node)) {
    const key = prefix ? `${prefix}.${name}` : name;
    if (typeof value === 'string') into.set(key, value);
    else if (value && typeof value === 'object') {
      // Un oggetto fatto solo di forme del plurale («one», «other»…) è un testo solo, scelto col numero.
      const names = Object.keys(value);
      if ('other' in value && names.every((n) => PLURALS.includes(n) && typeof value[n] === 'string')) into.set(key, value as Record<string, string>);
      else flatten(value, key, into);
    }
  }
}

async function load(code: string): Promise<Map<string, Entry>> {
  const into = new Map<string, Entry>();
  const file = files[`../../../locales/${code}.json`];
  if (file) flatten((await file()).default, '', into);
  return into;
}

/** La lingua, tra quelle che ci sono, più vicina a quella chiesta: «it-IT» → «it»; altrimenti l'inglese. */
function nearest(code: string | null | undefined): string {
  if (!code) return FALLBACK;
  if (codes.includes(code)) return code;
  const base = code.split('-')[0].toLowerCase();
  return codes.includes(base) ? base : FALLBACK;
}

function stored(): string | null {
  try {
    return localStorage.getItem(STORED);
  } catch {
    return null;
  }
}

/**
 * Sceglie e carica la lingua: quella che dice il PC; se il PC non risponde, l'ultima usata su questo dispositivo;
 * se non c'è nemmeno quella, la lingua del browser.
 */
export async function start(): Promise<void> {
  let wanted = stored() ?? navigator.language;
  try {
    const stop = new AbortController();
    const timer = setTimeout(() => stop.abort(), 3000);
    const res = await fetch('/api/session', { cache: 'no-store', signal: stop.signal });
    clearTimeout(timer);
    const said = res.ok ? (await res.json()).language : null;
    if (typeof said === 'string') wanted = said;
  } catch {
    /* PC non raggiungibile: vale l'ultima lingua usata */
  }
  current = nearest(wanted);
  [english, texts] = await Promise.all([load(FALLBACK), current === FALLBACK ? Promise.resolve(null) : load(current)]).then(([en, mine]) => [en, mine ?? en]);
  try {
    plural = new Intl.PluralRules(current);
  } catch {
    plural = new Intl.PluralRules(FALLBACK);
  }
  document.documentElement.lang = current;
  try {
    localStorage.setItem(STORED, current);
  } catch {
    /* senza memoria locale si richiede ogni volta al PC */
  }
}

/** Il PC dice che lingua è in uso (all'apertura del collegamento e a ogni cambio): se non è questa, si ricarica. */
export function follow(code: unknown) {
  if (typeof code !== 'string' || !codes.includes(code) || code === current) return;
  try {
    localStorage.setItem(STORED, code);
  } catch {
    /* si richiede al PC al prossimo avvio */
  }
  location.reload();
}

/** Il codice della lingua in uso: lo stesso che vogliono le funzioni `Intl` per date e numeri. */
export const language = () => current;

/**
 * Come scrivere un'ora: i nomi vengono dalla lingua scelta, ma 24 ore o AM/PM restano quelli del dispositivo
 * (un inglese con l'orologio a 24 ore non deve ritrovarsi «5:21 PM» solo perché la lingua è l'inglese).
 */
export const clockOptions: Intl.DateTimeFormatOptions = {
  hour: '2-digit',
  minute: '2-digit',
  // (`hourCycle` c'è in tutti i browser che usiamo, ma non nella descrizione ES2020 di TypeScript.)
  hourCycle: (new Intl.DateTimeFormat([], { hour: 'numeric' }).resolvedOptions() as Intl.DateTimeFormatOptions).hourCycle,
};

export type Params = Record<string, string | number>;

/**
 * Il testo `key` nella lingua in uso, con i segnaposto `{nome}` riempiti. Un testo con più forme («one», «other»)
 * sceglie la sua con `count`. Quello che manca nella lingua si prende dall'inglese; se manca anche lì, la chiave.
 */
export function tr(key: string, params?: Params): string {
  const entry = texts.get(key) ?? english.get(key);
  if (entry === undefined) return key;
  const text = typeof entry === 'string' ? entry : (entry[plural.select(Number(params?.count ?? 0))] ?? entry.other);
  return fill(text, params);
}

/** Riempie i segnaposto `{nome}` di un testo. */
export function fill(text: string, params?: Params): string {
  // In una passata sola: un nome scritto dall'utente che contiene «{cols}» resta com'è, non viene riempito a sua volta.
  return params ? text.replace(/\{([a-zA-Z]+)\}/g, (whole, name: string) => (name in params ? String(params[name]) : whole)) : text;
}

/** C'è un testo con questa chiave? Serve a chi prova una chiave costruita (il nome di un sensore, di un tipo). */
export const has = (key: string) => texts.has(key) || english.has(key);
