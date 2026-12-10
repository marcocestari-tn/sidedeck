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
  { type: 'gauge', label: 'Indicatore circolare', hint: 'Un valore su un arco, con dettagli sotto', min: [2, 2], size: [3, 3], value: 'Valore al centro', items: 'details' },
  { type: 'value', label: 'Valore', hint: 'Un numero grande, con barra e dettagli facoltativi', min: [2, 1], size: [3, 1], value: 'Valore', items: 'details', bar: true },
  { type: 'list', label: 'Elenco', hint: 'Più valori, uno per riga o affiancati in griglia', min: [2, 2], size: [3, 2], items: 'rows' },
  { type: 'clock', label: 'Orologio', hint: 'Ora e data', min: [2, 1], size: [3, 1], untitled: true },
  { type: 'button', label: 'Pulsante', hint: 'Un tasto da toccare: cambia pagina, comanda musica e volume, preme una scorciatoia, apre un programma o un sito', min: [1, 1], size: [2, 2], action: true, square: true },
  { type: 'fps', label: 'FPS', hint: 'I fotogrammi al secondo del gioco in esecuzione, con minimi, medi e massimi', min: [2, 2], size: [3, 2], value: 'Valore', items: 'details', bar: true },
  { type: 'spotify', label: 'Spotify', hint: 'Il brano che Spotify sta suonando sul PC: copertina, a che punto è, pausa, avanti e indietro', min: [3, 1], size: [4, 2], untitled: true,
    note: 'Non ha niente da configurare: mostra quello che Spotify sta suonando su questo PC. Dal dispositivo che ha questo widget si può mettere in pausa, cambiare brano, spostarsi nel brano e aprire Spotify se è chiuso.' },
  { type: 'volume', label: 'Volume', hint: 'Il volume del PC: la barra con il livello, volume su e giù, muto e microfono', min: [2, 1], size: [4, 2], untitled: true,
    note: 'Non ha niente da configurare: mostra il volume di questo PC e se audio e microfono sono muti. Dal dispositivo che ha questo widget si trascina la barra per cambiare il volume, e si toccano i tasti per alzarlo, abbassarlo, mettere il muto e spegnere il microfono.' },
  { type: 'pager', label: 'Cambio pagina', hint: 'Due tasti per sfogliare la dashboard di un altro dispositivo, avanti e indietro, con sopra il suo nome', min: [2, 1], size: [4, 1], untitled: true, target: true },
  { type: 'chart', label: 'Grafico nel tempo', hint: 'Gli ultimi minuti di un sensore, o di più sensori uno sotto l\'altro', min: [3, 2], size: [6, 2], items: 'lines', span: true },
  { type: 'bars', label: 'Barre', hint: 'Un gruppo di sensori affiancati', min: [3, 2], size: [6, 2], value: 'Barre' },
  { type: 'net', label: 'Rete', hint: 'Download e upload, con il grafico degli ultimi minuti', min: [4, 2], size: [6, 2], span: true },
];

const FALLBACK: TypeInfo = { type: '?', label: 'Widget', hint: '', min: [1, 1], size: [2, 2] };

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
  { name: '', label: 'Nessuna' },
  { name: 'cpu', label: 'Processore' },
  { name: 'gpu', label: 'Scheda video' },
  { name: 'temp', label: 'Temperatura' },
  { name: 'memory', label: 'Memoria' },
  { name: 'network', label: 'Rete' },
  { name: 'chart', label: 'Grafico' },
  { name: 'bars', label: 'Barre' },
  { name: 'bolt', label: 'Potenza' },
  { name: 'disk', label: 'Disco' },
  { name: 'board', label: 'Scheda madre' },
  { name: 'fan', label: 'Ventola' },
  { name: 'clock', label: 'Frequenza' },
  { name: 'down', label: 'In arrivo' },
  { name: 'up', label: 'In uscita' },
  { name: 'game', label: 'Gioco' },
  { name: 'playpause', label: 'Play / Pausa' },
  { name: 'prev', label: 'Precedente' },
  { name: 'next', label: 'Successivo' },
  { name: 'stop', label: 'Stop' },
  { name: 'volume', label: 'Audio' },
  { name: 'volumelow', label: 'Audio basso' },
  { name: 'volup', label: 'Volume su' },
  { name: 'voldown', label: 'Volume giù' },
  { name: 'mute', label: 'Muto' },
  { name: 'music', label: 'Musica' },
  { name: 'mic', label: 'Microfono' },
  { name: 'micoff', label: 'Microfono muto' },
  { name: 'page', label: 'Pagina' },
  { name: 'keyboard', label: 'Tastiera' },
  { name: 'launch', label: 'Apri' },
  { name: 'globe', label: 'Sito web' },
  { name: 'folder', label: 'Cartella' },
  { name: 'chat', label: 'Chat' },
  { name: 'camera', label: 'Cattura' },
  { name: 'home', label: 'Casa' },
  { name: 'star', label: 'Preferito' },
  { name: 'power', label: 'Accensione' },
  { name: 'desktop', label: 'Computer' },
  { name: 'graph', label: 'Grafici' },
  // Uno schermo con il numero di una sua pagina: per i pulsanti che cambiano pagina a un altro dispositivo.
  ...Array.from({ length: 9 }, (_, i) => ({ name: `screen${i + 1}`, label: `Schermo, pagina ${i + 1}` })),
];
