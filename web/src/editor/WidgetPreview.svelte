<script lang="ts">
  import type { Layout, WidgetDef } from '../lib/layout';
  import { widgetComponents } from '../widgets';

  let {
    w,
    grid,
    device,
    maxW,
    maxH = 150,
  }: {
    w: WidgetDef;
    grid: Layout['grid'];
    device: { w: number; h: number };
    /** Spazio disponibile sullo schermo dell'editor: il widget viene rimpicciolito per starci. */
    maxW: number;
    maxH?: number;
  } = $props();

  // Il widget è disegnato alle misure che avrebbe sul tablet (stessi blocchi, stessi margini) e poi
  // rimpicciolito in blocco: quello che si vede qui è quello che si vedrà una volta piazzato.
  const cw = $derived((device.w - 2 * grid.padding - (grid.cols - 1) * grid.gap) / grid.cols);
  const ch = $derived((device.h - 2 * grid.padding - (grid.rows - 1) * grid.gap) / grid.rows);
  const realW = $derived(Math.max(40, w.w * cw + (w.w - 1) * grid.gap));
  const realH = $derived(Math.max(30, w.h * ch + (w.h - 1) * grid.gap));
  const scale = $derived(Math.min(maxW / realW, maxH / realH, 1));
  const Widget = $derived(widgetComponents[w.type]);
</script>

<div class="wrap" style="width:{realW * scale}px;height:{realH * scale}px">
  <div class="real" style="width:{realW}px;height:{realH}px;transform:scale({scale})">
    {#if Widget}
      <Widget {w} />
    {/if}
  </div>
</div>

<style>
  .wrap {
    position: relative;
    flex: none;
    pointer-events: none;
  }
  .real {
    position: absolute;
    left: 0;
    top: 0;
    transform-origin: 0 0;
  }
</style>
