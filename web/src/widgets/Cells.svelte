<script lang="ts">
  import type { Row } from '../lib/rows';
  import Icon from './Icon.svelte';
  import Reading from './Reading.svelte';

  // Valori affiancati in celle, etichetta sopra e numero sotto: i dettagli sotto l'arco dell'indicatore e
  // l'elenco in griglia. Due per riga; in una card molto larga (o bassa) fino a quattro; sotto un numero, in una
  // card stretta e alta, uno per riga.
  let {
    rows,
    fill = false,
    stack = false,
  }: {
    rows: Row[];
    /** Le celle sono tutto il contenuto della card (elenco): ne riempiono l'altezza. Senza, stanno in fondo, sotto l'arco. */
    fill?: boolean;
    /** In una card stretta e alta vanno uno per riga (sotto un numero c'è l'altezza per farlo; sotto un arco no). */
    stack?: boolean;
  } = $props();

  /** Come si dispongono con `per` celle per riga: una cella larga (più valori in fila) ne occupa due. */
  function arrange(per: number) {
    let col = 0;
    let lines = 1;
    let widest = 0;
    const cols = rows.map((r) => {
      const span = r.wide ? 2 : 1;
      if (col + span > per) {
        col = 0;
        lines++;
      }
      const at = col;
      col += span;
      widest = Math.max(widest, col);
      return at;
    });
    return { cols, lines, widest };
  }
  const two = $derived(arrange(2));
  const four = $derived(arrange(4));
</script>

<!-- Il numero di colonne e di righe serve al foglio di stile per scegliere la misura del testo. -->
<div class="cells" class:fill class:stack style:--count={rows.length} style:--cols={two.widest} style:--rows={two.lines} style:--cols-wide={four.widest} style:--rows-wide={four.lines}>
  {#each rows as d, i (i)}
    <div class="d" class:wide={d.wide} class:end={two.cols[i] === 1}>
      <span class="label">{#if d.icon}<Icon name={d.icon} />{/if}{d.label}</span>
      <span class="val" class:missing={d.missing} style:color={d.color}><Reading parts={d.parts} /></span>
    </div>
  {/each}
</div>

<style>
  .cells {
    flex: none;
    display: grid;
    grid-template-columns: repeat(var(--c, var(--cols, 2)), minmax(0, 1fr));
    gap: 0.3em 0.6em;
    padding-top: 0.45em;
    border-top: 1px solid var(--grid);
    /* Si devono leggere anche da lontano: sono i dettagli che si guardano più spesso. Etichetta sopra e valore
       sotto, due per riga: con mezza card a testa il testo può essere grande. Dal terzo dettaglio si va a capo
       (e l'arco cede un po' di altezza); uno solo sta al centro. La misura segue la larghezza della card e,
       nelle card basse, l'altezza che resta tolti titolo e arco, divisa per il numero di righe. */
    font-size: 2.4vmin;
    font-size: clamp(13px, min(8.4cqw, calc((100cqh - 100px - var(--sub-h, 0px)) / (5.5 * var(--r, var(--rows, 1))))), 28px);
    line-height: 1.15;
  }
  /* Elenco: le celle hanno tutta la card sotto il titolo e le righe si dividono l'altezza in parti uguali. A due
     per riga il testo è grande quanto i dettagli di un indicatore largo uguale: affiancati sulla dashboard si
     leggono come una cosa sola. In altezza devono starci etichetta e numero di ogni riga. */
  .cells.fill {
    flex: 1;
    min-height: 0;
    grid-auto-rows: minmax(0, 1fr);
    align-items: center;
    margin-top: 0.3em;
    padding-top: 0.2em;
    font-size: clamp(
      13px,
      min(calc(16.8cqw / var(--c, var(--cols, 2))), calc((100cqh - 56px - var(--sub-h, 0px)) / (2.75 * var(--r, var(--rows, 1))))),
      46px
    );
  }
  .d {
    display: flex;
    flex-direction: column;
    gap: 0.08em;
    min-width: 0;
    white-space: nowrap;
  }
  /* Più valori in fila («Elenca») non stanno in mezza card: la cella prende il posto di due. */
  .d.wide {
    grid-column: span 2;
  }
  /* Colonna di sinistra allineata a sinistra, quella di destra a destra: i testi seguono i bordi della card. */
  .d.end {
    text-align: right;
  }
  .d:only-child {
    text-align: center;
  }
  /* Card molto larga: c'è posto per tenerli tutti su una riga (fino a quattro). Sotto l'arco lo stesso nelle card
     basse, dove una seconda riga toglierebbe quasi tutto lo spazio all'arco. */
  @container (min-width: 560px) or (max-height: 240px) {
    .cells:not(.fill) {
      --c: var(--cols-wide);
      --r: var(--rows-wide);
    }
    .cells:not(.fill) .d {
      text-align: center;
    }
    .cells:not(.fill) .d:first-child:not(:only-child) {
      text-align: left;
    }
    .cells:not(.fill) .d:last-child:not(:only-child) {
      text-align: right;
    }
  }
  /* Nell'elenco quattro per riga solo se la card è larga: l'altezza è tutta delle celle. Con più righe da quattro
     le colonne si leggono meglio tutte allineate a sinistra. */
  @container (min-width: 560px) {
    .cells.fill {
      --c: var(--cols-wide);
      --r: var(--rows-wide);
    }
    .cells.fill .d:not(:only-child) {
      text-align: left;
    }
  }
  /* Card stretta e alta: affiancati sarebbero minuscoli. Uno per riga, etichetta a sinistra e valore a destra,
     con il testo grande quanto permettono la larghezza e l'altezza che resta sotto titolo e numero. */
  @container (max-width: 240px) and (min-height: 241px) {
    .cells.stack {
      --c: 1;
      gap: 0.25em;
      font-size: clamp(13px, min(10.5cqw, calc((100cqh - 150px - var(--sub-h, 0px)) / (1.6 * var(--count)))), 28px);
    }
    .cells.stack .d {
      flex-direction: row;
      align-items: baseline;
      justify-content: space-between;
      gap: 0.6em;
      text-align: left;
    }
    .cells.stack .d.wide {
      grid-column: auto;
    }
    .cells.stack .label {
      flex: 1;
      min-width: 0;
    }
    .cells.stack .val {
      flex: none;
    }
  }
  /* Un'etichetta o un valore più lunghi dello spazio si accorciano con i puntini: mai sopra il vicino. */
  .label,
  .val {
    /* Taglio solo in larghezza: in altezza le lettere con la coda (g, p) non vanno mozzate. */
    overflow-x: clip;
    overflow-y: visible;
    text-overflow: ellipsis;
  }
  .label {
    color: var(--ink-2);
    font-size: 0.76em;
  }
  .val {
    font-weight: 600;
  }
  .missing {
    color: var(--ink-2);
  }
</style>
