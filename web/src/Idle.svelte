<script lang="ts">
  import { onMount } from 'svelte';

  // Schermata a PC spento: un orologio scuro al posto dei widget fermi. Cambia una volta al minuto e
  // a ogni cambio si sposta di scatto in un altro punto, così nessuna zona dello schermo resta accesa a lungo.

  let now = $state(new Date());
  let boxW = $state(0);
  let boxH = $state(0);
  let viewW = $state(0);
  let viewH = $state(0);

  const time = $derived(now.toLocaleTimeString('it-IT', { hour: '2-digit', minute: '2-digit' }));
  const date = $derived(
    now.toLocaleDateString('it-IT', { weekday: 'long', day: 'numeric', month: 'long' }).replace(/^./, (c) => c.toUpperCase()),
  );

  // Posizione decisa dal minuto: sempre diversa da quella di prima, senza bisogno di ricordarla.
  const spot = $derived.by(() => {
    const minute = Math.floor(now.getTime() / 60000);
    const margin = Math.round(Math.min(viewW, viewH) * 0.06);
    const roomX = Math.max(0, viewW - boxW - margin * 2);
    const roomY = Math.max(0, viewH - boxH - margin * 2);
    return {
      x: margin + Math.round((((minute * 7) % 11) / 10) * roomX),
      y: margin + Math.round((((minute * 5) % 7) / 6) * roomY),
    };
  });

  onMount(() => {
    // Un controllo ogni pochi secondi basta: lo schermo cambia solo quando cambia il minuto.
    const t = setInterval(() => {
      const d = new Date();
      if (d.getMinutes() !== now.getMinutes() || d.getHours() !== now.getHours()) now = d;
    }, 5000);
    return () => clearInterval(t);
  });
</script>

<svelte:window bind:innerWidth={viewW} bind:innerHeight={viewH} />

<div class="idle" role="status" aria-label="PC spento o non raggiungibile. Sono le {time}.">
  <div class="box" bind:clientWidth={boxW} bind:clientHeight={boxH} style="left:{spot.x}px;top:{spot.y}px">
    <div class="time">{time}</div>
    <div class="date">{date}</div>
    <div class="why">PC spento o non raggiungibile · la dashboard riparte da sola</div>
  </div>
</div>

<style>
  .idle {
    position: absolute;
    inset: 0;
    background: #000;
    overflow: hidden;
  }
  .box {
    position: absolute;
    white-space: nowrap;
    /* Scuro apposta: è uno schermo che resta acceso per ore. */
    color: rgba(255, 255, 255, 0.42);
  }
  .time {
    font-size: clamp(56px, 22vmin, 220px);
    font-weight: 600;
    font-variant-numeric: tabular-nums;
    letter-spacing: -0.03em;
    line-height: 1;
  }
  .date {
    margin-top: 0.5em;
    font-size: clamp(16px, 4vmin, 40px);
    font-weight: 500;
  }
  .why {
    margin-top: 0.9em;
    max-width: 86vw;
    color: rgba(255, 255, 255, 0.26);
    white-space: normal;
    font-size: clamp(11px, 2vmin, 18px);
  }
</style>
