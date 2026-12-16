import type { SensorInfo } from './live.svelte';
import { tr } from './i18n';

// Il layout: ogni widget elenca per identificativo, uno per uno, i sensori che usa. Quello che c'è nel file è
// quello che l'editor mostra: niente regole che scelgono i sensori di nascosto.

/**
 * Cosa fare di più sensori. C'è se e solo se i sensori sono più di uno. Somma, media e massimo li riducono a un
 * numero solo; "each" (solo per righe e dettagli) li mostra tutti, uno per uno, in fila: per colori e
 * allarmi conta il più alto.
 */
export type Agg = 'avg' | 'max' | 'sum' | 'each';
export const DEFAULT_AGG: Agg = 'sum';

/**
 * Riga di un widget: un'etichetta e un valore. Nell'elenco e sotto un indicatore è una riga di testo, con totale
 * facoltativo ("usato / totale"); nel grafico è una linea.
 */
export type ListItem = {
  label: string;
  /** Icona davanti all'etichetta (vedi widgets/Icon.svelte). */
  icon?: string;
  /** Identificativi dei sensori della riga. */
  sensors: string[];
  agg?: Agg;
  /** Identificativo del sensore che dà il totale. */
  of?: string;
  /** Identificativo del sensore che dà la parte libera: il totale è usato + libero. */
  free?: string;
  /** Colore del valore della riga in base a quanto vale (stesse soglie "fino a" dei widget). */
  thresholds?: Threshold[];
  /** Linea di un grafico: il valore che la porta in cima. Senza, lo decide il tipo di sensore. */
  max?: number;
  /** Linea di un grafico: il suo colore (#rrggbb). Senza, quello del suo posto (vedi lineColor). */
  color?: string;
};

/**
 * L'anello sottile dell'indicatore: un secondo valore, disegnato attorno all'arco principale con lo stesso giro, e
 * scritto sotto il numero grande. Per esempio, sulla scheda video, la frequenza della memoria.
 */
export type Ring = {
  /** Identificativi dei sensori dell'anello. */
  sensors: string[];
  agg?: Agg;
  /** Il valore che riempie tutto l'anello. Senza, lo decide il tipo di sensore; se il tipo non ne ha uno, l'anello resta vuoto. */
  max?: number;
  /** Il suo colore (#rrggbb). Senza, il secondo colore di serie. */
  color?: string;
  /** Colore dell'anello e del suo numero in base a quanto vale. */
  thresholds?: Threshold[];
};
/** Il posto tra i colori di serie da cui l'anello prende il suo, quando non ne ha uno scritto (vedi lineColor). */
export const RING_PLACE = 1;

/** Quante linee può avere un grafico: di più non si distinguono. */
export const MAX_LINES = 4;
/** I minuti che un grafico mostra quando non ne ha di suoi. */
export const DEFAULT_MINUTES = 5;

/**
 * Soglia di colore: "fino a `to` → `color`" (#rrggbb). Quella senza `to` vale per tutto ciò che sta oltre.
 * Con `blink` il widget lampeggia finché il valore resta in questa fascia.
 * Il limite è nell'unità in cui il sensore dà il valore (vedi rawUnit in lib/format.ts): per esempio MHz
 * per una frequenza, anche se sulla card si legge in GHz.
 */
export type Threshold = { to?: number; color: string; blink?: boolean };

/**
 * Quello che fa un pulsante quando lo si tocca. «page» lo esegue il dispositivo da solo; le altre agiscono sul PC,
 * dove le esegue il programma di supporto di SideDeck con i permessi di chi sta usando il PC.
 * Solo l'editor le vede per intero: a una dashboard, di un'azione sul PC, arriva soltanto il tipo (e, di un
 * comando multimediale, quale comando: è un nome di un elenco chiuso, e da lì il tasto sa quale stato mostrare).
 */
export type Action =
  | { kind: 'page'; /** Identificativo della pagina. */ page: string }
  | { kind: 'show'; /** Di chi è la dashboard a cui cambiare pagina ('local': questo PC). */ device: string; /** Identificativo di una sua pagina. */ page: string }
  | { kind: 'media'; /** Il comando: vedi MEDIA in lib/actions.ts. */ key: string }
  | { kind: 'keys'; /** Modificatori tenuti premuti (vedi MODS). */ mods?: string[]; /** Il tasto (vedi KEY_GROUPS). */ key: string }
  | { kind: 'open'; /** Programma, file, cartella o indirizzo web. */ target: string; args?: string };

export type WidgetDef = {
  /** Pulsante: cosa fa. Senza, il pulsante c'è ma non fa niente. */
  action?: Action;
  /** Pulsante: il colore del vetro (#rrggbb). Senza, è vetro scuro. */
  color?: string;
  /**
   * Cambio pagina: di chi è la dashboard da sfogliare ('local' per questo PC, o l'identificativo di un
   * dispositivo). Lo vede solo l'editor: alla dashboard non arriva.
   */
  device?: string;
  /** Pulsante: un'immagine al posto dell'icona a tratto. È l'identificativo di un'immagine che sta sul PC (lib/images.ts). */
  image?: string;
  /** Colori in base al valore (indicatore, valore con barra, barre, grafico). Senza, il colore è quello normale. */
  thresholds?: Threshold[];
  /** Con le soglie: colora anche il numero, non solo arco, barre o linea. */
  colorValue?: boolean;
  /** Righe: elenco completo nel widget "list", riga di dettagli sotto l'indicatore nel "gauge", le linee nel "chart" (che non ha altro valore). */
  items?: ListItem[];
  /** Grafico e rete: quanti minuti stanno nel grafico (vedi DEFAULT_MINUTES; al massimo quelli che il servizio tiene). */
  minutes?: number;
  /** Elenco: i valori stanno affiancati in celle (etichetta sopra, numero sotto), due per riga, invece che uno per riga. */
  cells?: boolean;
  /** Icona accanto al titolo (vedi widgets/Icon.svelte). */
  icon?: string;
  /** Indicatore: l'anello sottile attorno all'arco, con un secondo valore (vedi Ring). */
  ring?: Ring;
  /** Per indicatore e valore con più sensori: come ridurli a un numero. */
  agg?: Agg;
  /** Per "value": mostra una barra di riempimento sotto il numero. */
  bar?: boolean;
  id: string;
  type: string;
  /** Posizione e dimensione in blocchi della griglia, da zero. */
  x: number;
  y: number;
  w: number;
  h: number;
  title?: string;
  /** Seconda riga sotto il titolo, più piccola. */
  subtitle?: string;
  /** Identificativi dei sensori: uno per indicatore, valore e grafico (di più con un'operazione), tutti quelli mostrati per le barre. */
  sensors?: string[];
  /** Rete: identificativi dei sensori di download e upload. */
  down?: string;
  up?: string;
  max?: number;
};

/** Una pagina della dashboard: sul dispositivo si scorrono di lato, una alla volta a tutto schermo. */
export type Page = {
  /** Identificativo fisso: resta lo stesso anche se la pagina cambia nome o posto. */
  id: string;
  /** Nome facoltativo, per riconoscerla nell'editor. */
  name?: string;
  widgets: WidgetDef[];
};

export type Grid = { cols: number; rows: number; gap: number; padding: number };
export type Orientation = 'landscape' | 'portrait';

export type Layout = {
  name: string;
  /** Blocchi e spazi: gli stessi per tutte le pagine. */
  grid: Grid;
  /**
   * Il verso per cui la dashboard è disegnata. Se c'è, il dispositivo la mostra sempre così anche quando viene
   * ruotato (nell'app Android sempre; in un browser solo a schermo intero, se lo permette). Senza, segue il dispositivo.
   */
  orientation?: Orientation;
  /**
   * La vibrazione al tocco: il dispositivo fa una piccola vibrazione quando si tocca un pulsante, e due se il PC non
   * riesce a eseguirlo. Vale dove il browser la sa fare (telefoni e tablet Android); assente = spenta.
   */
  haptics?: boolean;
  /** Almeno una. */
  pages: Page[];
  /** L'appoggio, comune a tutte le pagine: widget messi da parte, che non si vedono finché non vengono piazzati. */
  parked?: WidgetDef[];
};

/** Il limite che il servizio accetta per le pagine di una dashboard. */
export const MAX_PAGES = 12;

/**
 * Con più di una pagina, in fondo allo schermo c'è una fascia (in pixel) per i pallini delle pagine, e i widget
 * hanno tutto il resto. Con una pagina sola non c'è: i widget hanno lo schermo intero.
 */
export const DOTS_BAND = 20;
export const dotsBand = (layout: Layout) => (layout.pages.length > 1 ? DOTS_BAND : 0);

/** Come si chiama una pagina per chi la guarda: il suo nome, oppure il posto che occupa. */
export const pageName = (page: Page, index: number) => page.name?.trim() || tr('lib.layout.page', { n: index + 1 });

// Posizione di ogni identificativo nel catalogo: calcolata una volta per catalogo, non a ogni lettura.
const positions = new WeakMap<SensorInfo[], Map<string, number>>();

function positionsOf(sensors: SensorInfo[]): Map<string, number> {
  let map = positions.get(sensors);
  if (!map) {
    map = new Map(sensors.map((s, i) => [s.id, i]));
    positions.set(sensors, map);
  }
  return map;
}

/** Posto nel catalogo di un sensore indicato per identificativo, o -1 se su questo PC non c'è. */
export function indexOf(id: string | undefined, sensors: SensorInfo[]): number {
  return id === undefined ? -1 : (positionsOf(sensors).get(id) ?? -1);
}

/** Posti nel catalogo dei sensori elencati, nell'ordine dell'elenco; quelli che su questo PC non ci sono vengono saltati. */
export function indexesOf(ids: string[] | undefined, sensors: SensorInfo[]): number[] {
  if (!ids?.length) return [];
  const map = positionsOf(sensors);
  const out: number[] = [];
  for (const id of ids) {
    const i = map.get(id);
    if (i !== undefined) out.push(i);
  }
  return out;
}
