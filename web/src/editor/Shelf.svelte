<script lang="ts">
  import { tick } from 'svelte';
  import type { Layout, WidgetDef } from '../lib/layout';
  import { minFor, typeInfo } from '../lib/widgetTypes';
  import { widgetComponents } from '../widgets';
  import Handles, { type Pull } from './Handles.svelte';
  import Glyph from './ui/Glyph.svelte';
  import Resizer from './ui/Resizer.svelte';

  // L'appoggio: una piazza accanto all'anteprima dove i widget messi da parte stanno alla loro misura vera,
  // rimpiccioliti quanto l'anteprima. Qui un widget si sceglie, si ridimensiona con le stesse maniglie della
  // griglia (senza doversi prima fare spazio su una pagina) e si trascina sulla griglia per piazzarlo. La piazza
  // si sistema da sola: i widget riempiono lo spazio che c'è, e nel layout non resta scritto dove stanno.
  let {
    doc,
    device,
    screen,
    zoom,
    selectedId,
    target,
    armed,
    ongrab,
  }: {
    doc: Layout;
    /** Lo spazio dei widget sullo schermo del dispositivo: da qui la misura in pixel di un blocco. */
    device: { w: number; h: number };
    /** Lo schermo intero del dispositivo: da qui la misura minima di un widget, come sulla griglia. */
    screen: { w: number; h: number };
    /** Di quanto l'anteprima è rimpicciolita: qui i widget lo sono uguale, così hanno la stessa grandezza. */
    zoom: number;
    selectedId: string | null;
    /** Un widget trascinato dalla griglia è sopra l'appoggio: rilasciandolo finisce qui. */
    target: boolean;
    /** Si sta spostando un widget della griglia: l'appoggio si mostra come zona dove rilasciarlo. */
    armed: boolean;
    /** Si è premuto su un widget appoggiato: un clic lo seleziona, trascinarlo lo porta sulla griglia. */
    ongrab: (e: PointerEvent, w: WidgetDef) => void;
  } = $props();

  const parked = $derived(doc.parked ?? []);

  // ---------- larghezza del pannello ----------

  // La sceglie chi usa l'editor trascinando il bordo, e resta quella: non segue il contenuto, perché da lei
  // dipende lo spazio dell'anteprima.
  const REMEMBER = 'sidedeck.editor.shelf';
  const INITIAL = 300;
  const MIN = 220;
  let wanted = $state(Number(localStorage.getItem(REMEMBER)) || INITIAL);
  let windowW = $state(window.innerWidth);
  /** All'anteprima e al pannello del widget resta sempre il loro posto, anche se la finestra si stringe. */
  const max = $derived(Math.max(MIN, windowW - 760));
  const width = $derived(Math.min(max, Math.max(MIN, wanted)));
  $effect(() => localStorage.setItem(REMEMBER, String(wanted)));

  // ---------- la piazza ----------

  // Un blocco della griglia del dispositivo, in pixel veri: la piazza è disegnata a quelle misure e poi
  // rimpicciolita in blocco, come l'anteprima. Così ogni widget sceglie la stessa forma che avrà sul dispositivo.
  const cw = $derived((device.w - 2 * doc.grid.padding - (doc.grid.cols - 1) * doc.grid.gap) / doc.grid.cols);
  const ch = $derived((device.h - 2 * doc.grid.padding - (doc.grid.rows - 1) * doc.grid.gap) / doc.grid.rows);
  const span = (blocks: number, block: number) => blocks * block + (blocks - 1) * doc.grid.gap;

  /** Lo spazio che la piazza ha a disposizione nel pannello, in pixel dello schermo dell'editor. */
  let availW = $state(0);
  /** L'altezza della piazza alle misure vere: la dà il contenuto. */
  let realH = $state(0);
  /** Le colonne di blocchi che stanno nel pannello: i widget si dispongono su queste. */
  const fitCols = $derived(Math.max(1, Math.floor((availW / zoom + doc.grid.gap) / (cw + doc.grid.gap))));
  /**
   * Un widget più largo del pannello prende una riga intera e sporge a destra: il pannello scorre fin lì (o lo
   * si allarga). Gli altri restano disposti sulla larghezza che si vede.
   */
  const realW = $derived(Math.max(availW / zoom, ...parked.map((w) => span(w.w, cw))));

  // ---------- ridimensionare ----------

  type Drag = { id: string; pull: Pull; x: number; y: number; w: number; h: number };
  /**
   * Il widget che si sta ridimensionando, con la misura che aveva. Finché non lo si lascia, nella piazza occupa
   * ancora quel posto: gli altri non si spostano sotto il puntatore, e lui cresce sopra di loro.
   */
  let drag = $state<Drag | null>(null);

  const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));

  function start(e: PointerEvent, w: WidgetDef, pull: Pull) {
    if (e.button !== 0) return;
    e.preventDefault();
    // Non deve partire anche il trascinamento verso la griglia.
    e.stopPropagation();
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
    drag = { id: w.id, pull, x: e.clientX, y: e.clientY, w: w.w, h: w.h };
  }

  function move(e: PointerEvent) {
    if (!drag) return;
    const w = parked.find((x) => x.id === drag!.id);
    if (!w) return;
    // Conta di quanto si è spostato il puntatore da quando ha preso la maniglia, in blocchi. I limiti sono
    // quelli della griglia: non più piccolo della misura minima, non più grande di una pagina.
    const { cols, rows, gap } = doc.grid;
    const [minW, minH] = minFor(w.type, doc.grid, screen);
    const by = (px: number, block: number) => Math.round(px / zoom / (block + gap));
    if (drag.pull !== 's') w.w = clamp(drag.w + by(e.clientX - drag.x, cw), Math.min(minW, cols), cols);
    if (drag.pull !== 'e') w.h = clamp(drag.h + by(e.clientY - drag.y, ch), Math.min(minH, rows), rows);
  }

  function end() {
    drag = null;
  }

  // Un widget appena scelto (messo da parte, o nato dalla galleria) può essere in fondo alla piazza: lo si porta in vista.
  let plaza = $state<HTMLDivElement>();
  $effect(() => {
    const id = selectedId;
    if (!id || !parked.some((w) => w.id === id)) return;
    tick().then(() => plaza?.querySelector(`[data-widget="${CSS.escape(id)}"]`)?.scrollIntoView({ block: 'nearest', inline: 'nearest' }));
  });
</script>

<svelte:window bind:innerWidth={windowW} />

<aside class="shelf" class:target class:armed style:width="{width}px" data-shelf>
  <Resizer bind:width={() => width, (v) => (wanted = v)} min={MIN} {max} initial={INITIAL} label="Larghezza dell'appoggio" />
  <h3>Appoggio</h3>
  {#if armed}
    <div class="drop">
      <Glyph name="drop" size={26} />
      <span>{target ? 'Rilascia per metterlo da parte' : 'Trascinalo qui per metterlo da parte'}</span>
    </div>
  {/if}
  {#if parked.length === 0}
    <p class="ui-hint">Trascina qui i widget per metterli da parte mentre sistemi la griglia. Qui li puoi anche ridimensionare con calma. Sulla dashboard non si vedono{doc.pages.length > 1 ? ', e da qui passano da una pagina all\'altra' : ''}.</p>
  {:else}
    <p class="ui-hint">Sono grandi come sulla griglia. Un clic sceglie un widget: tira le maniglie per ridimensionarlo, trascinalo sulla griglia per piazzarlo{doc.pages.length > 1 ? ' nella pagina aperta' : ''}.</p>
  {/if}

  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div class="plaza" bind:this={plaza} onpointermove={move} onpointerup={end} onpointercancel={end}>
    <div class="fit" bind:clientWidth={availW}>
      <div class="frame" style="width:{realW * zoom}px;height:{realH * zoom}px">
        <div
          class="real"
          bind:clientHeight={realH}
          style="transform:scale({zoom});--cols:{fitCols};--cw:{cw}px;--ch:{ch}px;--gap:{doc.grid.gap}px"
        >
          {#each parked as w (w.id)}
            {@const Widget = widgetComponents[w.type]}
            {@const held = drag?.id === w.id ? drag : w}
            {@const chosen = selectedId === w.id}
            <div class="slot" class:chosen class:pulling={drag?.id === w.id} style="grid-column:span {Math.min(held.w, fitCols)};grid-row:span {held.h}" data-widget={w.id}>
              <div
                class="box ui-pick"
                class:selected={chosen}
                style="width:{span(w.w, cw)}px;height:{span(w.h, ch)}px"
                title="{w.title || typeInfo(w.type).label} · {w.w} × {w.h}"
                onpointerdown={(e) => ongrab(e, w)}
              >
                <div class="inert">
                  {#if Widget}<Widget {w} />{/if}
                </div>
                {#if chosen}
                  <span class="size num" style:font-size="{12 / zoom}px">{w.w} × {w.h}</span>
                  <Handles onstart={(e, pull) => start(e, w, pull)} />
                {/if}
              </div>
            </div>
          {/each}
        </div>
      </div>
    </div>
  </div>
</aside>

<style>
  .shelf {
    position: relative;
    flex: none;
    display: flex;
    flex-direction: column;
    gap: 10px;
    padding: 14px 0 0;
    background: #131313;
    border-left: 1px solid var(--border);
    transition: background 0.12s, box-shadow 0.12s;
  }
  .shelf > h3,
  .shelf > p,
  .shelf > .drop {
    margin-left: 12px;
    margin-right: 12px;
  }
  .shelf.armed {
    background: rgba(51, 140, 237, 0.07);
    box-shadow: inset 0 0 0 2px rgba(51, 140, 237, 0.55);
  }
  .drop {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 8px;
    padding: 18px 10px;
    border: 2px dashed var(--series-1);
    border-radius: 12px;
    color: #9cc8fa;
    font-size: 13px;
    font-weight: 600;
    text-align: center;
    line-height: 1.35;
    animation: pulse 1.1s ease-in-out infinite alternate;
  }
  .shelf.target .drop {
    background: rgba(51, 140, 237, 0.3);
    color: #fff;
    animation: none;
  }
  @keyframes pulse {
    from {
      background: rgba(51, 140, 237, 0.06);
    }
    to {
      background: rgba(51, 140, 237, 0.2);
    }
  }
  @media (prefers-reduced-motion: reduce) {
    .drop {
      animation: none;
    }
  }
  .shelf.target {
    background: rgba(51, 140, 237, 0.14);
    box-shadow: inset 0 0 0 2px var(--series-1);
  }
  h3 {
    margin: 0;
    font-size: 13px;
    font-weight: 600;
  }
  p {
    margin-top: 0;
    margin-bottom: 0;
  }

  /* La piazza: scorre in tutti e due i versi, e ha un margine in cui sporgono contorno e maniglie. */
  .plaza {
    flex: 1;
    min-height: 0;
    padding: 4px 14px 16px 12px;
    overflow: auto;
    scrollbar-gutter: stable;
    touch-action: none;
  }
  .frame {
    position: relative;
  }
  .real {
    position: absolute;
    left: 0;
    top: 0;
    transform-origin: 0 0;
    display: grid;
    grid-template-columns: repeat(var(--cols), var(--cw));
    grid-auto-rows: var(--ch);
    grid-auto-flow: row dense;
    gap: var(--gap);
    align-content: start;
    justify-content: start;
  }
  .slot {
    position: relative;
    min-width: 0;
    min-height: 0;
    /* Portato in vista, intorno gli resta il posto per contorno e maniglie. */
    scroll-margin: 28px;
  }
  .slot.chosen {
    z-index: 2;
  }
  .slot.pulling {
    z-index: 3;
  }
  .box {
    position: absolute;
    left: 0;
    top: 0;
    touch-action: none;
    -webkit-user-select: none;
    user-select: none;
  }
  /* Mentre cresce sopra gli altri, un fondo suo lo stacca da quelli che copre. */
  .pulling .box {
    background: #131313;
    cursor: default;
  }
  /* Il widget si guarda e basta: i tocchi sono del riquadro. Il contorno della scelta gli sta sopra. */
  .inert {
    position: absolute;
    inset: 0;
    pointer-events: none;
  }
  .box::after {
    content: '';
    position: absolute;
    inset: 0;
    border-radius: inherit;
    box-shadow: inherit;
    pointer-events: none;
  }
  .size {
    position: absolute;
    left: 8px;
    top: 8px;
    z-index: 4;
    padding: 0.2em 0.55em;
    border-radius: 999px;
    background: rgba(16, 16, 16, 0.86);
    box-shadow: 0 0 0 1px var(--series-1);
    color: #fff;
    font-weight: 600;
    line-height: 1.3;
    white-space: nowrap;
    pointer-events: none;
  }
</style>
