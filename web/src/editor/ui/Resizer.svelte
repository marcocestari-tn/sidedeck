<script lang="ts">
  import { tr } from '../../lib/i18n';

  // Il bordo di un pannello laterale che si trascina per allargarlo o stringerlo. Sta dentro il pannello (che
  // deve avere una posizione sua), sul suo lato sinistro. Doppio clic: torna alla larghezza di partenza.
  let {
    width = $bindable(),
    min,
    max,
    initial,
    label,
  }: {
    /** La larghezza del pannello, in pixel. */
    width: number;
    min: number;
    max: number;
    /** La larghezza a cui si torna con il doppio clic. */
    initial: number;
    label: string;
  } = $props();

  let from: { x: number; width: number } | null = null;
  let dragging = $state(false);

  function down(e: PointerEvent) {
    if (e.button !== 0) return;
    e.preventDefault();
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
    from = { x: e.clientX, width };
    dragging = true;
  }

  function move(e: PointerEvent) {
    if (from) width = Math.round(Math.min(max, Math.max(min, from.width + from.x - e.clientX)));
  }

  function up() {
    from = null;
    dragging = false;
  }
</script>

<div
  class="resizer"
  class:dragging
  role="separator"
  aria-orientation="vertical"
  aria-label={label}
  title={tr('editor.ui.resizeHint', { label })}
  onpointerdown={down}
  onpointermove={move}
  onpointerup={up}
  onpointercancel={up}
  ondblclick={() => (width = Math.min(max, Math.max(min, initial)))}
></div>

<style>
  .resizer {
    position: absolute;
    left: -4px;
    top: 0;
    bottom: 0;
    width: 9px;
    z-index: 5;
    cursor: col-resize;
    touch-action: none;
  }
  /* Il filo che si vede: sottile, al centro della fascia che si prende. */
  .resizer::after {
    content: '';
    position: absolute;
    left: 3px;
    top: 0;
    bottom: 0;
    width: 3px;
    background: var(--series-1);
    opacity: 0;
    transition: opacity 0.12s;
  }
  .resizer:hover::after,
  .resizer.dragging::after {
    opacity: 1;
  }
</style>
