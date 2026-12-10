import { tr } from './i18n';
import type { Threshold } from './layout';

/** Colori proposti nell'editor; se ne può comunque scegliere uno qualsiasi. */
export const PALETTE: { name: string; color: string }[] = [
  { name: tr('lib.thresholds.green'), color: '#3fb950' },
  { name: tr('lib.thresholds.yellow'), color: '#fbb315' },
  { name: tr('lib.thresholds.orange'), color: '#e76624' },
  { name: tr('lib.thresholds.red'), color: '#dc3c3d' },
  { name: tr('lib.thresholds.blue'), color: '#338ced' },
  { name: tr('lib.thresholds.cyan'), color: '#39c5cf' },
  { name: tr('lib.thresholds.purple'), color: '#a371f7' },
  { name: tr('lib.thresholds.white'), color: '#efefef' },
];

const HEX = /^#[0-9a-f]{6}$/i;

/** Solo colori scritti come #rrggbb: finiscono dentro stili e disegni, e lì ci si aggiunge la trasparenza. */
export function validColor(c: unknown): c is string {
  return typeof c === 'string' && HEX.test(c);
}

/**
 * Il colore di una linea di un grafico: quello scritto, altrimenti quello del suo posto (la prima linea prende il
 * primo colore di serie di app.css, e così via). È un valore CSS: sulla tela va risolto.
 */
export function lineColor(color: string | undefined, place: number): string {
  return validColor(color) ? color : `var(--series-${place + 1})`;
}

/** Soglie utilizzabili: prima quelle con un limite, in ordine crescente, poi (se c'è) quella senza limite. */
export function sorted(list: Threshold[] | undefined): Threshold[] {
  if (!list?.length) return [];
  const ok = list.filter((t) => t && validColor(t.color));
  const limited = ok.filter((t) => typeof t.to === 'number' && Number.isFinite(t.to)).sort((a, b) => a.to! - b.to!);
  const open = ok.find((t) => t.to === undefined || t.to === null);
  return open ? [...limited, { color: open.color, blink: open.blink }] : limited;
}

/** La fascia in cui cade un valore (stessa regola del colore), con il suo eventuale lampeggio. */
export function bandFor(value: number | null | undefined, list: Threshold[] | undefined): Threshold | null {
  if (value === null || value === undefined || Number.isNaN(value)) return null;
  const s = sorted(list);
  if (!s.length) return null;
  for (const t of s) if (t.to === undefined || value <= t.to) return t;
  return s[s.length - 1];
}

/**
 * Colore per un valore: vale la prima soglia "fino a" che lo contiene; sopra tutti i limiti vale
 * la soglia senza limite ("oltre") o, se manca, l'ultima. Senza soglie: null, cioè il colore normale.
 */
export function colorFor(value: number | null | undefined, list: Threshold[] | undefined): string | null {
  return bandFor(value, list)?.color ?? null;
}

/** Colore con trasparenza, da 0 a 1 (per bagliori e riempimenti). */
export function withAlpha(color: string, alpha: number): string {
  const a = Math.round(Math.min(1, Math.max(0, alpha)) * 255);
  return color + a.toString(16).padStart(2, '0');
}
