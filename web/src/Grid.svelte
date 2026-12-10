<script lang="ts">
  import type { Grid, WidgetDef } from './lib/layout';
  import { tr } from './lib/i18n';
  import { widgetComponents as types } from './widgets';

  let { grid, widgets }: { grid: Grid; widgets: WidgetDef[] } = $props();
</script>

<!-- Una pagina: lo schermo è diviso in blocchi uguali e ogni widget occupa un rettangolo di blocchi interi. -->
<div class="grid" style="--cols:{grid.cols};--rows:{grid.rows};--gap:{grid.gap}px;--pad:{grid.padding}px">
  {#each widgets as w (w.id)}
    {@const Widget = types[w.type]}
    <div class="cell" style="grid-column:{w.x + 1} / span {w.w};grid-row:{w.y + 1} / span {w.h}">
      {#if Widget}
        <Widget {w} />
      {:else}
        <div class="card"><div class="body"><div class="title">{tr('app.unknownWidget', { type: w.type })}</div></div></div>
      {/if}
    </div>
  {/each}
</div>

<style>
  .grid {
    box-sizing: border-box;
    width: 100%;
    height: 100%;
    display: grid;
    grid-template-columns: repeat(var(--cols), minmax(0, 1fr));
    grid-template-rows: repeat(var(--rows), minmax(0, 1fr));
    gap: var(--gap);
    padding: var(--pad);
  }
  .cell {
    min-width: 0;
    min-height: 0;
  }
</style>
