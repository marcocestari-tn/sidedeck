<script lang="ts">
  import { live } from '../lib/live.svelte';
  import { tr } from '../lib/i18n';
  import type { WidgetDef } from '../lib/layout';
  import { fmt, naturalMax } from '../lib/format';
  import { read, rowsFor } from '../lib/rows';
  import { bandFor } from '../lib/thresholds';
  import { blink, blinkWhile } from '../lib/blink.svelte';
  import Cells from './Cells.svelte';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  const r = $derived(read(w.sensors, w.agg, live.sensors, live.values));
  const shown = $derived(fmt(r.value, r.type));
  const max = $derived(w.max ?? naturalMax(r.type));
  const fill = $derived(w.bar && max && r.value !== null ? Math.min(100, Math.max(0, (r.value / max) * 100)) : null);
  const band = $derived(bandFor(r.value, w.thresholds));
  const custom = $derived(band?.color ?? null);
  const details = $derived(rowsFor(w.items, live.sensors, live.values));
  // Lampeggia per la fascia del valore oppure, come nell'indicatore, per quella di un dettaglio.
  const detailAlarm = $derived(details.find((d) => d.blink));
  const alarm = $derived(!!band?.blink || !!detailAlarm);
  const alarmColor = $derived(band?.blink ? custom : (detailAlarm?.color ?? null));
  blinkWhile(() => alarm);
</script>

<div class="card" class:alarm={alarm && blink.on} style:--alarm={alarm ? alarmColor : null}>
  <div class="body v" class:detailed={details.length > 0}>
    <Title {w} extra={w.type === 'fps' ? (live.game ?? undefined) : undefined} />
    <div class="value" class:missing={r.value === null}>
      <span class="num" style:color={w.colorValue ? custom : null}>{shown.text}</span>{#if shown.unit}<span class="unit">{shown.unit}</span>{/if}
      {#if !r.found && live.status === 'live'}
        <span class="note">{tr('widget.unavailable')}</span>
      {/if}
    </div>
    {#if fill !== null}
      <div class="bar"><div class="fill" style="width:{fill}%" style:background={custom}></div></div>
    {/if}
    {#if details.length}<Cells rows={details} stack />{/if}
  </div>
</div>

<style>
  .value {
    flex: 1;
    min-height: 0;
    display: flex;
    align-items: baseline;
    align-content: center;
    flex-wrap: wrap;
    gap: 0 0.22em;
    /* Limitato sia dall'altezza sia dalla larghezza: tre cifre più l'unità devono starci. */
    font-size: 6vmin;
    font-size: clamp(18px, min(40cqh, 24cqw), 96px);
    font-weight: 650;
    letter-spacing: -0.02em;
    line-height: 1;
    white-space: nowrap;
  }
  /* Con i dettagli sotto, il numero lascia loro una parte dell'altezza. */
  .detailed .value {
    font-size: clamp(18px, min(26cqh, 24cqw), 96px);
  }
  .bar + :global(.cells) {
    margin-top: 0.5em;
  }
  .unit {
    font-size: 0.45em;
    letter-spacing: 0;
  }
  .note {
    color: var(--ink-2);
    font-size: 0.3em;
    font-weight: 400;
    letter-spacing: 0;
    margin-left: 0.4em;
  }
  .missing {
    color: var(--ink-2);
  }
  .bar {
    flex: none;
    height: clamp(4px, 5cqh, 7px);
    border-radius: 999px;
    background: var(--track);
    overflow: hidden;
  }
  .fill {
    height: 100%;
    border-radius: 999px;
    background: var(--series-1);
    transition: width calc(0.7s * var(--move, 1)) cubic-bezier(0.22, 1, 0.36, 1);
  }
  /* Card bassa con i dettagli: sotto il numero non c'è altezza, stanno alla sua destra sulla stessa riga. */
  @container (min-height: 67px) and (max-height: 120px) {
    .body.v.detailed {
      display: grid;
      grid-template-columns: auto minmax(0, 1fr);
      grid-template-rows: auto minmax(0, 1fr) auto;
      column-gap: 16px;
    }
    .body.v.detailed :global(.title),
    .detailed .bar {
      grid-column: 1 / -1;
    }
    .detailed .value {
      align-self: center;
      font-size: clamp(18px, min(40cqh, 14cqw), 96px);
    }
    .body.v.detailed :global(.cells) {
      grid-area: 2 / 2;
      align-self: center;
      margin-top: 0;
      padding-top: 0;
      border-top: none;
    }
    .detailed .bar {
      grid-row: 3;
    }
  }
  /* Card bassa (griglie con tante righe, schermi piccoli): titolo e valore affiancati, barra sul bordo. */
  @container (max-height: 66px) {
    .body.v {
      position: relative;
      flex-direction: row;
      align-items: center;
      gap: 10px;
    }
    .body.v :global(.title) {
      flex: 1 1 0;
    }
    .value,
    .detailed .value {
      flex: none;
      font-size: clamp(16px, 44cqh, 40px);
    }
    .note,
    .body.v :global(.cells) {
      display: none;
    }
    .bar {
      position: absolute;
      left: 0;
      right: 0;
      bottom: 0;
      height: 3px;
      border-radius: 0;
    }
  }
</style>
