<script lang="ts">
  import { tr } from '../lib/i18n';
  import type { WidgetDef } from '../lib/layout';
  import { REFUSAL, live, onDisplay, tune, type VolumeAsk } from '../lib/live.svelte';
  import Icon from './Icon.svelte';

  // Il volume del PC: una barra con il livello vero, che si trascina, e quattro tasti di vetro: volume giù,
  // muto, volume su, microfono. Non ha niente da configurare: mostra quello che il PC racconta (lib/live: volume
  // e states) e chiede al PC quello che si tocca (tune). Muto e microfono cambiano solo quando lo dice il PC.
  let { w }: { w: WidgetDef } = $props();

  const muted = $derived(live.states.mute === true);
  const micMuted = $derived(live.states.micMute === true);
  /** Il PC non è riuscito a fare quello che gli è stato appena chiesto da qui: lo si dice per qualche secondo. */
  const refused = $derived(live.refused?.id === w.id ? REFUSAL[live.refused.why] : null);

  /**
   * Il livello scelto col dito. Mentre si trascina, e per un attimo dopo, la barra mostra questo e non quello del
   * PC, che arriva con un po' di ritardo e la farebbe saltare avanti e indietro. Appena il PC lo conferma (o se
   * non lo fa entro poco) si torna a mostrare il suo.
   */
  let held = $state<number | null>(null);
  let dragging = $state(false);
  const level = $derived(held ?? live.volume);

  $effect(() => {
    if (!dragging && held !== null && live.volume === held) held = null;
  });

  // Il trascinamento. È relativo, come nel pannello di un telefono: conta di quanto si sposta il dito, non dove
  // si appoggia, così un tocco per sbaglio in fondo alla barra non porta il volume al massimo.
  let drag: { id: number; at: number; from: number; size: number; upright: boolean } | null = null;
  let grace: ReturnType<typeof setTimeout> | undefined;

  // Al PC si manda al più un livello ogni tanto, e sempre l'ultimo.
  const EVERY = 50;
  let wanted: number | null = null;
  let sent: number | null = null;
  let sentAt = 0;
  let later: ReturnType<typeof setTimeout> | undefined;

  function flush() {
    clearTimeout(later);
    later = undefined;
    if (wanted === null) return;
    if (wanted !== sent) {
      tune(w, 'set', wanted);
      sent = wanted;
      sentAt = performance.now();
    }
    wanted = null;
  }

  function want(to: number) {
    wanted = to;
    const wait = EVERY - (performance.now() - sentAt);
    if (wait <= 0) flush();
    else later ??= setTimeout(flush, wait);
  }

  function down(e: PointerEvent) {
    // Nell'editor il widget si guarda e basta; senza un livello dal PC non c'è da dove partire.
    // Un trascinamento rimasto a metà (il dito è uscito senza che la pagina lo sapesse) lascia il posto a quello nuovo.
    if (!onDisplay() || live.volume === null || e.button !== 0) return;
    const bar = e.currentTarget as HTMLElement;
    const box = bar.getBoundingClientRect();
    const upright = box.height > box.width * 1.25;
    const size = upright ? box.height : box.width;
    if (!(size > 0)) return;
    try {
      bar.setPointerCapture(e.pointerId);
    } catch {
      // Un puntatore che non si lascia tenere: il trascinamento vale finché resta sulla barra.
    }
    clearTimeout(grace);
    drag = { id: e.pointerId, at: upright ? e.clientY : e.clientX, from: level ?? live.volume, size, upright };
    sent = null;
    dragging = true;
  }

  function move(e: PointerEvent) {
    if (!drag || e.pointerId !== drag.id) return;
    const by = drag.upright ? drag.at - e.clientY : e.clientX - drag.at;
    const to = Math.round(Math.min(100, Math.max(0, drag.from + (by / drag.size) * 100)));
    // Finché il dito non si è mosso non si è scelto niente.
    if (held === null && to === drag.from) return;
    held = to;
    want(to);
  }

  function up(e: PointerEvent) {
    if (!drag || e.pointerId !== drag.id) return;
    drag = null;
    dragging = false;
    flush();
    clearTimeout(grace);
    grace = setTimeout(() => (held = null), 1200);
  }

  /** Il tasto appena toccato: si accende per un attimo. */
  let hit = $state<VolumeAsk | null>(null);
  let timer: ReturnType<typeof setTimeout> | undefined;

  function send(command: VolumeAsk) {
    if (!tune(w, command)) return;
    hit = command;
    clearTimeout(timer);
    timer = setTimeout(() => (hit = null), 180);
  }
</script>

<!-- Dentro la barra: l'altoparlante e il livello. Sono scritti due volte, chiari sul fondo e scuri sulla parte piena. -->
{#snippet reading()}
  <span class="glyph"><Icon name={muted ? 'mute' : 'volume'} /></span>
  {#if refused}<span class="why">{refused}</span>{/if}
  <span class="pct num">{#if level === null}–{:else}{level}<span class="unit">%</span>{/if}</span>
{/snippet}

<!-- Si usa col dito (o col mouse dal PC): niente tastiera, quindi niente tasti veri e propri. -->
<!-- svelte-ignore a11y_click_events_have_key_events -->
{#snippet key(command: VolumeAsk, place: string, icon: string, label: string, on = false)}
  <div
    class="ctl glass {place}"
    class:tinted={on}
    class:hit={hit === command}
    style:--tint={on ? 'var(--critical)' : null}
    role="button"
    tabindex="-1"
    aria-label={label}
    aria-pressed={on}
    onclick={() => send(command)}
  >
    <span class="sign"><Icon name={icon} /></span>
  </div>
{/snippet}

<div class="card glass vol" class:refused={!!refused}>
  <div class="body">
    <div
      class="bar"
      class:muted
      class:dragging
      class:unknown={level === null}
      class:told={!!refused}
      style:--level="{level ?? 0}%"
      role="slider"
      tabindex="-1"
      aria-label={tr('widget.volume.label')}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={level ?? 0}
      aria-valuetext={level === null ? tr('widget.volume.unavailable') : muted ? tr('widget.volume.levelMuted', { level }) : `${level}%`}
      onpointerdown={down}
      onpointermove={move}
      onpointerup={up}
      onpointercancel={up}
    >
      <span class="fill"></span>
      <span class="in under">{@render reading()}</span>
      <span class="in over" aria-hidden="true">{@render reading()}</span>
    </div>
    <div class="keys">
      {@render key('volDown', 'down', 'voldown', tr('widget.volume.down'))}
      {@render key('mute', 'mute', muted ? 'mute' : 'volume', muted ? tr('widget.volume.unmute') : tr('widget.volume.mute'), muted)}
      {@render key('volUp', 'up', 'volup', tr('widget.volume.up'))}
      {@render key('micMute', 'mic', micMuted ? 'micoff' : 'mic', micMuted ? tr('widget.volume.micUnmute') : tr('widget.volume.micMute'), micMuted)}
    </div>
  </div>
</div>

<style>
  /* Tre forme, secondo lo spazio. Larga (la normale): la barra sopra, i quattro tasti sotto. Bassa: una striscia,
     con la barra in mezzo ai tasti. Alta: la barra in piedi a sinistra, i tasti accanto. Le misure seguono la
     card, come negli altri widget; quelle dentro la barra e dentro i tasti seguono la barra e il tasto. */
  .vol {
    /* Barra e tasti sono a loro volta contenitori: una regola che guarda la card da dentro di loro la chiama per nome. */
    container-name: vol;
    position: relative;
  }
  .vol.refused {
    box-shadow:
      inset 0 0 0 2px var(--critical),
      0 10px 26px rgba(0, 0, 0, 0.4);
  }
  .body {
    --pad: clamp(9px, 7cqmin, 18px);
    --gap: clamp(6px, 4.5cqmin, 14px);
    --round: clamp(12px, 10cqmin, 24px);
    gap: var(--gap);
    padding: var(--pad) !important;
  }

  /* La barra: un solco scuro nel vetro, e dentro la parte piena, chiara. Si trascina: il dito su di lei non
     sfoglia le pagine. */
  .bar {
    container: bar / size;
    position: relative;
    flex: 0.82 1 0;
    min-width: 0;
    min-height: 0;
    border-radius: var(--round);
    overflow: hidden;
    background: rgba(0, 0, 0, 0.34);
    cursor: grab;
    touch-action: none;
    user-select: none;
    -webkit-user-select: none;
  }
  /* Il bordo di luce sta sopra a tutto, anche alla parte piena. */
  .bar::after {
    content: '';
    position: absolute;
    inset: 0;
    border-radius: inherit;
    box-shadow:
      inset 0 0 0 1px rgba(255, 255, 255, 0.14),
      inset 0 2px 5px rgba(0, 0, 0, 0.4);
    pointer-events: none;
  }
  .bar.dragging {
    cursor: grabbing;
    filter: brightness(1.12);
  }
  .fill {
    position: absolute;
    left: 0;
    top: 0;
    bottom: 0;
    width: var(--level);
    background: rgba(255, 255, 255, 0.94);
  }
  /* Muto: il livello resta dov'è, ma spento. */
  .bar.muted .fill {
    background: rgba(255, 255, 255, 0.26);
  }
  .in {
    position: absolute;
    inset: 0;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.5em;
    padding: 0 clamp(10px, 24cqh, 24px);
    color: var(--ink);
    font-size: clamp(15px, min(44cqh, 12cqw), 40px);
    font-weight: 650;
    line-height: 1;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.6);
    pointer-events: none;
  }
  /* La scritta c'è due volte: chiara dove la barra è vuota, scura dove è piena. Ognuna si vede solo dalla sua parte. */
  .in.under {
    clip-path: inset(0 0 0 var(--level));
  }
  .in.over {
    color: #10141a;
    text-shadow: none;
    clip-path: inset(0 calc(100% - var(--level)) 0 0);
  }
  /* Muto, o senza un livello dal PC: la parte piena è spenta (o non c'è), e basta la scritta chiara. */
  .bar.muted .in.under,
  .bar.unknown .in.under {
    clip-path: none;
    color: color-mix(in srgb, var(--ink) 72%, transparent);
  }
  .bar.muted .in.over,
  .bar.unknown .in.over {
    display: none;
  }
  .glyph {
    flex: none;
    display: grid;
    font-size: 1.12em;
  }
  .pct {
    flex: none;
    letter-spacing: -0.01em;
  }
  .unit {
    margin-left: 0.08em;
    font-size: 0.62em;
    font-weight: 600;
    opacity: 0.8;
  }
  /* Il motivo di un tocco non riuscito prende il posto del numero, dove c'è spazio per scriverlo (vedi sotto);
     altrove lo dice solo il contorno rosso della card. */
  .why {
    display: none;
    min-width: 0;
    overflow: hidden;
    font-size: 0.6em;
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  @container bar (min-width: 230px) and (min-aspect-ratio: 5/4) {
    .why {
      display: block;
    }
    .bar.told .pct {
      display: none;
    }
  }
  /* Barra corta: resta solo il numero. */
  @container bar (max-width: 118px) and (min-aspect-ratio: 4/5) {
    .glyph {
      display: none;
    }
    .in {
      justify-content: center;
      padding: 0;
      font-size: clamp(15px, min(44cqh, 26cqw), 40px);
    }
  }
  /* Barra in piedi: si riempie dal basso, l'altoparlante in fondo e il numero in cima. */
  @container bar (max-aspect-ratio: 4/5) {
    .fill {
      top: auto;
      right: 0;
      width: auto;
      height: var(--level);
    }
    .in {
      flex-direction: column-reverse;
      padding: clamp(9px, 20cqw, 22px) 0;
      font-size: clamp(15px, min(30cqw, 11cqh), 36px);
    }
    .in.under {
      clip-path: inset(0 0 var(--level) 0);
    }
    .in.over {
      clip-path: inset(calc(100% - var(--level)) 0 0 0);
    }
  }

  /* I tasti: vetro come i pulsanti, più piccoli. Rossi e sbarrati quando audio o microfono sono muti. */
  .keys {
    flex: 1 1 0;
    min-width: 0;
    min-height: 0;
    display: flex;
    gap: var(--gap);
  }
  .ctl {
    container-type: size;
    flex: 1 1 0;
    min-width: 0;
    min-height: 0;
    display: grid;
    place-items: center;
    border-radius: var(--round);
    --glass-drop: 0 4px 10px rgba(0, 0, 0, 0.32);
    cursor: pointer;
  }
  .ctl:not(.tinted) {
    --glass: rgba(255, 255, 255, 0.1);
  }
  .ctl:active {
    transform: scale(0.96);
    filter: brightness(1.45);
  }
  .sign {
    display: grid;
    font-size: clamp(18px, min(52cqh, 46cqw), 64px);
    line-height: 1;
    filter: drop-shadow(0 2px 2px rgba(0, 0, 0, 0.55));
  }

  /* Bassa: una striscia. Muto e volume giù a sinistra, la barra in mezzo, volume su e microfono a destra. */
  @container (max-height: 125px) {
    .body {
      flex-direction: row !important;
    }
    .keys {
      display: contents;
    }
    .ctl {
      flex: none;
      width: clamp(38px, min(100cqh - 2 * var(--pad), 13cqw), 96px);
    }
    .bar {
      flex: 1 1 0;
      order: 3;
    }
    .mute {
      order: 1;
    }
    .down {
      order: 2;
    }
    .up {
      order: 4;
    }
    .mic {
      order: 5;
    }
  }

  /* Striscia stretta: per una barra da trascinare non c'è posto. Restano i quattro tasti, e il livello è un filo
     sul bordo in fondo, da guardare. */
  @container vol (max-height: 125px) and (max-width: 299px) {
    .bar {
      position: absolute;
      left: 0;
      right: 0;
      bottom: 0;
      height: 4px;
      order: 0;
      border-radius: 0;
      background: rgba(255, 255, 255, 0.14);
      pointer-events: none;
    }
    .bar::after,
    .in {
      display: none;
    }
    .ctl {
      flex: 1 1 0;
      width: auto;
    }
    .down {
      order: 1;
    }
    .mute {
      order: 2;
    }
    .up {
      order: 3;
    }
    .mic {
      order: 4;
    }
  }

  /* Alta: la barra in piedi a sinistra; accanto i tasti in colonna, dal «più» in giù. */
  @container (max-aspect-ratio: 11/10) and (min-height: 126px) {
    .body {
      flex-direction: row !important;
    }
    .bar {
      flex: none;
      width: clamp(46px, 36cqw, 120px);
    }
    .keys {
      flex-direction: column;
    }
    .up {
      order: 0;
    }
    .down {
      order: 1;
    }
    .mute {
      order: 2;
    }
    .mic {
      order: 3;
    }
  }
  /* Alta ma non abbastanza per quattro tasti in colonna: due per riga. */
  @container (max-aspect-ratio: 11/10) and (min-height: 126px) and (max-height: 250px) and (min-width: 150px) {
    .keys {
      display: grid;
      grid-template: 1fr 1fr / 1fr 1fr;
    }
    .down {
      order: 0;
    }
    .up {
      order: 1;
    }
  }
</style>
