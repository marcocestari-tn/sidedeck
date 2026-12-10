import type { Threshold } from './layout';
import { colorFor, sorted, withAlpha } from './thresholds';

export type Series = {
  data: number[];
  color: string;
  fill?: boolean;
  /**
   * Il fondo scala di questa linea. Con un fondo scala suo la linea occupa l'altezza del grafico per conto
   * proprio (una percentuale accanto a dei gradi o a dei megabyte). Senza, vale quello comune a tutte le linee
   * (vedi ChartOptions).
   */
  max?: number;
  /** Soglie di colore: la linea prende il colore della fascia di valori in cui si trova. */
  thresholds?: Threshold[];
};

export type ChartOptions = {
  /** Numero di campioni che copre tutta la larghezza: i dati sono allineati a destra. */
  length: number;
  /** Fondo scala comune, per le linee che non ne hanno uno loro; se manca si adatta ai loro dati. */
  max?: number;
  /** Fondo scala minimo quando si adatta ai dati, per non ingigantire il rumore. */
  floorMax?: number;
  gridColor: string;
  /** Colore della scheda: fa da anello attorno al punto finale di ogni serie. */
  surfaceColor?: string;
  /** Il numero d'ordine dell'ultimo campione (vedi sampleCount): tiene fermi i gruppi mentre il grafico scorre. */
  newest?: number;
  /** Margine sopra e sotto il disegno, in pixel della pagina (6): in una striscia bassa se ne lascia meno. */
  pad?: number;
  /** Le righe della griglia, come frazioni dell'altezza dall'alto: in alto, a metà e in basso se non si dice altro. */
  grid?: number[];
};

/**
 * Una serie sola da più serie, campione per campione: massimo, somma o media (come per i valori dei widget). Le
 * serie sono allineate alla fine, dove sta il campione più recente; i campioni mancanti non contano.
 */
export function combine(lists: number[][], how: 'max' | 'sum' | 'avg'): number[] {
  if (lists.length === 1) return lists[0];
  const n = Math.max(0, ...lists.map((l) => l.length));
  const out = new Array<number>(n);
  for (let k = 0; k < n; k++) {
    let sum = 0;
    let top = -Infinity;
    let count = 0;
    for (const list of lists) {
      const v = list[list.length - n + k];
      if (v === undefined || Number.isNaN(v)) continue;
      sum += v;
      if (v > top) top = v;
      count++;
    }
    out[k] = !count ? NaN : how === 'max' ? top : how === 'sum' ? sum : sum / count;
  }
  return out;
}

/** Il più alto dei valori, un po' più su per lasciare aria sopra la linea. */
function autoMax(lists: number[][], floor: number): number {
  let max = 0;
  for (const data of lists) for (const v of data) if (v > max) max = v;
  return Math.max(max * 1.15, floor);
}

/**
 * Un fondo scala adatto ai dati, per le linee che non ne hanno uno (frequenze, FPS): il più alto degli ultimi
 * `length` campioni, con un po' d'aria sopra, portato a un numero tondo. È scritto accanto al grafico come
 * riferimento: 40 e 20 si leggono, 34,5 e 17,25 no.
 */
export function autoScale(data: number[], length: number): number {
  const top = autoMax([data.length > length ? data.slice(data.length - length) : data], 1);
  const unit = 10 ** Math.floor(Math.log10(top));
  return unit * ([1, 1.5, 2, 2.5, 3, 4, 5, 6, 8].find((step) => step >= top / unit - 1e-9) ?? 10);
}

/**
 * Gli ultimi `length` campioni, a gruppi di `per`: ogni punto è la media del suo gruppo (i campioni mancanti non
 * contano; un gruppo senza campioni resta mancante). Un'ora di storico sono migliaia di campioni su poche
 * centinaia di pixel: disegnarli tutti costa e non si vede. Con `per` sotto 2 i campioni restano com'erano.
 * I gruppi sono legati ai campioni, non allo schermo (`newest` è il numero d'ordine dell'ultimo campione): mentre
 * il grafico scorre un campione resta nel suo gruppo, e un picco già disegnato non cambia altezza.
 * Restituisce anche a quale posto, tra i `length`, sta ogni punto: quello dell'ultimo campione del gruppo.
 */
export function reduce(data: number[], length: number, per: number, newest: number): { values: number[]; at: number[] } {
  const from = Math.max(0, data.length - length);
  const n = data.length - from;
  // Il posto del primo campione tra i `length` del grafico: i dati stanno a destra.
  const offset = length - n;
  if (per < 2) {
    return { values: data.slice(from), at: Array.from({ length: n }, (_, i) => offset + i) };
  }
  const values: number[] = [];
  const at: number[] = [];
  let group = NaN;
  let sum = 0;
  let count = 0;
  for (let i = 0; i < n; i++) {
    // Il numero d'ordine di questo campione: l'ultimo è `newest`, gli altri vengono prima.
    const g = Math.floor((newest - (n - 1 - i)) / per);
    if (g !== group) {
      if (i > 0) {
        values.push(count ? sum / count : NaN);
        at.push(offset + i - 1);
      }
      group = g;
      sum = 0;
      count = 0;
    }
    const v = data[from + i];
    if (!Number.isNaN(v)) {
      sum += v;
      count++;
    }
  }
  if (n > 0) {
    values.push(count ? sum / count : NaN);
    at.push(offset + n - 1);
  }
  return { values, at };
}

/**
 * Disegna una o più serie temporali su un canvas. Restituisce il fondo scala comune (quello delle linee che non
 * ne hanno uno loro).
 */
export function drawChart(canvas: HTMLCanvasElement, series: Series[], opts: ChartOptions): number {
  const dpr = window.devicePixelRatio || 1;
  const w = Math.max(1, Math.round(canvas.clientWidth * dpr));
  const h = Math.max(1, Math.round(canvas.clientHeight * dpr));
  if (canvas.width !== w) canvas.width = w;
  if (canvas.height !== h) canvas.height = h;
  const ctx = canvas.getContext('2d');
  if (!ctx) return 0;
  ctx.clearRect(0, 0, w, h);

  const length = Math.max(2, opts.length);
  const windowOf = (data: number[]) => (data.length > length ? data.slice(data.length - length) : data);
  const shared = opts.max ?? autoMax(series.filter((s) => s.max === undefined).map((s) => windowOf(s.data)), opts.floorMax ?? 1);

  const pad = (opts.pad ?? 6) * dpr;
  const plotH = h - pad * 2;
  // A destra resta lo spazio per il punto finale, che altrimenti verrebbe tagliato.
  const right = w - 6 * dpr;
  const step = right / (length - 1);
  const xOf = (place: number) => right - (length - 1 - place) * step;
  // Circa un punto ogni due pixel dello schermo, mai di più: quanti campioni fanno un punto è un numero intero,
  // e finché sarebbero meno di due si disegnano tutti.
  const per = Math.floor(length / Math.max(2, Math.floor(canvas.clientWidth / 2)));

  // Griglia: linee sottili, in secondo piano.
  ctx.strokeStyle = opts.gridColor;
  ctx.lineWidth = Math.max(1, dpr);
  ctx.beginPath();
  for (const f of opts.grid ?? [0, 0.5, 1]) {
    const y = Math.round(pad + plotH * f) + 0.5;
    ctx.moveTo(0, y);
    ctx.lineTo(w, y);
  }
  ctx.stroke();

  for (const s of series) {
    const { values, at } = reduce(s.data, length, per, opts.newest ?? 0);
    const n = values.length;
    if (n === 0) continue;
    const max = s.max !== undefined && s.max > 0 ? s.max : shared;
    // La linea finisce sul valore di adesso, dove sta il punto: non sulla media dell'ultimo tratto.
    const last = s.data[s.data.length - 1];
    if (!Number.isNaN(last)) values[n - 1] = last;
    const yOf = (v: number) => pad + plotH - (Math.min(Math.max(v, 0), max) / max) * plotH;

    // Soglie di colore: fasce orizzontali nette, dal valore zero (in basso) al fondo scala (in alto).
    // La trasparenza può variare con l'altezza: serve al riempimento, che sfuma verso il basso.
    const bands = sorted(s.thresholds);
    const bandPaint = (alphaBottom: number, alphaTop: number): CanvasGradient | null => {
      if (!bands.length) return null;
      const g = ctx.createLinearGradient(0, pad + plotH, 0, pad);
      const alphaAt = (t: number) => alphaBottom + (alphaTop - alphaBottom) * t;
      let from = 0;
      bands.forEach((b, i) => {
        // L'ultima fascia arriva sempre in cima: sopra tutti i limiti vale il suo colore.
        const to = b.to === undefined || i === bands.length - 1 ? 1 : Math.min(1, Math.max(from, b.to / max));
        if (to > from || (i === bands.length - 1 && from < 1)) {
          g.addColorStop(from, withAlpha(b.color, alphaAt(from)));
          g.addColorStop(to, withAlpha(b.color, alphaAt(to)));
          from = to;
        }
      });
      return g;
    };
    const bandLine = bandPaint(1, 1);
    const bandFill = s.fill ? bandPaint(0, 0.25) : null;

    // Tratti continui: un valore mancante interrompe la linea.
    const runs: [number, number][] = [];
    let start = -1;
    for (let i = 0; i < n; i++) {
      const ok = !Number.isNaN(values[i]);
      if (ok && start < 0) start = i;
      if ((!ok || i === n - 1) && start >= 0) {
        runs.push([start, ok ? i : i - 1]);
        start = -1;
      }
    }

    for (const [a, b] of runs) {
      if (s.fill && b > a) {
        const g = ctx.createLinearGradient(0, pad, 0, h);
        g.addColorStop(0, s.color + '40');
        g.addColorStop(1, s.color + '00');
        ctx.fillStyle = bandFill ?? g;
        ctx.beginPath();
        ctx.moveTo(xOf(at[a]), h - pad);
        for (let i = a; i <= b; i++) ctx.lineTo(xOf(at[i]), yOf(values[i]));
        ctx.lineTo(xOf(at[b]), h - pad);
        ctx.closePath();
        ctx.fill();
      }
      ctx.strokeStyle = bandLine ?? s.color;
      ctx.lineWidth = 2 * dpr;
      ctx.lineJoin = 'round';
      ctx.lineCap = 'round';
      ctx.beginPath();
      for (let i = a; i <= b; i++) {
        const x = xOf(at[i]);
        const y = yOf(values[i]);
        if (i === a) ctx.moveTo(x, y);
        else ctx.lineTo(x, y);
      }
      if (a === b) ctx.lineTo(xOf(at[a]) + 0.01, yOf(values[a]));
      ctx.stroke();
    }

    // Punto sull'ultimo valore (quello vero, non la media dell'ultimo tratto), con anello del colore della
    // scheda per staccarlo dalla linea.
    if (!Number.isNaN(last)) {
      ctx.beginPath();
      ctx.arc(xOf(length - 1), yOf(last), 4 * dpr, 0, Math.PI * 2);
      ctx.fillStyle = colorFor(last, s.thresholds) ?? s.color;
      ctx.fill();
      if (opts.surfaceColor) {
        ctx.lineWidth = 2 * dpr;
        ctx.strokeStyle = opts.surfaceColor;
        ctx.stroke();
      }
    }
  }
  return shared;
}
