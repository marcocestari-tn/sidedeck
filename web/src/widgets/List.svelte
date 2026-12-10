<script lang="ts">
  import { live } from '../lib/live.svelte';
  import type { WidgetDef } from '../lib/layout';
  import { rowsFor } from '../lib/rows';
  import { blink, blinkWhile } from '../lib/blink.svelte';
  import Cells from './Cells.svelte';
  import Icon from './Icon.svelte';
  import Reading from './Reading.svelte';
  import Title from './Title.svelte';

  let { w }: { w: WidgetDef } = $props();

  const rows = $derived(rowsFor(w.items, live.sensors, live.values));
  // Una riga in una fascia con lampeggio fa lampeggiare il contorno della card nel colore di quella fascia.
  const alarmRow = $derived(rows.find((r) => r.blink));
  blinkWhile(() => alarmRow);
</script>

<div class="card" class:alarm={!!alarmRow && blink.on} style:--alarm={alarmRow?.color ?? null}>
  <div class="body">
    <Title {w} />
    {#if w.cells}
      <Cells {rows} fill />
    {:else}
      <div class="rows">
        {#each rows as r, i (i)}
          <div class="row">
            <span class="label">{#if r.icon}<Icon name={r.icon} />{/if}{r.label}</span>
            <span class="val" class:missing={r.missing} style:color={r.color}><Reading parts={r.parts} /></span>
          </div>
        {/each}
      </div>
    {/if}
  </div>
</div>

<style>
  .rows {
    flex: 1;
    min-height: 0;
    display: flex;
    flex-direction: column;
    justify-content: space-around;
    margin-top: 0.2em;
    font-size: 2.4vmin;
    font-size: clamp(13px, min(12.5cqh, 7.2cqw), 30px);
  }
  .row {
    flex: 1;
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 0.6em;
    white-space: nowrap;
    border-top: 1px solid var(--grid);
  }
  .row:first-child {
    border-top: none;
  }
  .label {
    color: var(--ink-2);
    font-size: 0.82em;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .val {
    flex: none;
    font-weight: 600;
  }
  .missing {
    color: var(--ink-2);
  }
</style>
