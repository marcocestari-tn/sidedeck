<script lang="ts">
  import { follows } from '../lib/actions';
  import type { WidgetDef } from '../lib/layout';
  import { imageUrl } from '../lib/images';
  import { REFUSAL, act, live, onDisplay } from '../lib/live.svelte';
  import { validColor } from '../lib/thresholds';
  import Icon from './Icon.svelte';

  // Il pulsante: un tasto di vetro, tutto da toccare. Cosa fa lo decide chi lo ha configurato nell'editor
  // (lib/live: act); qui c'è solo quello che si vede, e la risposta al tocco.
  let { w }: { w: WidgetDef } = $props();

  /** Acceso per un attimo dopo il tocco: dice «ricevuto» anche sugli schermi dove il dito copre il pulsante. */
  let hit = $state(false);
  let timer: ReturnType<typeof setTimeout> | undefined;

  /** Il PC non è riuscito a eseguire proprio questo pulsante: lo si dice per qualche secondo. */
  const refused = $derived(live.refused?.id === w.id ? live.refused.why : null);

  /**
   * Il tasto segue uno stato del PC (audio muto, microfono muto) e in questo momento è attivo: al posto della
   * sua icona o della sua immagine c'è quella dello stato, su vetro rosso. Lo dice il PC, non il tocco: finché
   * non cambia, il tocco non ha avuto effetto. Nell'editor il tasto resta com'è stato configurato.
   */
  const state = $derived(onDisplay() ? follows(w.action) : null);
  const on = $derived(state && live.states[state.state] === true ? state.icon : null);

  /** L'immagine che non si è caricata (tolta dal PC, PC spento): al suo posto torna l'icona a tratto. */
  let broken = $state<string | null>(null);
  const art = $derived(!on && w.image && w.image !== broken ? w.image : null);

  function tap() {
    if (!act(w)) return;
    hit = true;
    clearTimeout(timer);
    timer = setTimeout(() => (hit = false), 180);
  }
</script>

<!-- Si usa col dito (o col mouse dal PC): niente tastiera, quindi niente tasto vero e proprio. -->
<!-- svelte-ignore a11y_click_events_have_key_events -->
<div
  class="card glass key"
  class:hit
  class:refused={!!refused}
  class:idle={!w.action}
  class:bare={!w.title && !w.subtitle && !refused}
  class:tinted={!!on || validColor(w.color)}
  style:--tint={on ? 'var(--critical)' : validColor(w.color) ? w.color : null}
  role="button"
  tabindex="-1"
  onclick={tap}
>
  <div class="body">
    {#if art}
      <img class="art" src={imageUrl(art)} alt="" draggable="false" onerror={() => (broken = art)} />
    {:else if on ?? w.icon}
      <span class="glyph"><Icon name={on ?? w.icon ?? ''} /></span>
    {/if}
    {#if w.title || w.subtitle || refused}
      <span class="words">
        {#if w.title}<span class="label">{w.title}</span>{/if}
        {#if refused}
          <span class="note">{REFUSAL[refused]}</span>
        {:else if w.subtitle}
          <span class="note">{w.subtitle}</span>
        {/if}
      </span>
    {/if}
  </div>
</div>

<style>
  /* Il vetro è quello comune (.glass in app.css): qui c'è solo quello che è del tasto. */
  .key {
    cursor: pointer;
  }
  .key:active {
    transform: scale(0.96);
    filter: brightness(1.45);
  }
  .key.refused {
    box-shadow:
      inset 0 0 0 2px var(--critical),
      0 10px 26px rgba(0, 0, 0, 0.4);
  }
  /* Senza azione il pulsante c'è, ma spento. */
  .key.idle {
    cursor: default;
    opacity: 0.5;
  }
  .body {
    align-items: center;
    justify-content: center;
    gap: 0.2em;
    font-size: 5vmin;
    font-size: clamp(13px, min(15cqh, 13cqw), 34px);
    text-align: center;
  }
  /* Icona e immagine stanno «dentro» il vetro: una piccola ombra le stacca dal fondo. */
  .glyph {
    display: grid;
    font-size: clamp(22px, min(40cqh, 40cqw), 150px);
    line-height: 1;
    filter: drop-shadow(0 2px 2px rgba(0, 0, 0, 0.55));
  }
  .art {
    flex: none;
    width: min(52cqh, 62cqw);
    height: min(52cqh, 62cqw);
    object-fit: contain;
    /* Una foto piena prende gli angoli morbidi del tasto; un'icona con lo sfondo trasparente non se ne accorge. */
    border-radius: 16%;
    filter: drop-shadow(0 3px 4px rgba(0, 0, 0, 0.5));
    -webkit-user-drag: none;
  }
  /* Senza testo, icona e immagine hanno tutto il tasto. */
  .bare .glyph {
    font-size: clamp(22px, min(56cqh, 56cqw), 190px);
  }
  .bare .art {
    width: min(76cqh, 76cqw);
    height: min(76cqh, 76cqw);
  }
  .words {
    display: flex;
    flex-direction: column;
    min-width: 0;
    max-width: 100%;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.7);
  }
  .label,
  .note {
    min-width: 0;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .label {
    font-weight: 550;
    line-height: 1.25;
  }
  .note {
    color: color-mix(in srgb, var(--ink) 68%, transparent);
    font-size: 0.72em;
    line-height: 1.25;
  }
  .refused .note {
    color: #ff8a8a;
  }
  /* Tasto largo e basso: icona a sinistra e testo accanto, altrimenti l'icona resterebbe minuscola. */
  @container (min-aspect-ratio: 2/1) {
    .key:not(.bare) .body {
      flex-direction: row !important;
      gap: 0.6em;
      font-size: clamp(13px, min(26cqh, 9cqw), 34px);
      text-align: left;
    }
    .key:not(.bare) .glyph {
      font-size: clamp(22px, min(52cqh, 22cqw), 150px);
    }
    .key:not(.bare) .art {
      width: min(66cqh, 26cqw);
      height: min(66cqh, 26cqw);
    }
  }
</style>
