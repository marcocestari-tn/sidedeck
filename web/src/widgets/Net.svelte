<script lang="ts">
  import { live, track, series, samplesFor, sampleCount } from '../lib/live.svelte';
  import { tr } from '../lib/i18n';
  import { DEFAULT_MINUTES, indexOf, type WidgetDef } from '../lib/layout';
  import { rate } from '../lib/format';
  import { drawChart } from '../lib/chart';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  let canvas = $state<HTMLCanvasElement>();
  // Misure della tela: quando cambiano (rotazione, card ridimensionata) il grafico si ridisegna.
  let cw = $state(0);
  let ch = $state(0);
  let scale = $state(0);

  const down = $derived(indexOf(w.down, live.sensors));
  const up = $derived(indexOf(w.up, live.sensors));
  const downNow = $derived(down >= 0 ? (live.values[down] ?? null) : null);
  const upNow = $derived(up >= 0 ? (live.values[up] ?? null) : null);
  const show = (v: number | null) => (v === null ? { text: '–', unit: '' } : rate(v));
  const downShown = $derived(show(downNow));
  const upShown = $derived(show(upNow));
  const scaleShown = $derived(rate(scale));
  const title = $derived(w.title ?? tr('widget.net.title'));

  /** Quanti campioni stanno nel grafico: i minuti scelti, alla cadenza con cui il PC legge i sensori. */
  const span = $derived(samplesFor(w.minutes ?? DEFAULT_MINUTES));

  $effect(() => {
    track(down, span);
    track(up, span);
  });

  $effect(() => {
    live.tick;
    cw;
    ch;
    if (!canvas) return;
    const css = getComputedStyle(canvas);
    // Un solo asse per entrambe le serie: stessa unità, stesso fondo scala.
    scale = drawChart(
      canvas,
      [
        { data: down >= 0 ? series(down) : [], color: css.getPropertyValue('--series-1').trim(), fill: true },
        { data: up >= 0 ? series(up) : [], color: css.getPropertyValue('--series-2').trim() },
      ],
      {
        length: span,
        newest: sampleCount(),
        floorMax: 64 * 1024,
        gridColor: css.getPropertyValue('--grid').trim(),
        surfaceColor: css.getPropertyValue('--surface').trim(),
      },
    );
  });
</script>

<div class="card">
  <div class="body">
    <div class="head">
      <Title {w} text={title} extra={live.netPrimary ?? undefined} />
      <div class="legend">
        <!-- La freccia dice quale serie è anche senza il colore; la parola sparisce solo nelle card strette. -->
        <div class="item" title={tr('widget.net.download')}>
          <svg class="arrow s1" viewBox="0 0 12 12" aria-hidden="true"><path d="M6 1.5v8M2.5 6.2 6 9.7l3.5-3.5" /></svg>
          <span class="lbl">{tr('widget.net.download')}</span>
          <span class="val">{downShown.text}<span class="unit">{downShown.unit}</span></span>
        </div>
        <div class="item" title={tr('widget.net.upload')}>
          <svg class="arrow s2" viewBox="0 0 12 12" aria-hidden="true"><path d="M6 10.5v-8M2.5 5.8 6 2.3l3.5 3.5" /></svg>
          <span class="lbl">{tr('widget.net.upload')}</span>
          <span class="val">{upShown.text}<span class="unit">{upShown.unit}</span></span>
        </div>
      </div>
    </div>
    <div class="plot">
      <canvas bind:this={canvas} bind:clientWidth={cw} bind:clientHeight={ch}></canvas>
      <div class="scale">{scaleShown.text} {scaleShown.unit}</div>
    </div>
  </div>
</div>

<style>
  .head {
    flex: none;
    display: flex;
    justify-content: space-between;
    align-items: baseline;
    gap: 12px;
  }
  .legend {
    flex: none;
    display: flex;
    gap: 0.9em;
    font-size: 2.8vmin;
    /* Segue anche la larghezza: in una card stretta i due numeri non devono togliere il posto al titolo. */
    font-size: clamp(15px, min(16cqmin, 5.8cqw), 32px);
  }
  /* Card stretta: i numeri restano grandi e il titolo rinuncia al nome della scheda di rete. */
  @container (max-width: 520px) {
    .head :global(.title .extra) {
      display: none;
    }
  }
  .item {
    display: flex;
    align-items: baseline;
    gap: 0.35em;
    white-space: nowrap;
  }
  .head :global(.title) {
    flex: 1 1 0;
  }
  .arrow {
    flex: none;
    width: 0.62em;
    height: 0.62em;
    align-self: center;
    fill: none;
    stroke-width: 2;
    stroke-linecap: round;
    stroke-linejoin: round;
  }
  .s1 {
    stroke: var(--series-1);
  }
  .s2 {
    stroke: var(--series-2);
  }
  /* Con i numeri grandi le parole "Download" e "Upload" toglierebbero spazio al titolo: sotto questa larghezza
     restano le frecce, che dicono la stessa cosa. */
  @container (max-width: 760px) {
    .lbl {
      display: none;
    }
    .val {
      min-width: 3.1em;
    }
  }
  .lbl {
    color: var(--ink-2);
    font-size: 0.6em;
  }
  .val {
    font-weight: 650;
    letter-spacing: -0.01em;
    min-width: 3.6em;
    text-align: right;
  }
  .val .unit {
    font-size: 0.55em;
    margin-left: 0.25em;
    letter-spacing: 0;
  }
  .plot {
    position: relative;
    flex: 1;
    min-height: 0;
    margin-top: 6px;
  }
  canvas {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
  }
  /* Etichetta del fondo scala, in alto a sinistra sul grafico. */
  .scale {
    position: absolute;
    left: 0;
    top: 0;
    padding: 1px 6px 2px 0;
    color: var(--ink-2);
    font-size: 1.9vmin;
    font-size: clamp(12px, 10cqmin, 19px);
    font-variant-numeric: tabular-nums;
  }
</style>
