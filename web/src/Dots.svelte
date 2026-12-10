<script lang="ts">
  import { DOTS_BAND, pageName, type Page } from './lib/layout';
  import { tr } from './lib/i18n';

  // I pallini delle pagine, nella fascia in fondo allo schermo: uno per pagina, più largo quello della pagina
  // che si guarda. Li mostra chi ha più di una pagina (la dashboard e l'anteprima dell'editor): con una sola
  // non ci sono né i pallini né la fascia.
  let { pages, current, onpick }: { pages: Page[]; current: number; onpick: (index: number) => void } = $props();
</script>

<nav class="dots" style:height="{DOTS_BAND}px" aria-label={tr('app.pages')}>
  {#each pages as page, i (page.id)}
    <button class:on={i === current} onclick={() => onpick(i)} aria-label={pageName(page, i)} aria-current={i === current ? 'page' : undefined}></button>
  {/each}
</nav>

<style>
  .dots {
    position: absolute;
    left: 0;
    right: 0;
    bottom: 0;
    display: flex;
    justify-content: center;
  }
  /* Il pulsante è alto quanto la fascia: il pallino è piccolo, il punto da toccare no. */
  .dots button {
    display: grid;
    place-items: center;
    padding: 0 4px;
    border: 0;
    background: none;
    cursor: pointer;
  }
  .dots button::before {
    content: '';
    width: 8px;
    height: 8px;
    border-radius: 4px;
    background: var(--ink-2);
    opacity: 0.45;
  }
  .dots button.on::before {
    width: 22px;
    background: var(--ink);
    opacity: 0.9;
  }
</style>
