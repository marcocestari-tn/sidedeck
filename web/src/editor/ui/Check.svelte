<script lang="ts">
  import type { Snippet } from 'svelte';

  // Una spunta con il suo testo.

  let {
    checked,
    onchange,
    title,
    children,
  }: {
    checked: boolean;
    onchange: (checked: boolean) => void;
    title?: string;
    children: Snippet;
  } = $props();
</script>

<label class="check" {title}>
  <input type="checkbox" {checked} onchange={(e) => onchange(e.currentTarget.checked)} />
  <span>{@render children()}</span>
</label>

<style>
  .check {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 32px;
    font-size: 13px;
    cursor: pointer;
  }
  input {
    flex: none;
    width: 17px;
    height: 17px;
    margin: 0;
    accent-color: var(--series-1);
  }
  input:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
