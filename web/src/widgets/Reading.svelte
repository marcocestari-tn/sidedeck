<script lang="ts">
  import type { Formatted } from '../lib/format';
  import { SEPARATOR } from '../lib/rows';

  // Il valore di una riga: numero e unità piccola. Più valori in fila («Elenca») sono separati da una barretta
  // in secondo piano, ognuno con la sua unità se non è la stessa per tutti.
  let { parts }: { parts: Formatted[] } = $props();
</script>

{#each parts as p, i (i)}{#if i}<span class="sep">{SEPARATOR}</span>{/if}{p.text}{#if p.unit}<span class="unit">{p.unit}</span>{/if}{/each}

<style>
  .unit {
    font-size: 0.72em;
    margin-left: 0.25em;
  }
  .sep {
    margin: 0 0.4em;
    color: var(--ink-2);
    font-weight: 400;
    opacity: 0.7;
  }
</style>
