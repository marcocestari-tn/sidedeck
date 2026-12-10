<script lang="ts">
  import type { Snippet } from 'svelte';

  // Un campo con la sua etichetta sopra. Il controllo dentro porta la classe "ui-input" (ui.css).

  let { label, children }: { label: string; children: Snippet } = $props();
</script>

<label class="field">
  <span>{label}</span>
  {@render children()}
</label>

<style>
  .field {
    display: flex;
    flex-direction: column;
    gap: 5px;
    min-width: 0;
  }
  .field > span {
    color: var(--ink-2);
    font-size: 12px;
  }
</style>
