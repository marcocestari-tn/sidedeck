<script lang="ts">
  import { untrack } from 'svelte';
  import { dotsBand, pageName, type Layout } from './lib/layout';
  import { live } from './lib/live.svelte';
  import Grid from './Grid.svelte';
  import Dots from './Dots.svelte';

  // Le pagine della dashboard, una accanto all'altra: si passa dall'una all'altra scorrendo di lato col dito
  // (mai in verticale), una alla volta. Con più pagine, in fondo resta la fascia dei pallini. Lo scorrimento è quello del browser, che si ferma da
  // solo sulla pagina: nessuna animazione nostra. Con una pagina sola non scorre niente e non si vede altro.
  let { layout }: { layout: Layout } = $props();

  const REMEMBER = 'sidedeck.page';

  let el = $state<HTMLDivElement>();
  /** La pagina che si sta guardando, per identificativo: se dall'editor ne arrivano altre o cambiano posto, si resta su questa. */
  let currentId = localStorage.getItem(REMEMBER);
  let current = $state(untrack(() => Math.max(0, layout.pages.findIndex((p) => p.id === currentId))));
  /** La pagina verso cui si sta scorrendo da soli (pallini, tasti, editor): finché non ci si arriva, è lì che si sta andando. */
  let heading = $state<string | null>(null);

  const many = $derived(layout.pages.length > 1);
  /** L'ordine delle pagine: cambia solo quando se ne aggiunge, toglie o sposta una, non a ogni ritocco dei widget. */
  const order = $derived(layout.pages.map((p) => p.id).join('\n'));

  const clamp = (i: number) => Math.max(0, Math.min(layout.pages.length - 1, i));

  function go(index: number, smooth = true) {
    if (!el) return;
    const i = clamp(index);
    const left = i * el.clientWidth;
    if (Math.abs(el.scrollLeft - left) < 1) {
      heading = null;
      return;
    }
    heading = layout.pages[i].id;
    el.scrollTo({ left, behavior: smooth ? 'smooth' : 'instant' });
  }

  function look(index: number) {
    current = index;
    currentId = layout.pages[index].id;
    localStorage.setItem(REMEMBER, currentId);
  }

  /** La pagina che si guarda è quella su cui lo scorrimento si trova; durante un viaggio, solo all'arrivo. */
  function settle() {
    if (!el || el.clientWidth === 0) return;
    const i = clamp(Math.round(el.scrollLeft / el.clientWidth));
    if (heading !== null && layout.pages[i].id !== heading) return;
    heading = null;
    if (layout.pages[i].id !== currentId) look(i);
  }

  /** Lo scorrimento si è fermato (o ci ha messo mano l'utente): il viaggio è finito, dovunque si sia. */
  function arrived() {
    heading = null;
    settle();
  }

  // All'avvio, e quando l'elenco delle pagine cambia, ci si rimette sulla pagina che si stava guardando o verso
  // cui si stava andando (o sulla più vicina, se non c'è più), senza scorrimento visibile.
  $effect(() => {
    order;
    untrack(() => {
      const found = layout.pages.findIndex((p) => p.id === (heading ?? currentId));
      look(found >= 0 ? found : clamp(current));
      go(current, false);
    });
  });

  // L'editor è passato a un'altra pagina di questa dashboard: la si mostra. Se la pagina è appena nata e il
  // layout che la contiene non è ancora arrivato, la richiesta aspetta qui finché arriva.
  $effect(() => {
    const id = live.goto;
    if (id === null) return;
    const i = layout.pages.findIndex((p) => p.id === id);
    if (i < 0) return;
    live.goto = null;
    untrack(() => go(i));
  });

  // Un altro dispositivo chiede di sfogliare: una pagina avanti o indietro da quella che si guarda (o verso cui
  // si sta già andando, se i tocchi arrivano in fila). Dopo l'ultima si torna alla prima, e viceversa.
  $effect(() => {
    const turn = live.turn;
    if (turn === null) return;
    live.turn = null;
    untrack(() => {
      const count = layout.pages.length;
      const going = heading === null ? -1 : layout.pages.findIndex((p) => p.id === heading);
      const from = going >= 0 ? going : current;
      if (count > 1) go((from + turn.step + count) % count);
    });
  });

  function onKey(e: KeyboardEvent) {
    if (!many || e.ctrlKey || e.altKey || e.metaKey) return;
    if (e.key === 'ArrowRight' || e.key === 'PageDown') go(current + 1);
    else if (e.key === 'ArrowLeft' || e.key === 'PageUp') go(current - 1);
  }
</script>

<svelte:document onkeydown={onKey} />
<!-- Schermo intero e rotazione cambiano la larghezza delle pagine: ci si riallinea a quella che si guardava. -->
<svelte:window onresize={() => go(current, false)} />

<div class="pages" class:many style:bottom="{dotsBand(layout)}px" bind:this={el} onscroll={settle} onscrollend={arrived} onpointerdown={() => (heading = null)}>
  {#each layout.pages as page, i (page.id)}
    <section class="page" aria-label={many ? pageName(page, i) : undefined}>
      <!-- Vivono solo la pagina che si guarda, le due accanto (pronte per lo scorrimento) e quella verso cui
           si sta andando: le altre non costano niente al dispositivo. -->
      {#if Math.abs(i - current) <= 1 || page.id === heading}
        <Grid grid={layout.grid} widgets={page.widgets} />
      {/if}
    </section>
  {/each}
</div>

{#if many}
  <Dots pages={layout.pages} {current} onpick={(i) => go(i)} />
{/if}

<style>
  .pages {
    position: absolute;
    inset: 0;
    display: flex;
    overflow: hidden;
  }
  .pages.many {
    overflow-x: auto;
    scroll-snap-type: x mandatory;
    /* Arrivati alla prima o all'ultima pagina non succede niente: nessun rimbalzo, nessun «indietro» del browser. */
    overscroll-behavior: none;
    scrollbar-width: none;
    /* Solo di lato; lo zoom resta spento come nel resto del pannello. */
    touch-action: pan-x;
  }
  .pages::-webkit-scrollbar {
    display: none;
  }
  .page {
    flex: none;
    width: 100%;
    height: 100%;
    scroll-snap-align: start;
    /* Un gesto, una pagina: anche con una passata veloce non se ne saltano. */
    scroll-snap-stop: always;
  }
</style>
