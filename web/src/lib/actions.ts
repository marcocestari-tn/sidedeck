import { tr } from './i18n';
import { pageName, type Action, type Layout } from './layout';
import { peers } from './peers.svelte';

// Le azioni dei pulsanti: gli elenchi tra cui si sceglie nell'editor e come un'azione si racconta a parole.
// I nomi (comandi, modificatori, tasti) sono gli stessi che il servizio accetta: vedi src/SideDeck.Shared/ButtonAction.cs.

export type Kind = Action['kind'];

export const KINDS: { kind: Kind; label: string }[] = [
  { kind: 'page', label: tr('action.kind.page') },
  { kind: 'show', label: tr('action.kind.show') },
  { kind: 'media', label: tr('action.kind.media') },
  { kind: 'keys', label: tr('action.kind.keys') },
  { kind: 'open', label: tr('action.kind.open') },
];

/**
 * I comandi multimediali. Due cambiano uno stato del PC che si può leggere (audio muto, microfono muto): il tasto
 * lo segue, e mentre è attivo mostra l'icona `on` su vetro rosso, così si vede se il tocco ha avuto effetto. Lo
 * stato ha lo stesso nome del comando (vedi src/SideDeck.Shared/PcState.cs).
 */
export const MEDIA: { key: string; label: string; icon: string; on?: string }[] = [
  { key: 'playPause', label: tr('action.media.playPause'), icon: 'playpause' },
  { key: 'next', label: tr('action.media.next'), icon: 'next' },
  { key: 'prev', label: tr('action.media.prev'), icon: 'prev' },
  { key: 'stop', label: tr('action.media.stop'), icon: 'stop' },
  { key: 'volUp', label: tr('action.media.volUp'), icon: 'volup' },
  { key: 'volDown', label: tr('action.media.volDown'), icon: 'voldown' },
  { key: 'mute', label: tr('action.media.mute'), icon: 'volume', on: 'mute' },
  { key: 'micMute', label: tr('action.media.micMute'), icon: 'mic', on: 'micoff' },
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
  { key: 'shift', label: tr('action.mod.shift') },
  { key: 'win', label: 'Win' },
];

const range = (from: number, count: number, make: (n: number) => string) => Array.from({ length: count }, (_, i) => make(from + i));
const plain = (keys: string[]) => keys.map((key) => ({ key, label: key }));

export const KEY_GROUPS: { label: string; keys: { key: string; label: string }[] }[] = [
  { label: tr('action.keyGroup.function'), keys: plain(range(1, 24, (n) => `F${n}`)) },
  { label: tr('action.keyGroup.letters'), keys: plain(range(65, 26, (n) => String.fromCharCode(n))) },
  { label: tr('action.keyGroup.numbers'), keys: plain(range(0, 10, String)) },
  {
    label: tr('action.keyGroup.other'),
    keys: [
      { key: 'Enter', label: tr('action.key.enter') },
      { key: 'Esc', label: 'Esc' },
      { key: 'Tab', label: 'Tab' },
      { key: 'Space', label: tr('action.key.space') },
      { key: 'Backspace', label: 'Backspace' },
      { key: 'Delete', label: tr('action.key.delete') },
      { key: 'Insert', label: tr('action.key.insert') },
      { key: 'Home', label: tr('action.key.home') },
      { key: 'End', label: tr('action.key.end') },
      { key: 'PageUp', label: tr('action.key.pageUp') },
      { key: 'PageDown', label: tr('action.key.pageDown') },
      { key: 'Up', label: tr('action.key.up') },
      { key: 'Down', label: tr('action.key.down') },
      { key: 'Left', label: tr('action.key.left') },
      { key: 'Right', label: tr('action.key.right') },
      { key: 'PrintScreen', label: tr('action.key.printScreen') },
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
  if (!action) return { name: tr('action.describe.none'), sub: tr('action.describe.noneSub'), warn: true };
  switch (action.kind) {
    case 'page': {
      const name = pageOf(action, layout);
      return name
        ? { name: tr('action.describe.page', { page: name }), sub: tr('action.describe.pageSub'), warn: false }
        : { name: tr('action.kind.page'), sub: tr('action.describe.pageGone'), warn: true };
    }
    case 'show': {
      const { peer, page } = aimOf(action);
      // Capita con una dashboard copiata da un altro dispositivo: il pulsante punta a quello su cui sta adesso.
      if (action.device === peers.self) return { name: tr('action.describe.showSelf'), sub: tr('action.describe.showSelfSub'), warn: true };
      if (!peer) return { name: tr('action.kind.show'), sub: tr('action.describe.deviceGone'), warn: true };
      if (!page) return { name: tr('action.describe.showDevice', { device: peer.name }), sub: peer.pages ? tr('action.describe.pageGone') : tr('action.describe.elsewhere'), warn: !!peer.pages };
      return { name: tr('action.describe.showPage', { device: peer.name, page: page.name }), sub: tr('action.describe.showPageSub'), warn: false };
    }
    case 'media':
      return { name: MEDIA.find((m) => m.key === action.key)?.label ?? action.key, sub: action.key === 'micMute' ? tr('action.describe.micSub') : tr('action.describe.mediaSub'), warn: false };
    case 'keys':
      return { name: shortcutText(action), sub: tr('action.describe.keysSub'), warn: false };
    case 'open': {
      const target = cleanTarget(action.target);
      return target
        ? { name: target, sub: action.args ? tr('action.describe.openArgsSub', { args: action.args }) : tr('action.describe.openSub'), warn: false }
        : { name: tr('action.kind.open'), sub: tr('action.describe.openMissingSub'), warn: true };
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
      return pageOf(action, layout) ?? tr('action.title.page');
    case 'show':
      return aimOf(action).page?.name ?? tr('action.title.page');
    case 'media':
      return MEDIA.find((m) => m.key === action.key)?.label ?? tr('action.title.media');
    case 'keys':
      return shortcutText(action);
    case 'open': {
      // Il nome del sito o del programma; finché non c'è scritto niente da cui leggerlo, «Apri».
      const target = cleanTarget(action.target);
      return (isWeb(target) ? siteName(target) : programName(target)) ?? tr('action.title.open');
    }
  }
}
