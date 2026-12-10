<script lang="ts">
  import { tr } from '../lib/i18n';
  import type { WidgetDef } from '../lib/layout';
  import { REFUSAL, flip, live, type PagerAsk } from '../lib/live.svelte';
  import Icon from './Icon.svelte';

  // Il «Cambio pagina»: due tasti di vetro che sfogliano la dashboard di un altro dispositivo, avanti e
  // indietro, con sopra il suo nome. Quale dispositivo sia lo sa solo il PC (lo sceglie l'editor): qui arriva
  // il nome da mostrare, e al PC si dice soltanto quale widget e in che verso.
  let { w }: { w: WidgetDef } = $props();

  /** Il tasto acceso per un attimo dopo il tocco: dice «ricevuto» anche quando il dito lo copre. */
  let hit = $state<PagerAsk | null>(null);
  let timer: ReturnType<typeof setTimeout> | undefined;

  /** Il PC non è riuscito a far cambiare pagina: lo si dice per qualche secondo, al posto del nome. */
  const refused = $derived(live.refused?.id === w.id ? live.refused.why : null);

  function send(command: PagerAsk) {
    if (!flip(w, command)) return;
    hit = command;
    clearTimeout(timer);
    timer = setTimeout(() => (hit = null), 180);
  }
</script>

{#snippet key(command: PagerAsk, icon: string, label: string)}
  <!-- Si usa col dito (o col mouse dal PC): niente tastiera, quindi niente tasto vero e proprio. -->
  <!-- svelte-ignore a11y_click_events_have_key_events -->
  <div class="ctl glass {command}" class:hit={hit === command} role="button" tabindex="-1" aria-label={label} onclick={() => send(command)}>
    <span class="sign"><Icon name={icon} /></span>
  </div>
{/snippet}

<div class="card glass pager" class:refused={!!refused}>
  <div class="body">
    {@render key('prev', 'back', tr('widget.pager.prev'))}
    <span class="name" class:told={!!refused}>{refused ? REFUSAL[refused] : w.title || tr('type.pager.label')}</span>
    {@render key('next', 'forward', tr('widget.pager.next'))}
  </div>
</div>

<style>
  /* Tre forme, secondo lo spazio. Striscia: indietro, il nome in mezzo, avanti; il nome prende lo spazio che
     gli serve (su due righe se è lungo) e i tasti tutto il resto, così in mezzo non resta del vuoto. Alta (o
     stretta ma con due righe): il nome sopra e i due tasti sotto, uno accanto all'altro. Stretta e bassa: solo
     i due tasti, perché per il nome non c'è posto. Il vetro è quello comune (.glass in app.css). */
  .pager.refused {
    box-shadow:
      inset 0 0 0 2px var(--critical),
      0 10px 26px rgba(0, 0, 0, 0.4);
  }
  .body {
    --pad: clamp(5px, 7cqmin, 18px);
    --gap: clamp(6px, 4.5cqmin, 14px);
    /* Angoli concentrici: il raggio dei tasti è quello della card (26 px; mezza altezza quando la card è più
       bassa, cioè una pillola) meno il margine. Così il vetro attorno ai tasti è largo uguale anche in curva:
       con un raggio fisso, nella striscia gli angoli dei tasti arrivavano a toccare il bordo. */
    --round: max(8px, calc(min(26px, 50cqh, 50cqw) - var(--pad)));
    display: grid !important;
    grid-template: 'prev name next' minmax(0, 1fr) / minmax(44px, 1fr) fit-content(50cqw) minmax(44px, 1fr);
    align-items: stretch;
    gap: var(--gap);
    padding: var(--pad) !important;
  }
  .name {
    grid-area: name;
    align-self: center;
    /* Al massimo due righe; oltre, i puntini. */
    display: -webkit-box;
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    overflow: hidden;
    overflow-wrap: anywhere;
    text-wrap: balance;
    text-align: center;
    padding: 0 0.3em;
    font-size: 3.4vmin;
    font-size: clamp(13px, min(33cqh, 7cqw), 30px);
    line-height: 1.1;
    font-weight: 600;
    letter-spacing: -0.01em;
  }
  .name.told {
    color: var(--critical);
  }
  .ctl {
    container-type: size;
    min-width: 0;
    min-height: 0;
    display: grid;
    place-items: center;
    border-radius: var(--round);
    --glass: rgba(255, 255, 255, 0.1);
    --glass-drop: 0 4px 10px rgba(0, 0, 0, 0.32);
    cursor: pointer;
  }
  .ctl.prev {
    grid-area: prev;
  }
  .ctl.next {
    grid-area: next;
  }
  .ctl:active {
    transform: scale(0.96);
    filter: brightness(1.45);
  }
  .sign {
    display: grid;
    font-size: clamp(18px, min(56cqh, 46cqw), 72px);
    line-height: 1;
    filter: drop-shadow(0 2px 2px rgba(0, 0, 0, 0.55));
  }
  @container (max-width: 149px) and (max-height: 89px) {
    .body {
      grid-template: 'prev next' minmax(0, 1fr) / minmax(0, 1fr) minmax(0, 1fr);
    }
    .name {
      display: none;
    }
  }
  @container (min-height: 126px) or ((max-width: 229px) and (min-height: 90px)) {
    .body {
      grid-template:
        'name name' auto
        'prev next' minmax(0, 1fr) / minmax(0, 1fr) minmax(0, 1fr);
    }
    .name {
      padding: 0;
      font-size: clamp(14px, min(15cqh, 11cqw), 32px);
      -webkit-line-clamp: 1;
      line-clamp: 1;
    }
  }
</style>
