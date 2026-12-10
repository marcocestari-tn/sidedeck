<script lang="ts">
  import type { Snippet } from 'svelte';

  // Una sezione del pannello o di una finestra: il titolo e sotto il contenuto.
  // Le sezioni sono separate da una riga sottile.

  let {
    title,
    aside,
    children,
  }: {
    title?: string;
    /** Sulla riga del titolo, a destra: l'azione che riguarda tutta la sezione (un pulsante piccolo). */
    aside?: Snippet;
    children: Snippet;
  } = $props();
</script>

<section>
  {#if aside}
    <div class="head">
      <h3>{title}</h3>
      {@render aside()}
    </div>
  {:else if title}
    <h3>{title}</h3>
  {/if}
  {@render children()}
</section>

<style>
  section {
    display: flex;
    flex-direction: column;
    gap: 10px;
    padding: 16px 0;
    border-top: 1px solid var(--border);
  }
  section:first-child {
    border-top: none;
  }
  .head {
    display: flex;
    align-items: center;
    gap: 10px;
  }
  .head h3 {
    flex: 1;
  }
  h3 {
    min-width: 0;
    min-height: 20px;
    margin: 0;
    font-size: 13px;
    font-weight: 600;
    line-height: 20px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
</style>
