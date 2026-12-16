<script lang="ts">
  import { live } from '../lib/live.svelte';
  import { tr } from '../lib/i18n';
  import { RING_PLACE, indexOf, type WidgetDef } from '../lib/layout';
  import { fmt, naturalMax } from '../lib/format';
  import { read, rowsFor } from '../lib/rows';
  import { bandFor, lineColor, withAlpha } from '../lib/thresholds';
  import { blink, blinkWhile } from '../lib/blink.svelte';
  import Cells from './Cells.svelte';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  const R = 41;
  const C = 2 * Math.PI * R;
  const SWEEP = 0.75; // arco di 270 gradi, aperto in basso
  // L'anello sottile sta fuori dall'arco, staccato da lui quanto basta perché si leggano come due cose.
  const RR = 48;
  const RC = 2 * Math.PI * RR;

  // Uno o più sensori: con più di uno vale l'operazione scelta (somma, media, massimo).
  const r = $derived(read(w.sensors, w.agg, live.sensors, live.values));
  const value = $derived(r.value);
  const firstName = $derived(live.sensors[indexOf(w.sensors?.[0], live.sensors)]?.name);
  const shown = $derived(fmt(value, r.type));
  const max = $derived(w.max ?? naturalMax(r.type) ?? 100);
  const frac = $derived(value === null ? 0 : Math.min(1, Math.max(0, value / max)));
  const details = $derived(rowsFor(w.items, live.sensors, live.values));
  // Soglie di colore scelte dall'utente: comandano loro il colore dell'arco (e del suo bagliore).
  const band = $derived(bandFor(value, w.thresholds));
  const custom = $derived(band?.color ?? null);

  // L'anello: il suo valore, il suo fondo scala (senza uno, l'anello resta vuoto e si legge solo il numero) e il
  // suo colore, che è anche quello del suo numero: è così che si capisce di chi è.
  const ring = $derived(w.ring);
  const rr = $derived(ring ? read(ring.sensors, ring.agg, live.sensors, live.values) : null);
  const ringShown = $derived(rr ? fmt(rr.value, rr.type) : null);
  const ringMax = $derived(ring ? (ring.max ?? naturalMax(rr?.type)) : null);
  const ringFrac = $derived(rr?.value == null || !ringMax ? null : Math.min(1, Math.max(0, rr.value / ringMax)));
  const ringBand = $derived(ring ? bandFor(rr?.value, ring.thresholds) : null);
  const ringColor = $derived(ring ? (ringBand?.color ?? lineColor(ring.color, RING_PLACE)) : null);

  // Fascia con lampeggio: il contorno del widget si accende e si spegne nel colore della soglia.
  // Vale anche per l'anello e per un dettaglio: se è lui in una fascia con lampeggio, lampeggia la card nel suo colore.
  const detailAlarm = $derived(details.find((d) => d.blink));
  const alarm = $derived(!!band?.blink || !!ringBand?.blink || !!detailAlarm);
  const alarmColor = $derived(band?.blink ? custom : ringBand?.blink ? ringBand.color : (detailAlarm?.color ?? null));
  blinkWhile(() => alarm);
</script>

<div class="card" class:alarm={alarm && blink.on} style:--alarm={alarm ? alarmColor : null}>
  <div class="body">
    <Title {w} text={w.title ?? firstName} />
    <!-- Il riquadro taglia lo spazio vuoto sotto l'apertura dell'arco; con l'anello si allarga quanto lui. -->
    <svg
      viewBox={ring ? '0 0 100 86' : '0 3 100 82'}
      preserveAspectRatio="xMidYMid meet"
      role="img"
      aria-label="{w.title ?? ''} {shown.text} {shown.unit}{ringShown ? ` · ${ringShown.text} ${ringShown.unit}` : ''}"
    >
      <g transform="rotate(135 50 50)" fill="none" stroke-linecap="round">
        <circle cx="50" cy="50" r={R} stroke-width="7.5" stroke="var(--track)" stroke-dasharray="{C * SWEEP} {C}" />
        {#if value !== null}
          <circle
            class="arc"
            cx="50"
            cy="50"
            r={R}
            stroke-width="7.5"
            stroke-dasharray="{Math.max(0.01, C * SWEEP * frac)} {C}"
            style:stroke={custom}
            style:filter={custom ? `drop-shadow(0 0 2.5px ${withAlpha(custom, 0.55)})` : null}
          />
        {/if}
        {#if ring}
          <circle cx="50" cy="50" r={RR} stroke-width="2.6" stroke="var(--track)" stroke-dasharray="{RC * SWEEP} {RC}" />
          {#if ringFrac !== null}
            <circle class="ring" cx="50" cy="50" r={RR} stroke-width="2.6" stroke-dasharray="{Math.max(0.01, RC * SWEEP * ringFrac)} {RC}" style:stroke={ringColor} />
          {/if}
        {/if}
      </g>
      <text class="num" x="50" y={ring ? 54 : 57} text-anchor="middle" style:fill={w.colorValue ? custom : null}>
        {shown.text}<tspan class="u" dx="1.5">{shown.unit}</tspan>
      </text>
      {#if ringShown}
        <text class="sub" x="50" y="69.5" text-anchor="middle" style:fill={ringColor}>
          {ringShown.text}<tspan class="su" dx="1">{ringShown.unit}</tspan>
        </text>
      {/if}
      {#if !r.found && live.status === 'live'}
        <text class="note" x="50" y={ring ? 79 : 71} text-anchor="middle">{tr('widget.unavailable')}</text>
      {/if}
    </svg>
    {#if details.length}<Cells rows={details} />{/if}
  </div>
</div>

<style>
  svg {
    flex: 1;
    min-height: 0;
    width: 100%;
    margin-top: 2px;
  }
  .arc {
    stroke: var(--series-1);
    filter: drop-shadow(0 0 2.5px rgba(51, 140, 237, 0.55));
    transition: stroke-dasharray calc(0.7s * var(--move, 1)) cubic-bezier(0.22, 1, 0.36, 1);
  }
  .ring {
    transition: stroke-dasharray calc(0.7s * var(--move, 1)) cubic-bezier(0.22, 1, 0.36, 1);
  }
  .num {
    fill: var(--ink);
    font-size: 27px;
    font-weight: 650;
    letter-spacing: -0.02em;
  }
  .u {
    fill: var(--ink-2);
    font-size: 11px;
    font-weight: 400;
    letter-spacing: 0;
  }
  .sub {
    font-size: 12px;
    font-weight: 600;
    font-variant-numeric: tabular-nums;
  }
  .su {
    font-size: 8.5px;
    font-weight: 400;
    opacity: 0.8;
  }
  .note {
    fill: var(--ink-2);
    font-size: 7px;
  }
</style>
