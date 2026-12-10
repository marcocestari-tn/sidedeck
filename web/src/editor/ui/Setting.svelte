<script lang="ts">
  import type { Snippet } from 'svelte';

  // Un'impostazione: a sinistra che cos'è e che cosa fa, a destra il suo comando (interruttore o pulsante).

  let { title, control, children }: { title: string; control: Snippet; children: Snippet } = $props();
</script>

<div class="setting ui-box">
  <div class="text">
    <div class="what">{title}</div>
    <p>{@render children()}</p>
  </div>
  {@render control()}
</div>

<style>
  .setting {
    display: flex;
    align-items: center;
    gap: 20px;
    padding: 14px 16px;
  }
  .text {
    flex: 1;
    min-width: 0;
  }
  .what {
    margin-bottom: 3px;
    font-weight: 600;
  }
  p {
    margin: 0;
    color: var(--ink-2);
    font-size: 13px;
    line-height: 1.5;
  }
</style>
