<script lang="ts">
  import { tr } from '../lib/i18n';
  import type { WidgetDef } from '../lib/layout';
  import { REFUSAL, ask, coverUrl, live, positionOf, type PlayerAsk } from '../lib/live.svelte';
  import Icon from './Icon.svelte';

  // Il riproduttore: cosa sta suonando Spotify sul PC, a che punto è, e i comandi per governarlo. Un vetro come
  // quello dei tasti, tinto del colore della copertina. Non ha niente da configurare: mostra quello che il PC
  // racconta (lib/live: player) e chiede al PC quello che si tocca (ask).
  let { w }: { w: WidgetDef } = $props();

  const song = $derived(live.player);
  /** Il PC non è riuscito a fare quello che gli è stato appena chiesto da qui: lo si dice per qualche secondo. */
  const refused = $derived(live.refused?.id === w.id ? REFUSAL[live.refused.why] : null);

  // Il minuto avanza qui, tra un messaggio del PC e l'altro: due volte al secondo, e solo mentre suona.
  let beat = $state(0);
  $effect(() => {
    if (!song?.playing || song.still) return;
    const t = setInterval(() => beat++, 500);
    return () => clearInterval(t);
  });
  const position = $derived.by(() => {
    void beat;
    return song ? positionOf(song) : 0;
  });
  const done = $derived(song && song.duration > 0 ? Math.min(1, position / song.duration) : 0);

  /** Secondi come si leggono su un riproduttore: 3:07, oppure 1:02:45. */
  function clock(seconds: number): string {
    const t = Math.max(0, Math.floor(seconds));
    const rest = `${String(Math.floor((t % 3600) / 60)).padStart(t >= 3600 ? 2 : 1, '0')}:${String(t % 60).padStart(2, '0')}`;
    return t >= 3600 ? `${Math.floor(t / 3600)}:${rest}` : rest;
  }

  /** La copertina che non si è caricata: al suo posto resta la nota. */
  let broken = $state<string | null>(null);
  const art = $derived(song?.cover && song.cover !== broken ? song.cover : null);

  /** Il colore che la copertina dà al vetro, e di quale copertina è. */
  let tint = $state<{ of: string; color: string } | null>(null);
  const color = $derived(art && tint?.of === art ? tint.color : null);

  /**
   * Il colore di una copertina: la tinta che vi pesa di più (i punti si dividono per tinta, e contano quanto sono
   * colorati e luminosi), non la media di tutto, che verrebbe grigia. Poi la si tiene in una fascia in cui il
   * vetro resta vetro e il testo bianco si legge; una copertina in bianco e nero non tinge.
   */
  function takeColor(image: HTMLImageElement, of: string) {
    tint = null;
    try {
      const side = 16;
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = side;
      const ctx = canvas.getContext('2d', { willReadFrequently: true })!;
      ctx.drawImage(image, 0, 0, side, side);
      const data = ctx.getImageData(0, 0, side, side).data;
      // Dodici spicchi di tinta: di ognuno il peso e la somma pesata di tinta (come scarto dal centro dello spicchio), colore e luce.
      const slices = Array.from({ length: 12 }, () => ({ weight: 0, hue: 0, sat: 0, light: 0 }));
      for (let i = 0; i < data.length; i += 4) {
        const r = data[i] / 255, g = data[i + 1] / 255, b = data[i + 2] / 255;
        const max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min;
        if (d < 0.1) continue;
        const hue = (max === r ? ((g - b) / d + 6) % 6 : max === g ? (b - r) / d + 2 : (r - g) / d + 4) * 60;
        const light = (max + min) / 2;
        const sat = d / (1 - Math.abs(2 * light - 1));
        const slice = slices[Math.floor(hue / 30) % 12];
        const weight = sat * max;
        slice.weight += weight;
        slice.hue += hue * weight;
        slice.sat += sat * weight;
        slice.light += light * weight;
      }
      const top = slices.reduce((a, b) => (b.weight > a.weight ? b : a));
      // Troppo poco colore (bianco e nero, o un filo di tinta in un angolo): il vetro resta scuro.
      if (top.weight < side * side * 0.02) return;
      const pct = (v: number, low: number, high: number) => Math.round(Math.min(high, Math.max(low, v)) * 100);
      tint = { of, color: `hsl(${Math.round(top.hue / top.weight)} ${pct(top.sat / top.weight, 0.45, 0.85)}% ${pct(top.light / top.weight, 0.4, 0.56)}%)` };
    } catch {
      // Un browser che non lascia leggere l'immagine: il vetro resta scuro.
    }
  }

  /** Il comando appena toccato: si accende per un attimo, come un tasto. */
  let hit = $state<PlayerAsk | null>(null);
  let timer: ReturnType<typeof setTimeout> | undefined;

  function send(command: PlayerAsk, at?: number) {
    if (!ask(w, command, at)) return;
    hit = command;
    clearTimeout(timer);
    timer = setTimeout(() => (hit = null), 180);
  }

  /** Un tocco sulla barra porta il brano in quel punto. */
  function seek(e: MouseEvent) {
    if (!song?.can.seek || !(song.duration > 0)) return;
    const bar = (e.currentTarget as HTMLElement).getBoundingClientRect();
    if (bar.width > 0) send('seek', Math.round(Math.min(1, Math.max(0, (e.clientX - bar.left) / bar.width)) * song.duration * 10) / 10);
  }
</script>

<!-- Si usa col dito (o col mouse dal PC): niente tastiera, quindi niente tasti veri e propri. -->
<!-- svelte-ignore a11y_click_events_have_key_events -->
{#snippet control(command: PlayerAsk, icon: string, label: string, enabled: boolean, on = false, main = false)}
  <div
    class="ctl"
    class:glass={main}
    class:main
    class:on
    class:off={!enabled}
    class:hit={hit === command}
    role="button"
    tabindex="-1"
    aria-label={label}
    aria-disabled={!enabled}
    onclick={() => enabled && send(command)}
  >
    <Icon name={icon} solid />
  </div>
{/snippet}

<div class="card glass player" class:tinted={!!color} style:--tint={color}>
  {#if song}
    <div class="body">
      <div class="cover">
        {#if art}
          <img src={coverUrl(art)} alt="" draggable="false" onload={(e) => takeColor(e.currentTarget, art)} onerror={() => (broken = art)} />
        {:else}
          <span class="blank"><Icon name="music" /></span>
        {/if}
      </div>
      <div class="side">
        <div class="words">
          <span class="name">{song.title || tr('widget.spotify.untitled')}</span>
          <span class="by" class:warn={!!refused}>{refused ?? song.artist}</span>
          {#if song.album && song.album !== song.title}<span class="album">{song.album}</span>{/if}
        </div>
        {#if song.duration > 0}
          <div class="time">
            <!-- svelte-ignore a11y_click_events_have_key_events -->
            <div
              class="seek"
              class:can={song.can.seek}
              role="slider"
              tabindex="-1"
              aria-label={tr('widget.spotify.position')}
              aria-valuemin={0}
              aria-valuemax={Math.round(song.duration)}
              aria-valuenow={Math.round(position)}
              aria-valuetext={tr('widget.spotify.positionOf', { at: clock(position), total: clock(song.duration) })}
              onclick={seek}
            >
              <span class="track"><span class="fill" style:width="{done * 100}%"></span></span>
            </div>
            <div class="marks num"><span>{clock(position)}</span><span>{clock(song.duration)}</span></div>
          </div>
        {/if}
        <div class="controls">
          <span class="extra">{@render control('shuffle', 'shuffle', tr('widget.spotify.shuffle'), song.can.shuffle, song.shuffle)}</span>
          <span class="back">{@render control('previous', 'prev', tr('widget.spotify.previous'), song.can.previous)}</span>
          {@render control('toggle', song.playing ? 'pause' : 'play', song.playing ? tr('widget.spotify.pause') : tr('widget.spotify.resume'), true, false, true)}
          {@render control('next', 'next', tr('widget.spotify.next'), song.can.next)}
          <span class="extra">{@render control('repeat', song.repeat === 'track' ? 'repeatone' : 'repeat', tr('widget.spotify.repeat'), song.can.repeat, song.repeat !== 'none')}</span>
        </div>
      </div>
    </div>
  {:else}
    <!-- Spotify chiuso, o aperto senza un brano: un tocco lo apre sul PC. -->
    <!-- svelte-ignore a11y_click_events_have_key_events -->
    <div class="body quiet" class:hit={hit === 'open'} role="button" tabindex="-1" onclick={() => send('open')}>
      <span class="blank"><Icon name="music" /></span>
      <span class="words">
        <span class="name">Spotify</span>
        <span class="by" class:warn={!!refused}>{refused ?? (live.status === 'live' ? tr('widget.spotify.nothing') : '')}</span>
      </span>
    </div>
  {/if}
</div>

<style>
  /* Tre forme, secondo lo spazio. Larga (la normale): copertina a sinistra, accanto titolo, barra e comandi.
     Bassa: una striscia con copertina, titolo e i tre comandi, e la barra sul bordo in fondo. Alta: copertina
     sopra, grande, e tutto il resto sotto. Le misure seguono la card, come negli altri widget. */
  .player {
    position: relative;
  }
  .body {
    --pad: clamp(9px, 7cqmin, 18px);
    /* Il lato della copertina. */
    --side: min(100cqh - 2 * var(--pad), 40cqw);
    flex-direction: row !important;
    align-items: center;
    gap: clamp(10px, 4cqw, 24px);
    padding: var(--pad) !important;
    font-size: 4.4vmin;
    font-size: clamp(14px, min(11.5cqh, 5.4cqw), 32px);
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.7);
  }

  /* Copertina (o, se manca, una nota su un vetro più scuro): sta «dentro» il vetro, staccata da un'ombra. */
  .cover,
  .blank {
    flex: none;
    width: var(--side);
    height: var(--side);
    border-radius: 12%;
  }
  .cover {
    filter: drop-shadow(0 4px 6px rgba(0, 0, 0, 0.5));
  }
  .cover img {
    display: block;
    width: 100%;
    height: 100%;
    object-fit: cover;
    border-radius: inherit;
    -webkit-user-drag: none;
  }
  .blank {
    display: grid;
    place-items: center;
    background: rgba(0, 0, 0, 0.28);
    box-shadow: inset 0 0 0 1px rgba(255, 255, 255, 0.1);
    color: color-mix(in srgb, var(--ink) 70%, transparent);
    font-size: calc(var(--side) * 0.42);
    line-height: 1;
  }
  .cover .blank {
    width: 100%;
    height: 100%;
  }

  .side {
    flex: 1;
    align-self: stretch;
    min-width: 0;
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 0.25em;
  }
  .words {
    display: flex;
    flex-direction: column;
    min-width: 0;
  }
  .name,
  .by,
  .album {
    min-width: 0;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
    line-height: 1.25;
  }
  .name {
    font-weight: 650;
    letter-spacing: -0.01em;
  }
  .by {
    color: color-mix(in srgb, var(--ink) 78%, transparent);
    font-size: 0.8em;
  }
  .by.warn {
    color: #ff8a8a;
  }
  /* L'album solo dove c'è altezza per una riga in più. */
  .album {
    display: none;
    color: color-mix(in srgb, var(--ink) 55%, transparent);
    font-size: 0.68em;
  }

  /* La barra: un solco nel vetro e la parte già suonata, chiara. Si tocca su una fascia più alta di lei. */
  .seek {
    padding: 0.42em 0;
    margin: -0.42em 0;
  }
  .seek.can {
    cursor: pointer;
  }
  .track {
    display: block;
    height: clamp(4px, 0.3em, 8px);
    border-radius: 99px;
    background: rgba(255, 255, 255, 0.18);
    box-shadow: inset 0 1px 1px rgba(0, 0, 0, 0.35);
    overflow: hidden;
  }
  .fill {
    display: block;
    height: 100%;
    border-radius: inherit;
    background: rgba(255, 255, 255, 0.94);
  }
  .marks {
    display: flex;
    justify-content: space-between;
    margin-top: 0.28em;
    color: color-mix(in srgb, var(--ink) 72%, transparent);
    font-size: 0.68em;
    line-height: 1;
  }

  /* I comandi: al centro pausa/riprendi, un tondo di vetro come un tasto; ai lati gli altri, solo il segno. */
  .controls {
    --key: clamp(34px, min(27cqh, 13cqw), 76px);
    display: flex;
    align-items: center;
    justify-content: center;
    gap: clamp(4px, 2.4cqw, 18px);
  }
  .ctl {
    flex: none;
    display: grid;
    place-items: center;
    width: calc(var(--key) * 0.86);
    height: calc(var(--key) * 0.86);
    border-radius: 50%;
    font-size: calc(var(--key) * 0.42);
    line-height: 1;
    cursor: pointer;
    filter: drop-shadow(0 2px 2px rgba(0, 0, 0, 0.5));
  }
  .ctl.main {
    --glass: rgba(255, 255, 255, 0.16);
    --glass-drop: 0 4px 10px rgba(0, 0, 0, 0.35);
    width: var(--key);
    height: var(--key);
    border-radius: 50%;
    font-size: calc(var(--key) * 0.46);
    filter: none;
  }
  .ctl.hit,
  .ctl:active {
    transform: scale(0.9);
    filter: brightness(1.45);
  }
  /* Quello che il riproduttore adesso non permette c'è, ma spento. */
  .ctl.off {
    opacity: 0.35;
    cursor: default;
  }
  /* Casuale e ripeti: lo stesso segno e lo stesso colore di avanti e indietro. Accesi stanno su un disco chiaro,
     col segno scuro, come un interruttore acceso. Compaiono dove c'è posto. */
  .extra {
    display: none;
  }
  .back {
    display: contents;
  }
  .extra .ctl {
    width: calc(var(--key) * 0.7);
    height: calc(var(--key) * 0.7);
    margin: 0 calc(var(--key) * 0.08);
    font-size: calc(var(--key) * 0.4);
  }
  .extra .ctl.on {
    background: rgba(255, 255, 255, 0.92);
    color: #16181d;
  }

  /* Niente da suonare: una nota e due righe, come un tasto largo. Tutto da toccare. */
  .quiet {
    justify-content: center;
    cursor: pointer;
  }
  .quiet .blank {
    --side: min(100cqh - 2 * var(--pad), 22cqw, 96px);
  }
  .quiet.hit,
  .quiet:active {
    filter: brightness(1.45);
  }

  @container (min-width: 430px) {
    .extra {
      display: contents;
    }
  }
  @container (min-height: 230px) {
    .album {
      display: block;
    }
  }

  /* Bassa: una striscia. Titolo e artista accanto alla copertina, i tre comandi a destra, la barra sul bordo. */
  @container (max-height: 125px) {
    .side {
      flex-direction: row;
      align-items: center;
      gap: clamp(8px, 3cqw, 20px);
    }
    .body {
      font-size: clamp(14px, min(24cqh, 5.4cqw), 30px);
    }
    .words {
      flex: 1;
    }
    .controls {
      --key: clamp(32px, min(52cqh, 12cqw), 64px);
      flex: none;
      gap: clamp(2px, 1.4cqw, 12px);
    }
    .extra {
      display: none;
    }
    /* In una striscia stretta il titolo conta più del «precedente»: restano pausa e avanti. */
    @container (max-width: 379px) {
      .back {
        display: none;
      }
    }
    .time {
      position: absolute;
      left: 0;
      right: 0;
      bottom: 0;
    }
    .seek {
      padding: 10px 0 0;
      margin: 0;
    }
    .track {
      height: 4px;
      border-radius: 0;
      box-shadow: none;
    }
    .marks {
      display: none;
    }
  }

  /* Alta: la copertina sopra, grande quanto la larghezza concede, e sotto tutto il resto. */
  @container (max-aspect-ratio: 11/10) and (min-height: 126px) {
    .body {
      --side: min(100cqw - 2 * var(--pad), 42cqh);
      flex-direction: column !important;
      font-size: clamp(14px, min(6cqh, 7.4cqw), 34px);
      text-align: center;
    }
    .quiet {
      text-align: center;
    }
    .side {
      align-self: stretch;
      width: 100%;
    }
    .controls {
      --key: clamp(34px, min(13cqh, 17cqw), 84px);
    }
    .album {
      display: block;
    }
  }
  @container (max-aspect-ratio: 11/10) and (min-height: 126px) and (min-width: 300px) {
    .extra {
      display: contents;
    }
  }
</style>