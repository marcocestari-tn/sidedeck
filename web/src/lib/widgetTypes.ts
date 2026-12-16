import { tr } from './i18n';
import type { Grid } from './layout';

export type TypeInfo = {
  type: string;
  label: string;
  hint: string;
  /** Dimensione minima in blocchi di una griglia 12 × 8: sotto questa il contenuto non ci sta (vedi minFor). */
  min: [number, number];
  /** Dimensione con cui nasce un widget nuovo, in blocchi di una griglia 12 × 8 (vedi sizeFor). */
  size: [number, number];
  /** Il widget ha un valore suo (al centro, grande, nel grafico, nelle barre): è il titolo della sua sezione nell'editor. */
  value?: string;
  /** Il widget ha righe «etichetta + valore»: 'rows' sono il suo contenuto (elenco), 'details' stanno sotto il suo valore, 'lines' sono le linee del suo grafico. */
  items?: 'rows' | 'details' | 'lines';
  /** Attorno al valore può stare un anello sottile con un secondo valore: è il titolo della sua sezione nell'editor. */
  ring?: string;
  /** Mostra un grafico nel tempo: si sceglie quanti minuti ci stanno. */
  span?: boolean;
  /** Sotto il numero può stare una barra di riempimento. */
  bar?: boolean;
  /** Il widget si tocca e fa qualcosa (la sua «action»). */
  action?: boolean;
  /** È un tasto: la misura minima e quella iniziale sono quadrate, qualunque forma abbiano i blocchi della griglia. */
  square?: boolean;
  /** Il widget non ha titolo, sottotitolo e icona suoi: quello che mostra dice già cos'è. */
  untitled?: boolean;
  /** Comanda un altro dispositivo: nel pannello si sceglie quale, e il nome che si legge sul widget. */
  target?: boolean;
  /** Cosa c'è da sapere su un widget che non ha niente da configurare: l'editor lo dice nel suo pannello. */
  note?: string;
};

/** I tipi di widget disponibili, nell'ordine in cui l'editor li propone: prima i piccoli, che in galleria stanno a due a due, poi i larghi. */
export const TYPES: TypeInfo[] = [
  { type: 'gauge', label: tr('type.gauge.label'), hint: tr('type.gauge.hint'), min: [2, 2], size: [3, 3], value: tr('type.gauge.value'), ring: tr('type.gauge.ring'), items: 'details' },
  { type: 'value', label: tr('type.value.label'), hint: tr('type.value.hint'), min: [2, 1], size: [3, 1], value: tr('type.value.value'), items: 'details', bar: true },
  { type: 'list', label: tr('type.list.label'), hint: tr('type.list.hint'), min: [2, 2], size: [3, 2], items: 'rows' },
  { type: 'clock', label: tr('type.clock.label'), hint: tr('type.clock.hint'), min: [2, 1], size: [3, 1], untitled: true },
  { type: 'button', label: tr('type.button.label'), hint: tr('type.button.hint'), min: [1, 1], size: [2, 2], action: true, square: true },
  { type: 'fps', label: tr('type.fps.label'), hint: tr('type.fps.hint'), min: [2, 2], size: [3, 2], value: tr('type.fps.value'), items: 'details', bar: true },
  { type: 'spotify', label: tr('type.spotify.label'), hint: tr('type.spotify.hint'), min: [3, 1], size: [4, 2], untitled: true,
    note: tr('type.spotify.note') },
  { type: 'volume', label: tr('type.volume.label'), hint: tr('type.volume.hint'), min: [2, 1], size: [4, 2], untitled: true,
    note: tr('type.volume.note') },
  { type: 'pager', label: tr('type.pager.label'), hint: tr('type.pager.hint'), min: [2, 1], size: [4, 1], untitled: true, target: true },
  { type: 'chart', label: tr('type.chart.label'), hint: tr('type.chart.hint'), min: [3, 2], size: [6, 2], items: 'lines', span: true },
  { type: 'bars', label: tr('type.bars.label'), hint: tr('type.bars.hint'), min: [3, 2], size: [6, 2], value: tr('type.bars.value') },
  { type: 'net', label: tr('type.net.label'), hint: tr('type.net.hint'), min: [4, 2], size: [6, 2], span: true },
];

const FALLBACK: TypeInfo = { type: '?', label: tr('type.unknown.label'), hint: '', min: [1, 1], size: [2, 2] };

export function typeInfo(type: string): TypeInfo {
  return TYPES.find((t) => t.type === type) ?? FALLBACK;
}

/**
 * Le misure minime e iniziali qui sopra sono in blocchi di una griglia 12 × 8 su uno schermo di 1280 × 800
 * (spazi 12, margine 14): è lo spazio, in pixel, che il contenuto chiede per leggersi bene. Su un'altra griglia
 * o su un altro schermo diventano i blocchi che coprono lo stesso spazio: una griglia più fitta ne chiede di
 * più, e su un telefono in verticale (blocchi stretti e alti) ne servono tanti in larghezza e pochi in altezza.
 * Su uno schermo più grande di quello di riferimento lo spazio cresce con lui, senza cambiare forma: un monitor
 * si guarda da più lontano di un telefono.
 */
const REFERENCE = { screen: { w: 1280, h: 800 }, w: (1280 - 2 * 14 + 12) / 12, h: (800 - 2 * 14 + 12) / 8 };
type Screen = { w: number; h: number };

/** Da un blocco al successivo, in pixel, su quello schermo. */
function step(grid: Grid, screen: Screen): Screen {
  return { w: (screen.w - 2 * grid.padding + grid.gap) / grid.cols, h: (screen.h - 2 * grid.padding + grid.gap) / grid.rows };
}

function scaled(info: TypeInfo, v: [number, number], grid: Grid, screen: Screen, round: (n: number) => number): [number, number] {
  const s = step(grid, screen);
  const grow = Math.max(1, Math.min(screen.w / REFERENCE.screen.w, screen.h / REFERENCE.screen.h));
  const blocks = (ref: number, own: number, max: number, to = round) => (own > 0 ? Math.max(1, Math.min(max, to((ref * grow) / own))) : 1);
  const w = blocks(v[0] * REFERENCE.w, s.w, grid.cols);
  // Un tasto è quadrato: l'altezza sono le righe che più si avvicinano alla sua larghezza (dove i blocchi sono
  // stretti e alti, una riga sola può bastare).
  const h = info.square ? blocks(w * s.w, s.h * grow, grid.rows, Math.round) : blocks(v[1] * REFERENCE.h, s.h, grid.rows);
  return [w, h];
}

/** Misura minima di quel tipo di widget, nei blocchi di questa griglia su quello schermo. */
export function minFor(type: string, grid: Grid, screen: Screen): [number, number] {
  const info = typeInfo(type);
  // Un soffio sotto, perché un conto che torna giusto (4,0000001) non diventi un blocco in più.
  return scaled(info, info.min, grid, screen, (n) => Math.ceil(n - 1e-6));
}

/** Misura con cui nasce un widget nuovo di quel tipo, nei blocchi di questa griglia su quello schermo. */
export function sizeFor(type: string, grid: Grid, screen: Screen): [number, number] {
  const info = typeInfo(type);
  const min = minFor(type, grid, screen);
  const size = scaled(info, info.size, grid, screen, Math.round);
  return [Math.max(min[0], size[0]), Math.max(min[1], size[1])];
}

/** Icone disponibili per il titolo di un widget e per l'etichetta di una riga (stessi nomi di widgets/Icon.svelte). */
export const ICONS: { name: string; label: string }[] = [
  { name: '', label: tr('lib.icons.none') },
  { name: 'cpu', label: tr('lib.icons.cpu') },
  { name: 'gpu', label: tr('lib.icons.gpu') },
  { name: 'temp', label: tr('lib.icons.temp') },
  { name: 'memory', label: tr('lib.icons.memory') },
  { name: 'network', label: tr('lib.icons.network') },
  { name: 'chart', label: tr('lib.icons.chart') },
  { name: 'bars', label: tr('lib.icons.bars') },
  { name: 'bolt', label: tr('lib.icons.bolt') },
  { name: 'disk', label: tr('lib.icons.disk') },
  { name: 'board', label: tr('lib.icons.board') },
  { name: 'fan', label: tr('lib.icons.fan') },
  { name: 'clock', label: tr('lib.icons.clock') },
  { name: 'down', label: tr('lib.icons.down') },
  { name: 'up', label: tr('lib.icons.up') },
  { name: 'game', label: tr('lib.icons.game') },
  { name: 'playpause', label: tr('lib.icons.playPause') },
  { name: 'prev', label: tr('lib.icons.prev') },
  { name: 'next', label: tr('lib.icons.next') },
  { name: 'stop', label: tr('lib.icons.stop') },
  { name: 'volume', label: tr('lib.icons.volume') },
  { name: 'volumelow', label: tr('lib.icons.volumeLow') },
  { name: 'volup', label: tr('lib.icons.volUp') },
  { name: 'voldown', label: tr('lib.icons.volDown') },
  { name: 'mute', label: tr('lib.icons.mute') },
  { name: 'music', label: tr('lib.icons.music') },
  { name: 'mic', label: tr('lib.icons.mic') },
  { name: 'micoff', label: tr('lib.icons.micOff') },
  { name: 'page', label: tr('lib.icons.page') },
  { name: 'keyboard', label: tr('lib.icons.keyboard') },
  { name: 'launch', label: tr('lib.icons.launch') },
  { name: 'globe', label: tr('lib.icons.globe') },
  { name: 'folder', label: tr('lib.icons.folder') },
  { name: 'chat', label: tr('lib.icons.chat') },
  { name: 'camera', label: tr('lib.icons.camera') },
  { name: 'home', label: tr('lib.icons.home') },
  { name: 'star', label: tr('lib.icons.star') },
  { name: 'power', label: tr('lib.icons.power') },
  { name: 'desktop', label: tr('lib.icons.desktop') },
  { name: 'graph', label: tr('lib.icons.graph') },
  { name: 'hdr', label: tr('lib.icons.hdr') },
  // Uno schermo con il numero di una sua pagina: per i pulsanti che cambiano pagina a un altro dispositivo.
  ...Array.from({ length: 9 }, (_, i) => ({ name: `screen${i + 1}`, label: tr('lib.icons.screen', { n: i + 1 }) })),
];
