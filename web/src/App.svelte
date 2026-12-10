<script lang="ts">
  import { onMount } from 'svelte';
  import { live, connect } from './lib/live.svelte';
  import Pages from './Pages.svelte';
  import Pair from './Pair.svelte';
  import Idle from './Idle.svelte';

  const root = document.documentElement as HTMLElement & { webkitRequestFullscreen?: () => void };
  const doc = document as Document & { webkitFullscreenElement?: Element; webkitExitFullscreen?: () => void };
  // Dentro l'app Android (il «guscio», cartella android/) l'app si presenta alla pagina con questo oggetto. Lì a
  // schermo intero, schermo acceso e verso dello schermo pensa l'app: la pagina parte da sola, senza «Avvia», e non
  // prova a farli per conto suo. In un browser l'oggetto non c'è e tutto questo lo fa la pagina, per quanto può.
  const shell = (window as unknown as { SideDeckShell?: { orientation(verse: string): void } }).SideDeckShell;
  const canFullscreen = !shell && !!(root.requestFullscreen || root.webkitRequestFullscreen);
  const canWakeLock = !shell && 'wakeLock' in navigator;

  let started = $state(!!shell);
  let controls = $state(true);
  let fullscreen = $state(false);
  let hideTimer: ReturnType<typeof setTimeout> | undefined;
  let wakeLock: { release: () => Promise<void> } | null = null;

  const banner = $derived(
    live.status === 'connecting'
      ? 'Collegamento al PC…'
      : live.status === 'starting'
        ? 'Avvio dei sensori sul PC…'
        : live.status === 'offline'
          ? 'PC non raggiungibile, nuovo tentativo in corso…'
          : live.status === 'error'
            ? `Errore dei sensori: ${live.error ?? 'sconosciuto'}`
            : null,
  );

  // PC spento o sospeso: dopo una decina di secondi senza risposta i widget fermi lasciano il posto a un orologio.
  // L'attesa evita che compaia per un semplice riavvio del servizio. Si spegne dalle Impostazioni sul PC.
  const IDLE_AFTER_MS = 10000;
  let idle = $state(false);
  $effect(() => {
    if (live.status !== 'offline' || !live.idleScreen) {
      idle = false;
      return;
    }
    const t = setTimeout(() => (idle = true), IDLE_AFTER_MS);
    return () => clearTimeout(t);
  });

  // Animazioni dei widget: la scelta fatta sul PC per questo dispositivo arriva agli stili da qui.
  $effect(() => {
    document.documentElement.dataset.motion = live.motion;
  });

  function isFullscreen() {
    return !!(doc.fullscreenElement || doc.webkitFullscreenElement);
  }

  // Su tablet e telefoni il browser esce dallo schermo intero ogni volta che lo schermo si spegne, e per
  // rientrarci pretende un tocco. Finché non si esce apposta col pulsante, il primo tocco qualsiasi ci riporta dentro.
  const touchDevice = matchMedia('(hover: none) and (pointer: coarse)').matches;
  let wantFullscreen = false;

  function resumeFullscreen() {
    if (touchDevice && started && wantFullscreen && !isFullscreen()) toggleFullscreen();
  }

  function toggleFullscreen() {
    if (!canFullscreen) return;
    if (isFullscreen()) {
      wantFullscreen = false;
      (doc.exitFullscreen || doc.webkitExitFullscreen)?.call(doc);
    } else {
      wantFullscreen = true;
      const req = root.requestFullscreen || root.webkitRequestFullscreen;
      try {
        const p = req?.call(root) as Promise<void> | undefined;
        p?.catch?.(() => {});
      } catch {
        /* il browser ha rifiutato: si resta in finestra */
      }
    }
  }

  // Il blocco schermo "ufficiale" esiste solo su collegamenti sicuri (HTTPS o localhost).
  async function keepAwake() {
    if (!canWakeLock) return;
    try {
      wakeLock = await (navigator as any).wakeLock.request('screen');
    } catch {
      wakeLock = null;
    }
  }

  // Il verso dello schermo. Una dashboard può fissare quello per cui è disegnata: allora resta così anche se il
  // dispositivo viene ruotato. Dentro l'app lo si dice all'app, che lo può sempre fare. Il browser invece lo concede
  // solo a schermo intero, e lo scioglie da sé quando se ne esce: per questo si richiede a ogni ingresso a schermo
  // intero e a ogni ritorno in primo piano.
  const turning = screen.orientation as (ScreenOrientation & { lock?: (o: string) => Promise<void> }) | undefined;
  let held = false;

  function holdOrientation() {
    const want = live.layout?.orientation;
    try {
      if (shell) {
        // Solo quando la dashboard è arrivata: prima non si sa che verso vuole, e l'app tiene quello dell'ultima volta.
        if (live.layout) shell.orientation(want ?? '');
      } else if (want) {
        held = true;
        turning?.lock?.(want).catch(() => {});
      } else if (held) {
        held = false;
        turning?.unlock?.();
      }
    } catch {
      /* niente blocco del verso qui: si segue il dispositivo */
    }
  }

  $effect(() => {
    // A ogni cambio del verso scelto nell'editor, e a ogni ingresso o uscita dallo schermo intero.
    void live.layout?.orientation;
    void fullscreen;
    holdOrientation();
  });

  function start() {
    started = true;
    toggleFullscreen();
    keepAwake();
    showControls();
  }

  function showControls() {
    controls = true;
    clearTimeout(hideTimer);
    hideTimer = setTimeout(() => (controls = false), 3500);
  }

  onMount(() => {
    connect();
    showControls();

    const onFs = () => (fullscreen = isFullscreen());
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'f' || e.key === 'F') toggleFullscreen();
    };
    const onVisible = () => {
      if (document.visibilityState !== 'visible') return;
      if (started) keepAwake();
      holdOrientation();
    };
    document.addEventListener('fullscreenchange', onFs);
    document.addEventListener('webkitfullscreenchange', onFs);
    document.addEventListener('keydown', onKey);
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      document.removeEventListener('fullscreenchange', onFs);
      document.removeEventListener('webkitfullscreenchange', onFs);
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('visibilitychange', onVisible);
      wakeLock?.release().catch(() => {});
    };
  });
</script>

<!-- svelte-ignore a11y_no_static_element_interactions -->
<div class="screen" class:stale={live.status === 'offline'} class:typing={live.status === 'unpaired'} onpointerdown={showControls} onpointermove={showControls} onpointerup={resumeFullscreen}>
  {#if live.layout}
    <Pages layout={live.layout} />
  {/if}

  {#if idle}
    <Idle />
  {/if}

  {#if banner && !idle}
    <div class="banner" class:error={live.status === 'error'}>{banner}</div>
  {/if}

  {#if live.status === 'unpaired'}
    <!-- Dispositivo non ancora abbinato (o rimosso dal PC): prima di tutto il codice. -->
    <Pair onpaired={() => !started && start()} />
  {:else if started}
    <div class="controls" class:hidden={!controls}>
      {#if live.status === 'live' && !live.driverFull}
        <span class="chip">▲ Sensori limitati: servono driver PawnIO e permessi di amministratore</span>
      {/if}
      {#if canFullscreen}
        <button class="fs" onclick={toggleFullscreen} aria-label={fullscreen ? 'Esci da schermo intero' : 'Schermo intero'}>
          <svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            {#if fullscreen}
              <path d="M9 4v5H4M15 4v5h5M9 20v-5H4M15 20v-5h5" />
            {:else}
              <path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5" />
            {/if}
          </svg>
        </button>
      {/if}
    </div>
  {:else}
    <div class="start">
      <button class="go" onclick={start}>Avvia</button>
      <p>
        {canFullscreen ? 'Apre la dashboard a schermo intero.' : 'Su questo dispositivo lo schermo intero non è disponibile dal browser.'}
        {#if !canWakeLock}
          <br />Per tenere lo schermo sempre acceso usa l'impostazione del dispositivo.
        {/if}
      </p>
    </div>
  {/if}
</div>

<style>
  .screen {
    position: fixed;
    inset: 0;
    overflow: hidden;
    /* Nessun gesto di scorrimento, trascinamento per ricaricare o zoom: è un pannello, non una pagina. */
    touch-action: none;
  }
  /* Mentre si scrive il codice di abbinamento la tastiera copre mezzo schermo: lì scorrere deve funzionare. */
  .screen.typing {
    touch-action: auto;
  }
  .banner {
    position: absolute;
    left: 50%;
    top: 18px;
    transform: translateX(-50%);
    padding: 10px 18px;
    border-radius: 999px;
    background: #262626;
    border: 1px solid var(--border);
    color: var(--ink);
    font-size: 15px;
    white-space: nowrap;
    max-width: 90vw;
    overflow: hidden;
    text-overflow: ellipsis;
    box-shadow: 0 6px 24px rgba(0, 0, 0, 0.5);
  }
  .banner.error {
    border-color: var(--critical);
  }
  .controls {
    position: absolute;
    right: 14px;
    top: 14px;
    display: flex;
    align-items: center;
    gap: 10px;
    transition: opacity 0.4s;
  }
  .controls.hidden {
    opacity: 0;
    pointer-events: none;
  }
  .chip {
    padding: 8px 12px;
    border-radius: 999px;
    background: #262626;
    border: 1px solid var(--border);
    font-size: 13px;
  }
  .fs {
    width: 44px;
    height: 44px;
    display: grid;
    place-items: center;
    border-radius: 12px;
    background: #262626;
    border: 1px solid var(--border);
    cursor: pointer;
  }
  .start {
    position: absolute;
    inset: 0;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 18px;
    background: rgba(11, 11, 11, 0.86);
    text-align: center;
  }
  .go {
    padding: 22px 64px;
    font-size: 28px;
    font-weight: 600;
    border-radius: 18px;
    border: none;
    background: var(--series-1);
    color: #fff;
    cursor: pointer;
  }
  .start p {
    margin: 0;
    color: var(--ink-2);
    font-size: 15px;
    line-height: 1.5;
  }
</style>
