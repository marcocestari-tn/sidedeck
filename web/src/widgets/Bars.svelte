<script lang="ts">
  import { live } from '../lib/live.svelte';
  import { tr } from '../lib/i18n';
  import { indexesOf, type WidgetDef } from '../lib/layout';
  import { fmt, naturalMax } from '../lib/format';
  import { bandFor, colorFor } from '../lib/thresholds';
  import { blink, blinkWhile } from '../lib/blink.svelte';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  const idxs = $derived(indexesOf(w.sensors, live.sensors));
  const type = $derived(idxs.length ? live.sensors[idxs[0]].type : undefined);
  const vals = $derived(idxs.map((i) => live.values[i] ?? null));
  const peak = $derived(vals.reduce<number | null>((m, v) => (v === null ? m : m === null ? v : Math.max(m, v)), null));
  // Fondo scala: quello scelto, poi quello naturale del tipo (100 per % e °C); altrimenti la barra più alta fa da riferimento.
  const max = $derived(w.max ?? naturalMax(type) ?? Math.max(peak ?? 0, 1e-9));
  const shown = $derived(fmt(peak, type));
  // Il numero "picco" prende il colore della fascia del picco; il lampeggio scatta se una barra qualsiasi è in una fascia che lampeggia.
  const peakBand = $derived(bandFor(peak, w.thresholds));
  const alarmBand = $derived(peakBand?.blink ? peakBand : (vals.map((v) => bandFor(v, w.thresholds)).find((b) => b?.blink) ?? null));
  blinkWhile(() => alarmBand);
</script>

<div class="card" class:alarm={alarmBand && blink.on} style:--alarm={alarmBand?.color ?? null}>
  <div class="body">
    <div class="head">
      <Title {w} />
      {#if peak !== null}
        <div class="now"><span class="k">{tr('widget.bars.peak')}</span><span style:color={w.colorValue ? (peakBand?.color ?? null) : null}>{shown.text}</span><span class="unit">{shown.unit}</span></div>
      {:else if idxs.length === 0 && live.status === 'live'}
        <div class="now"><span class="k">{tr('widget.unavailable')}</span></div>
      {/if}
    </div>
    <div class="bars">
      {#each vals as v, i (idxs[i])}
        <div class="track">
          <!-- Con le soglie di colore ogni barra prende il colore del proprio valore. -->
          <div class="fill" style="height:{v === null ? 0 : Math.min(100, Math.max(0, (v / max) * 100))}%" style:background={colorFor(v, w.thresholds)}></div>
        </div>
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
  .now .k {
    color: var(--ink-2);
    font-size: 0.62em;
    font-weight: 400;
    letter-spacing: 0;
    margin-right: 0.5em;
  }
  .now .unit {
    font-size: 0.62em;
    margin-left: 0.15em;
    letter-spacing: 0;
  }
  .bars {
    flex: 1;
    min-height: 0;
    display: flex;
    align-items: stretch;
    gap: clamp(2px, 0.9cqw, 6px);
    margin-top: 8px;
    border-bottom: 1px solid var(--axis);
  }
  .track {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: flex-end;
    background: rgba(255, 255, 255, 0.035);
    border-radius: 4px 4px 0 0;
  }
  .fill {
    width: 100%;
    min-height: 2px;
    background: var(--series-1);
    border-radius: 4px 4px 0 0;
    transition: height calc(0.6s * var(--move, 1)) cubic-bezier(0.22, 1, 0.36, 1);
  }
</style>
