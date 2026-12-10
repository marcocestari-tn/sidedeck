<script lang="ts">
  import { tr } from '../../lib/i18n';
  import type { Threshold } from '../../lib/layout';

  // I colori di «colore in base al valore», in piccolo: dicono che ci sono senza aprire niente.
  // Con un titolo suo, il pallino dice un'altra cosa: il colore di una linea di un grafico.

  let { bands, title }: { bands: Threshold[]; title?: string } = $props();
</script>

{#if bands.length}
  <span class="chips" title={title ?? (bands.some((b) => b.blink) ? tr('editor.ui.colourByValueBlink') : tr('editor.ui.colourByValue'))}>
    {#each bands as b, k (k)}<i style:background={b.color} class:bell={b.blink}></i>{/each}
  </span>
{/if}

<style>
  .chips {
    flex: none;
    display: flex;
    gap: 3px;
  }
  i {
    width: 8px;
    height: 8px;
    border-radius: 50%;
  }
  /* Fascia con lampeggio: il pallino ha un anello. */
  i.bell {
    box-shadow:
      0 0 0 1.5px #1c1c1c,
      0 0 0 3px var(--ink-2);
  }
</style>
