import type { SensorInfo } from './live.svelte';
import { DEFAULT_AGG, indexOf, indexesOf, type Agg, type ListItem } from './layout';
import { fmt, type Formatted } from './format';
import { bandFor } from './thresholds';

/**
 * icon: l'icona davanti all'etichetta, se la riga ne ha una;
 * color: il colore scelto con le soglie della riga (null = colore normale); blink: quella fascia chiede il lampeggio;
 * parts: il valore da mostrare; più di uno con «Elenca», in fila;
 * wide: più valori in fila, che affiancati in celle prendono il posto di due (non due valori corti: vedi SHORT).
 */
export type Row = { label: string; icon?: string; parts: Formatted[]; missing: boolean; color: string | null; blink: boolean; wide: boolean };

/** Un valore solo da uno o più sensori: quello del sensore, oppure media / massimo / somma se sono più di uno. */
export function reduce(values: (number | null)[], idxs: number[], agg?: Agg): number | null {
  const vals = idxs.map((i) => values[i]).filter((v): v is number => v !== null && v !== undefined);
  if (vals.length === 0) return null;
  if (agg === 'max' || agg === 'each') return Math.max(...vals);
  if (agg === 'sum') return vals.reduce((a, b) => a + b, 0);
  if (agg === 'avg') return vals.reduce((a, b) => a + b, 0) / vals.length;
  return vals[0];
}

export function read(ids: string[] | undefined, agg: Agg | undefined, sensors: SensorInfo[], values: (number | null)[]) {
  const idxs = indexesOf(ids, sensors);
  // Più sensori senza operazione scritta (file ritoccato a mano): vale la stessa che l'editor propone.
  const how = idxs.length > 1 ? (agg ?? DEFAULT_AGG) : undefined;
  return { value: reduce(values, idxs, how), type: idxs.length ? sensors[idxs[0]].type : undefined, found: idxs.length > 0 };
}

/** Tra i valori in fila di «Elenca». Non la barra «/»: sta già dentro le unità (KB/s) e nel «usato / totale». */
export const SEPARATOR = '|';

/** I valori di più sensori uno per uno: l'unità una volta sola, in fondo, se è la stessa per tutti. */
export function each(ids: string[] | undefined, sensors: SensorInfo[], values: (number | null)[]): Formatted[] {
  const parts = indexesOf(ids, sensors).map((i) => fmt(values[i] ?? null, sensors[i].type));
  if (parts.length === 0) return [fmt(null, undefined)];
  const unit = parts.find((p) => p.unit)?.unit ?? '';
  if (!parts.every((p) => !p.unit || p.unit === unit)) return parts;
  return parts.map((p, i) => ({ text: p.text, unit: i === parts.length - 1 ? unit : '' }));
}

/** Gli stessi valori su una riga di testo sola, per i riassunti dell'editor. */
export function inline(parts: Formatted[]): Formatted {
  const last = parts.length - 1;
  return { text: parts.map((p, i) => (i < last && p.unit ? `${p.text} ${p.unit}` : p.text)).join(` ${SEPARATOR} `), unit: parts[last].unit };
}

/**
 * I tipi di sensore con valori di tre cifre al massimo e un'unità corta (°C, %). Due di questi in fila stanno
 * ancora in mezza card: la cella non si allarga, così i dettagli non vanno a capo e il testo resta grande.
 */
const SHORT = new Set(['Temperature', 'Load', 'Control', 'Level']);

function one(id: string | undefined, sensors: SensorInfo[], values: (number | null)[]): number | null {
  const i = indexOf(id, sensors);
  return i >= 0 ? (values[i] ?? null) : null;
}

/**
 * Righe "etichetta + valore" pronte da mostrare. Una riga senza sensori (o con sensori che su questo PC
 * non ci sono) resta al suo posto con un trattino: la dashboard mostra le stesse righe che vede l'editor.
 */
export function rowsFor(items: ListItem[] | undefined, sensors: SensorInfo[], values: (number | null)[]): Row[] {
  const out: Row[] = [];
  for (const item of items ?? []) {
    const { value, type } = read(item.sensors, item.agg, sensors, values);
    const all = item.agg === 'each' && item.sensors.length > 1;
    const wide = all && !(item.sensors.length === 2 && indexesOf(item.sensors, sensors).every((i) => SHORT.has(sensors[i].type)));
    const shown = fmt(value, type);

    // Totale: da un sensore dedicato ("of") oppure sommando la parte libera ("free"). Non con i valori uno per uno.
    let total: number | null = null;
    if (all) total = null;
    else if (item.of) total = one(item.of, sensors, values);
    else if (item.free && value !== null) {
      const free = one(item.free, sensors, values);
      total = free === null ? null : value + free;
    }

    // Le soglie guardano il valore della riga (con un totale: la parte usata), nell'unità del sensore.
    const band = bandFor(value, item.thresholds);
    const paint = { icon: item.icon, color: band?.color ?? null, blink: !!band?.blink };

    if (value !== null && total !== null) {
      const t = fmt(total, type);
      const used = t.unit === shown.unit ? shown.text : `${shown.text} ${shown.unit}`;
      out.push({ label: item.label, parts: [{ text: `${used} / ${t.text}`, unit: t.unit }], missing: false, wide: false, ...paint });
    } else {
      out.push({ label: item.label, parts: all ? each(item.sensors, sensors, values) : [shown], missing: value === null, wide, ...paint });
    }
  }
  return out;
}
