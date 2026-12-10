<script lang="ts" module>
  /** Da dove si tira un widget per ridimensionarlo: bordo destro, bordo in basso, angolo. */
  export type Pull = 'e' | 's' | 'se';
</script>

<script lang="ts">
  // Le maniglie di un widget scelto, le stesse nell'anteprima e nell'appoggio. Stanno dentro il riquadro del
  // widget (che deve avere una posizione sua) e ne sporgono a destra e in basso.
  let { onstart }: { onstart: (e: PointerEvent, pull: Pull) => void } = $props();
</script>

{#each ['e', 's', 'se'] as const as pull (pull)}
  <div class="handle {pull}" onpointerdown={(e) => onstart(e, pull)}></div>
{/each}

<style>
  /* Grandi abbastanza da prenderle anche con l'anteprima rimpicciolita. */
  .handle {
    position: absolute;
    background: var(--series-1);
    border: 3px solid #fff;
    border-radius: 999px;
    box-shadow: 0 2px 8px rgba(0, 0, 0, 0.5);
    z-index: 4;
    touch-action: none;
  }
  .handle.e {
    right: -9px;
    top: 50%;
    width: 18px;
    height: 44px;
    margin-top: -22px;
    cursor: ew-resize;
  }
  .handle.s {
    bottom: -9px;
    left: 50%;
    width: 44px;
    height: 18px;
    margin-left: -22px;
    cursor: ns-resize;
  }
  .handle.se {
    right: -8px;
    bottom: -8px;
    width: 18px;
    height: 18px;
    cursor: nwse-resize;
  }
</style>
