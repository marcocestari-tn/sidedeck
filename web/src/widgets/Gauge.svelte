<script lang="ts">
  import { live } from '../lib/live.svelte';
  import { tr } from '../lib/i18n';
  import { indexOf, type WidgetDef } from '../lib/layout';
  import { fmt, naturalMax } from '../lib/format';
  import { read, rowsFor } from '../lib/rows';
  import { bandFor, withAlpha } from '../lib/thresholds';
  import { blink, blinkWhile } from '../lib/blink.svelte';
  import Cells from './Cells.svelte';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  const R = 41;
  const C = 2 * Math.PI * R;
  const SWEEP = 0.75; // arco di 270 gradi, aperto in basso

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
  // Fascia con lampeggio: il contorno del widget si accende e si spegne nel colore della soglia.
  // Vale anche per un dettaglio: se è lui in una fascia con lampeggio, lampeggia la card nel suo colore.
  const detailAlarm = $derived(details.find((d) => d.blink));
  const alarm = $derived(!!band?.blink || !!detailAlarm);
  const alarmColor = $derived(band?.blink ? custom : (detailAlarm?.color ?? null));
  blinkWhile(() => alarm);
</script>

<div class="card" class:alarm={alarm && blink.on} style:--alarm={alarm ? alarmColor : null}>
  <div class="body">
    <Title {w} text={w.title ?? firstName} />
    <!-- Il riquadro taglia lo spazio vuoto sotto l'apertura dell'arco. -->
    <svg viewBox="0 3 100 82" preserveAspectRatio="xMidYMid meet" role="img" aria-label="{w.title ?? ''} {shown.text} {shown.unit}">
      <g transform="rotate(135 50 50)" fill="none" stroke-width="7.5" stroke-linecap="round">
        <circle cx="50" cy="50" r={R} stroke="var(--track)" stroke-dasharray="{C * SWEEP} {C}" />
        {#if value !== null}
          <circle
            class="arc"
            cx="50"
            cy="50"
            r={R}
            stroke-dasharray="{Math.max(0.01, C * SWEEP * frac)} {C}"
            style:stroke={custom}
            style:filter={custom ? `drop-shadow(0 0 2.5px ${withAlpha(custom, 0.55)})` : null}
          />
        {/if}
      </g>
      <text class="num" x="50" y="57" text-anchor="middle" style:fill={w.colorValue ? custom : null}>
        {shown.text}<tspan class="u" dx="1.5">{shown.unit}</tspan>
      </text>
      {#if !r.found && live.status === 'live'}
        <text class="note" x="50" y="71" text-anchor="middle">{tr('widget.unavailable')}</text>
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
  .note {
    fill: var(--ink-2);
    font-size: 7px;
  }
</style>
