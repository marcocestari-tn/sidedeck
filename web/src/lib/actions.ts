import { pageName, type Action, type Layout } from './layout';
import { peers } from './peers.svelte';

// Le azioni dei pulsanti: gli elenchi tra cui si sceglie nell'editor e come un'azione si racconta a parole.
// I nomi (comandi, modificatori, tasti) sono gli stessi che il servizio accetta: vedi src/SideDeck.Shared/ButtonAction.cs.

export type Kind = Action['kind'];

export const KINDS: { kind: Kind; label: string }[] = [
  { kind: 'page', label: 'Vai a una pagina' },
  { kind: 'show', label: 'Cambia pagina su un altro dispositivo' },
  { kind: 'media', label: 'Multimedia, volume e microfono' },
  { kind: 'keys', label: 'Scorciatoia da tastiera' },
  { kind: 'open', label: 'Apri programma o sito' },
];

/**
 * I comandi multimediali. Due cambiano uno stato del PC che si può leggere (audio muto, microfono muto): il tasto
 * lo segue, e mentre è attivo mostra l'icona `on` su vetro rosso, così si vede se il tocco ha avuto effetto. Lo
 * stato ha lo stesso nome del comando (vedi src/SideDeck.Shared/PcState.cs).
 */
export const MEDIA: { key: string; label: string; icon: string; on?: string }[] = [
  { key: 'playPause', label: 'Play / Pausa', icon: 'playpause' },
  { key: 'next', label: 'Brano successivo', icon: 'next' },
  { key: 'prev', label: 'Brano precedente', icon: 'prev' },
  { key: 'stop', label: 'Stop', icon: 'stop' },
  { key: 'volUp', label: 'Volume su', icon: 'volup' },
  { key: 'volDown', label: 'Volume giù', icon: 'voldown' },
  { key: 'mute', label: 'Muto', icon: 'volume', on: 'mute' },
  { key: 'micMute', label: 'Microfono', icon: 'mic', on: 'micoff' },
];

/**
 * Lo stato del PC che un tasto segue, e l'icona che mostra mentre è attivo; null se il tasto non segue niente.
 * Di un comando multimediale anche la dashboard riceve il nome: è da lì che lo sa.
 */
export function follows(action: Action | undefined): { state: string; icon: string } | null {
  if (action?.kind !== 'media') return null;
  const on = MEDIA.find((m) => m.key === action.key)?.on;
  return on ? { state: action.key, icon: on } : null;
}

/** I modificatori, nell'ordine in cui si leggono in una scorciatoia. */
export const MODS: { key: string; label: string }[] = [
  { key: 'ctrl', label: 'Ctrl' },
  { key: 'alt', label: 'Alt' },
  { key: 'shift', label: 'Maiusc' },
  { key: 'win', label: 'Win' },
];

const range = (from: number, count: number, make: (n: number) => string) => Array.from({ length: count }, (_, i) => make(from + i));
const plain = (keys: string[]) => keys.map((key) => ({ key, label: key }));

export const KEY_GROUPS: { label: string; keys: { key: string; label: string }[] }[] = [
  { label: 'Tasti funzione', keys: plain(range(1, 24, (n) => `F${n}`)) },
  { label: 'Lettere', keys: plain(range(65, 26, (n) => String.fromCharCode(n))) },
  { label: 'Numeri', keys: plain(range(0, 10, String)) },
  {
    label: 'Altri tasti',
    keys: [
      { key: 'Enter', label: 'Invio' },
      { key: 'Esc', label: 'Esc' },
      { key: 'Tab', label: 'Tab' },
      { key: 'Space', label: 'Spazio' },
      { key: 'Backspace', label: 'Backspace' },
      { key: 'Delete', label: 'Canc' },
      { key: 'Insert', label: 'Ins' },
      { key: 'Home', label: 'Inizio' },
      { key: 'End', label: 'Fine' },
      { key: 'PageUp', label: 'Pag su' },
      { key: 'PageDown', label: 'Pag giù' },
      { key: 'Up', label: 'Freccia su' },
      { key: 'Down', label: 'Freccia giù' },
      { key: 'Left', label: 'Freccia sinistra' },
      { key: 'Right', label: 'Freccia destra' },
      { key: 'PrintScreen', label: 'Stamp' },
    ],
  },
];

const keyLabel = (key: string) => KEY_GROUPS.flatMap((g) => g.keys).find((k) => k.key === key)?.label ?? key;

/** La scorciatoia come la si legge: «Ctrl + Maiusc + F13». */
export function shortcutText(action: Extract<Action, { kind: 'keys' }>): string {
  const mods = MODS.filter((m) => action.mods?.includes(m.key)).map((m) => m.label);
  return [...mods, keyLabel(action.key)].join(' + ');
}

/** Cosa si apre, senza le virgolette che «Copia come percorso» aggiunge. */
const cleanTarget = (target: string) => target.trim().replace(/^"(.*)"$/, '$1');

/** Quello che si apre è un indirizzo web: il tasto prende nome e icona dal sito, non da un programma del PC. */
export const isWeb = (target: string) => /^https?:/i.test(cleanTarget(target));

const capital = (name: string) => name.charAt(0).toUpperCase() + name.slice(1);

/** Il nome di un sito dal suo indirizzo: «https://www.amazon.it/…» → «Amazon». */
function siteName(address: string): string | null {
  let host: string;
  try {
    host = new URL(address).hostname;
  } catch {
    return null;
  }
  // Un indirizzo fatto di numeri non ha un nome: resta com'è.
  if (/^[\d.]+$/.test(host) || host.includes(':')) return host;
  const labels = host.replace(/^www\./i, '').split('.').filter(Boolean);
  // Via il dominio in fondo (.it, .com), e il «co» o «com» di quelli a due piani (amazon.co.uk).
  if (labels.length > 1) labels.pop();
  if (labels.length > 1 && /^(co|com|org|net|gov|edu|ac)$/i.test(labels[labels.length - 1])) labels.pop();
  const name = labels.pop();
  return name ? capital(name) : null;
}

/** Il nome di un programma, di un file o di una cartella dal suo percorso: «C:\…\Discord.lnk» → «Discord». */
function programName(target: string): string | null {
  // Gli altri indirizzi (ms-settings:, shell:, mailto:) non hanno un nome da leggere. La lettera di un disco non è un indirizzo.
  if (/^[a-z][a-z0-9+.-]+:/i.test(target)) return null;
  const last = target.split(/[\\/]/).filter(Boolean).pop() ?? '';
  const name = last.replace(/\.(exe|lnk|com|bat|cmd|url)$/i, '').trim();
  return name ? capital(name) : null;
}

const pageOf = (action: Extract<Action, { kind: 'page' }>, layout: Layout) => {
  const index = layout.pages.findIndex((p) => p.id === action.page);
  return index < 0 ? null : pageName(layout.pages[index], index);
};

/**
 * Dove punta un pulsante che cambia pagina a un altro dispositivo: il dispositivo e la sua pagina, con i nomi di
 * adesso. Le pagine si cercano nella dashboard di quel dispositivo, non in quella aperta: gli identificativi
 * delle pagine si ripetono da una dashboard all'altra. Manca quello che non c'è più (o non è ancora arrivato).
 */
export function aimOf(action: Extract<Action, { kind: 'show' }>) {
  const peer = peers.list.find((p) => p.key === action.device);
  const index = peer?.pages?.findIndex((p) => p.id === action.page) ?? -1;
  return { peer, page: peer?.pages?.[index], index };
}

/** C'è almeno un altro dispositivo a cui un pulsante può cambiare pagina. */
export const canShow = () => peers.list.some((p) => p.pages?.length);

/** L'azione con cui nasce un pulsante quando se ne sceglie il tipo. */
export function fresh(kind: Kind, layout: Layout, current?: string): Action {
  switch (kind) {
    case 'page':
      // Di solito un pulsante porta altrove: la prima pagina che non è quella su cui si sta lavorando.
      return { kind, page: (layout.pages.find((p) => p.id !== current) ?? layout.pages[0]).id };
    case 'show': {
      // Il primo altro dispositivo, alla sua prima pagina. Senza altri dispositivi nell'editor non si può scegliere.
      const peer = peers.list.find((p) => p.pages?.length);
      return peer ? { kind, device: peer.key, page: peer.pages![0].id } : fresh('page', layout, current);
    }
    case 'media':
      return { kind, key: 'playPause' };
    case 'keys':
      // F13 non c'è su nessuna tastiera: è il tasto giusto da assegnare a una funzione in un altro programma.
      return { kind, key: 'F13' };
    case 'open':
      return { kind, target: '' };
  }
}

/** Il riassunto di un'azione per l'editor: cosa fa, con che cosa, e se le manca qualcosa per funzionare. */
export function describe(action: Action | undefined, layout: Layout): { name: string; sub: string; warn: boolean } {
  if (!action) return { name: 'Nessuna azione', sub: 'Toccandolo non succede niente', warn: true };
  switch (action.kind) {
    case 'page': {
      const name = pageOf(action, layout);
      return name
        ? { name: `Vai a «${name}»`, sub: 'Cambia pagina sul dispositivo', warn: false }
        : { name: 'Vai a una pagina', sub: 'La pagina scelta non c’è più', warn: true };
    }
    case 'show': {
      const { peer, page } = aimOf(action);
      // Capita con una dashboard copiata da un altro dispositivo: il pulsante punta a quello su cui sta adesso.
      if (action.device === peers.self) return { name: 'Cambia pagina su questo stesso dispositivo', sub: 'Qui serve «Vai a una pagina»', warn: true };
      if (!peer) return { name: 'Cambia pagina su un altro dispositivo', sub: 'Il dispositivo scelto non c’è più', warn: true };
      if (!page) return { name: `Cambia pagina su «${peer.name}»`, sub: peer.pages ? 'La pagina scelta non c’è più' : 'Su un altro dispositivo', warn: !!peer.pages };
      return { name: `«${peer.name}»: vai a «${page.name}»`, sub: 'Su un altro dispositivo, a PC acceso', warn: false };
    }
    case 'media':
      return { name: MEDIA.find((m) => m.key === action.key)?.label ?? action.key, sub: action.key === 'micMute' ? 'Microfono di Windows' : 'Multimedia e volume del PC', warn: false };
    case 'keys':
      return { name: shortcutText(action), sub: 'Scorciatoia da tastiera sul PC', warn: false };
    case 'open': {
      const target = cleanTarget(action.target);
      return target
        ? { name: target, sub: action.args ? `Si apre sul PC · argomenti: ${action.args}` : 'Si apre sul PC', warn: false }
        : { name: 'Apri programma o sito', sub: 'Non è indicato cosa aprire', warn: true };
    }
  }
}

/** L'icona che va naturale con un'azione: un pulsante nuovo nasce con questa, e la segue finché non se ne sceglie un'altra. */
export function defaultIcon(action: Action): string {
  switch (action.kind) {
    case 'page':
      return 'page';
    case 'show': {
      // Lo schermo con il numero della pagina a cui porta; i numeri disegnati arrivano a 9.
      const { index } = aimOf(action);
      return index >= 0 && index < 9 ? `screen${index + 1}` : 'page';
    }
    case 'media':
      return MEDIA.find((m) => m.key === action.key)?.icon ?? 'music';
    case 'keys':
      return 'keyboard';
    case 'open':
      return isWeb(action.target) ? 'globe' : 'launch';
  }
}

/** Il titolo che va naturale con un'azione, con la stessa regola dell'icona. */
export function defaultTitle(action: Action, layout: Layout): string {
  switch (action.kind) {
    case 'page':
      return pageOf(action, layout) ?? 'Pagina';
    case 'show':
      return aimOf(action).page?.name ?? 'Pagina';
    case 'media':
      return MEDIA.find((m) => m.key === action.key)?.label ?? 'Multimedia';
    case 'keys':
      return shortcutText(action);
    case 'open': {
      // Il nome del sito o del programma; finché non c'è scritto niente da cui leggerlo, «Apri».
      const target = cleanTarget(action.target);
      return (isWeb(target) ? siteName(target) : programName(target)) ?? 'Apri';
    }
  }
}
