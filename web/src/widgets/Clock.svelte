<script lang="ts">
  import type { WidgetDef } from '../lib/layout';
  import { clockOptions, language } from '../lib/i18n';

  let { w }: { w: WidgetDef } = $props();

  let now = $state(new Date());

  $effect(() => {
    const t = setInterval(() => (now = new Date()), 1000);
    return () => clearInterval(t);
  });

  const time = $derived(now.toLocaleTimeString(language(), clockOptions));
  const day = $derived(now.toLocaleDateString(language(), { weekday: 'long' }));
  const date = $derived(now.toLocaleDateString(language(), { day: 'numeric', month: 'long' }));
</script>

<div class="card">
  <div class="body">
    <div class="time num">{time}</div>
    <div class="when">
      <span class="day">{day}</span>
      <span class="date">{date}</span>
    </div>
  </div>
</div>

<style>
  .body {
    flex-direction: row !important;
    align-items: center;
    gap: 0.5em;
    font-size: 5vmin;
    font-size: clamp(18px, min(52cqh, 17cqw), 110px);
  }
  .time {
    font-weight: 650;
    letter-spacing: -0.02em;
    line-height: 1;
  }
  .when {
    display: flex;
    flex-direction: column;
    gap: 0.15em;
    min-width: 0;
    font-size: 0.4em;
    line-height: 1.15;
    white-space: nowrap;
  }
  .day {
    color: var(--ink);
    text-transform: capitalize;
  }
  .date {
    color: var(--ink-2);
  }
  /* Card alta rispetto alla larghezza: affiancata alla data l'ora resterebbe piccola, perché la riga è
     limitata dalla larghezza. Qui l'ora va sopra, grande, e la data sotto su una riga sola. La data segue
     la larghezza: deve starci anche la più lunga ("Mercoledì 30 settembre"). */
  @container (max-aspect-ratio: 2/1) and (min-height: 120px) {
    .body {
      flex-direction: column !important;
      justify-content: center;
      gap: 0.08em;
      font-size: clamp(18px, min(50cqh, 30cqw), 160px);
    }
    .when {
      flex-direction: row;
      gap: 0.35em;
      font-size: min(7.4cqw, 0.45em);
    }
  }
  /* Card alta e con spazio: giorno e data vanno su due righe, così possono essere molto più grandi
     (su una riga sola "Mercoledì 30 settembre" obbliga a un testo piccolo). */
  @container (max-aspect-ratio: 2/1) and (min-height: 200px) {
    /* Ora più due righe di data: l'ora si ferma dove le tre righe stanno ancora nell'altezza. */
    .body {
      font-size: clamp(18px, min(40cqh, 30cqw), 160px);
    }
    .when {
      flex-direction: column;
      align-items: center;
      gap: 0.05em;
      margin-top: 0.12em;
      font-size: min(11cqw, 0.4em);
    }
  }
</style>
