<script lang="ts">
  import { untrack } from 'svelte';
  import { live, track, series, samplesFor, sampleCount } from '../lib/live.svelte';
  import { DEFAULT_AGG, DEFAULT_MINUTES, MAX_LINES, indexesOf, type Agg, type Threshold, type WidgetDef } from '../lib/layout';
  import { fmt, naturalMax, scaleMarks, type Formatted } from '../lib/format';
  import { autoScale, combine, drawChart } from '../lib/chart';
  import { reduce } from '../lib/rows';
  import { bandFor, lineColor } from '../lib/thresholds';
  import { blink, blinkWhile } from '../lib/blink.svelte';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  /**
   * Una linea del grafico: una riga del widget. Di solito è un sensore; se sono più di uno la linea è il loro
   * massimo, la loro somma o la loro media, campione per campione.
   */
  type Line = { idxs: number[]; how: 'max' | 'sum' | 'avg'; label: string; max?: number; thresholds?: Threshold[]; /** Colore, come valore CSS: #rrggbb oppure var(--series-N). */ paint: string };

  /** «Elenca» qui non ha senso (una linea è un numero solo): vale come il massimo, come per il colore delle righe. */
  const howOf = (agg: Agg | undefined) => ((agg ?? DEFAULT_AGG) === 'each' ? 'max' : (agg ?? DEFAULT_AGG)) as Line['how'];

  const lines = $derived<Line[]>(
    (w.items ?? []).slice(0, MAX_LINES).map((item, i) => ({
      idxs: indexesOf(item.sensors, live.sensors),
      how: howOf(item.agg),
      label: item.label,
      max: item.max,
      thresholds: item.thresholds,
      paint: lineColor(item.color, i),
    })),
  );
  /** Il tipo di sensore di una linea: quello del primo, come per i valori degli altri widget. */
  const typeOf = (l: Line) => (l.idxs.length ? live.sensors[l.idxs[0]].type : undefined);
  /** Il fondo scala che si sa senza guardare i dati: quello scritto, o quello del tipo di sensore. */
  const knownMax = (l: Line) => (l.max !== undefined && l.max > 0 ? l.max : naturalMax(typeOf(l)));
  /**
   * Più linee: ognuna ha la sua striscia, una sotto l'altra, con il nome a sinistra e il valore a destra. Stesso
   * tempo per tutte, una scala per ciascuna: percentuali, gradi e megabyte non si sovrappongono mai.
   * Con una linea sola la striscia è il grafico intero e il valore sta in testa, accanto al titolo.
   */
  const many = $derived(lines.length > 1);
  /** Quello che si legge di ogni linea: il valore di adesso e la fascia in cui cade, se ha soglie. */
  const readings = $derived(
    lines.map((l) => {
      const value = reduce(live.values, l.idxs, l.idxs.length > 1 ? l.how : undefined);
      return { label: l.label, shown: fmt(value, typeOf(l)), band: bandFor(value, l.thresholds) };
    }),
  );
  const info = $derived(lines[0]?.idxs.length ? live.sensors[lines[0].idxs[0]] : null);
  /** La prima linea che chiede il lampeggio: lampeggia la card, col suo colore. */
  const band = $derived(readings.find((r) => r.band?.blink)?.band ?? null);
  const alarm = $derived(!!band);
  blinkWhile(() => alarm);

  /** Quanti campioni stanno nel grafico: i minuti scelti, alla cadenza con cui il PC legge i sensori. */
  const span = $derived(samplesFor(w.minutes ?? DEFAULT_MINUTES));

  $effect(() => {
    for (const l of lines) for (const idx of l.idxs) track(idx, span);
  });

  // Le strisce stanno in una griglia sola (nome, riferimenti, disegno, valore): il disegno ha la stessa
  // larghezza in tutte, così lo stesso istante è alla stessa distanza dal bordo.
  // Quella larghezza non deve seguire i numeri che cambiano (da 5 % a 100 %, da MHz a GHz): le colonne dei
  // valori e dei riferimenti hanno una larghezza minima che può solo crescere, e che parte già dal numero più
  // lungo che ci si aspetta (il fondo scala). Riparte quando cambiano le linee.
  /** Quanto è largo un numero con la sua unità, in cifre: l'unità è scritta più piccola, ma con lettere più larghe. */
  const chars = (f: Formatted, unit: number) => Math.ceil((f.text.length + (f.unit ? f.unit.length * unit + 0.4 : 0)) * 2) / 2;
  const wiring = $derived(JSON.stringify((w.items ?? []).map((item) => [item.sensors, item.agg, item.max])));
  let wide = $state(0);
  let refWide = $state(0);
  const wired = { wide: '', refWide: '' };
  /** Allarga una colonna, mai la stringe; con linee nuove si riparte da quello che serve adesso. */
  function widen(column: 'wide' | 'refWide', need: number) {
    untrack(() => {
      const fresh = wired[column] !== wiring;
      wired[column] = wiring;
      if (column === 'wide' && (fresh || need > wide)) wide = need;
      if (column === 'refWide' && (fresh || need > refWide)) refWide = need;
    });
  }
  $effect(() => {
    widen('wide', Math.max(0, ...lines.map((l, i) => Math.max(chars(readings[i].shown, 0.75), knownMax(l) ? chars(fmt(knownMax(l), typeOf(l)), 0.75) : 0))));
  });

  // I riferimenti a sinistra di ogni disegno: quanto vale la riga in alto e quella in basso (zero), e la metà
  // quando la striscia è alta abbastanza da farcela stare. Una linea ancora senza dati non ne ha.
  type Mark = { top: string; half: string; unit: string };
  let marks = $state<(Mark | null)[]>([]);
  /** La metà si scrive, e la sua riga si disegna, solo se sta tra il riferimento in alto e lo zero: si misura. */
  let half = $state(false);
  /** L'altezza di una riga di riferimento, presa da un carattere di prova: i riferimenti veri possono non esserci. */
  let refHeight = $state(0);

  let box = $state<HTMLElement>();
  let canvases = $state<(HTMLCanvasElement | undefined)[]>([]);
  // Misure del riquadro: quando cambiano (rotazione, card ridimensionata) i grafici si ridisegnano.
  let bw = $state(0);
  let bh = $state(0);

  $effect(() => {
    live.tick;
    bw;
    bh;
    wide;
    refWide;
    if (!box) return;
    // I colori si leggono dalla pagina una volta per card, non una per striscia.
    const css = getComputedStyle(box);
    const gridColor = css.getPropertyValue('--grid').trim();
    const surfaceColor = css.getPropertyValue('--surface').trim();
    const tall = (canvases[0]?.clientHeight ?? 0) >= refHeight * 3 + 6;
    if (tall !== half) half = tall;
    const next: (Mark | null)[] = [];
    lines.forEach((l, i) => {
      const canvas = canvases[i];
      if (!canvas) return;
      const data = l.idxs.length ? combine(l.idxs.map(series), l.how) : [];
      // Ogni linea ha il suo fondo scala: quello scritto, quello del tipo di sensore, o uno adatto ai suoi valori.
      const max = knownMax(l) ?? autoScale(data, span);
      drawChart(
        canvas,
        l.idxs.length
          ? [
              {
                data,
                // Sulla tela un colore di serie va letto dalla pagina: lì var(...) non vale.
                color: l.paint.startsWith('var(') ? css.getPropertyValue(l.paint.slice(4, -1)).trim() : l.paint,
                fill: true,
                max,
                thresholds: l.thresholds,
              },
            ]
          : [],
        { length: span, newest: sampleCount(), gridColor, surfaceColor, pad: many ? 5 : 6, grid: tall ? [0, 0.5, 1] : [0, 1] },
      );
      next[i] = data.some((v) => !Number.isNaN(v)) ? scaleMarks(max, typeOf(l)) : null;
    });
    // Si riscrive solo se è cambiato qualcosa: succede di rado, il disegno invece è a ogni campione.
    if (JSON.stringify(next) !== JSON.stringify(untrack(() => marks))) marks = next;
    widen('refWide', Math.max(0, ...next.map((m) => (m ? Math.max(chars({ text: m.top, unit: m.unit }, 0.85), m.half.length) : 0))));
  });
</script>

<div class="card" class:alarm={alarm && blink.on} style:--alarm={band?.color ?? null}>
  <div class="body">
    <div class="head">
      <Title {w} text={w.title ?? info?.name} />
      {#if !many && readings.length}
        <div class="now"><span>{readings[0].shown.text}</span><span class="unit">{readings[0].shown.unit}</span></div>
      {/if}
    </div>
    <div class="strips" class:many bind:this={box} bind:clientWidth={bw} bind:clientHeight={bh} style:--n={Math.max(1, lines.length)} style:--wide={wide} style:--refwide={refWide}>
      <span class="probe" aria-hidden="true" bind:clientHeight={refHeight}>0</span>
      {#each lines as l, i (i)}
        {@const m = marks[i]}
        {#if many}<span class="name" style:grid-row={i + 1} title={l.label || undefined}>{l.label}</span>{/if}
        <div class="scale" style:grid-row={i + 1} aria-hidden="true">
          {#if m}
            <div class="ref top">{m.top}{#if m.unit}<span class="unit">{m.unit}</span>{/if}</div>
            {#if half}<div class="ref half">{m.half}</div>{/if}
            <div class="ref zero">0</div>
          {/if}
        </div>
        <canvas style:grid-row={i + 1} bind:this={canvases[i]}></canvas>
        {#if many}<span class="val" style:grid-row={i + 1}>{readings[i].shown.text}<span class="unit">{readings[i].shown.unit}</span></span>{/if}
      {/each}
    </div>
  </div>
</div>

<style>
  .head {
    flex: none;
    display: flex;
    justify-content: space-between;
    align-items: baseline;
    gap: 10px;
  }
  /* Nelle card strette è il titolo a cedere spazio (con i puntini), mai il valore. */
  .head :global(.title) {
    flex: 1 1 0;
  }
  .now {
    flex: none;
    white-space: nowrap;
    font-size: 3vmin;
    font-size: clamp(16px, 18cqmin, 34px);
    font-weight: 650;
    letter-spacing: -0.01em;
  }
  .now .unit {
    font-size: 0.62em;
    margin-left: 0.2em;
    letter-spacing: 0;
  }
  /* Una riga per linea, tutte alte uguali. Con una linea sola: riferimenti e disegno. Con più linee: nome,
     riferimenti, disegno e valore, e i testi seguono l'altezza di una striscia (quella della card, tolta la
     testa, divisa per le linee). */
  .strips {
    flex: 1;
    min-height: 0;
    position: relative;
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    grid-auto-rows: minmax(0, 1fr);
    column-gap: 8px;
    row-gap: 4px;
    margin-top: 6px;
    --ref: clamp(11px, 6.4cqmin, 17px);
  }
  .strips.many {
    grid-template-columns: fit-content(32%) auto minmax(0, 1fr) auto;
    column-gap: 10px;
    --fs: 2.6vmin;
    --fs: clamp(14px, min(calc((100cqh - 62px) / var(--n) * 0.46), 6.4cqw), 30px);
    --ref: clamp(10px, calc(var(--fs) * 0.52), 14px);
  }
  .name {
    grid-column: 1;
    align-self: center;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    color: var(--ink-2);
    font-size: max(11px, calc(var(--fs) * 0.66));
  }
  .scale {
    grid-column: 1;
    display: grid;
    min-width: calc(var(--refwide) * 1ch);
    color: var(--ink-2);
    font-size: var(--ref);
    line-height: 1.15;
    font-variant-numeric: tabular-nums;
  }
  canvas {
    grid-column: 2;
    display: block;
    width: 100%;
    height: 100%;
    min-width: 0;
    min-height: 0;
  }
  .many .scale {
    grid-column: 2;
  }
  .many canvas {
    grid-column: 3;
  }
  .val {
    grid-column: 4;
    align-self: center;
    min-width: calc(var(--wide) * 1ch);
    text-align: right;
    white-space: nowrap;
    font-size: var(--fs);
    font-weight: 650;
    letter-spacing: -0.01em;
    font-variant-numeric: tabular-nums;
  }
  .val .unit {
    font-size: 0.58em;
    font-weight: 500;
    margin-left: 0.25em;
    letter-spacing: 0;
    color: var(--ink-2);
  }
  /* I riferimenti stanno sulle righe della griglia del disegno: in alto, a metà e in basso. Tutti nella stessa
     cella: la colonna è larga quanto il più lungo. Testo piccolo e in secondo piano: servono a orientarsi. */
  .ref {
    grid-area: 1 / 1;
    justify-self: end;
    white-space: nowrap;
  }
  .ref.top {
    align-self: start;
  }
  .ref.half {
    align-self: center;
  }
  .ref.zero {
    align-self: end;
  }
  .ref .unit {
    font-size: 0.8em;
    margin-left: 0.25em;
  }
  .probe {
    position: absolute;
    visibility: hidden;
    pointer-events: none;
    font-size: var(--ref);
    line-height: 1.15;
  }
  /* Nelle card piccole il disegno si tiene tutto lo spazio. */
  @container (max-width: 360px) or (max-height: 130px) {
    .scale {
      display: none;
    }
  }
</style>
