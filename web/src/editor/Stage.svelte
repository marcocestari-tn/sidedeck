<script lang="ts">
  import { dotsBand, type Layout, type Page, type WidgetDef } from '../lib/layout';
  import { fits, type Rect } from '../lib/layoutOps';
  import { minFor } from '../lib/widgetTypes';
  import Grid from '../Grid.svelte';
  import Dots from '../Dots.svelte';
  import WidgetPreview from './WidgetPreview.svelte';
  import Handles, { type Pull } from './Handles.svelte';

  let {
    doc,
    page,
    device,
    selectedId = $bindable(),
    overShelf = $bindable(false),
    moving = $bindable(false),
    zoom = $bindable(1),
    onpark,
    onshow,
  }: {
    doc: Layout;
    /** La pagina aperta: l'anteprima ne mostra una alla volta. */
    page: Page;
    device: { w: number; h: number };
    selectedId: string | null;
    /** Vero mentre un widget trascinato dalla griglia si trova sopra lo spazio di appoggio. */
    overShelf?: boolean;
    /** Vero mentre si sta spostando un widget della griglia: l'appoggio si mostra come zona di rilascio. */
    moving?: boolean;
    /** Di quanto l'anteprima è rimpicciolita rispetto allo schermo vero: l'appoggio disegna i suoi widget uguali. */
    zoom?: number;
    /** Il widget è stato rilasciato sullo spazio di appoggio. */
    onpark: (id: string) => void;
    /** Si è fatto clic su un pallino dell'anteprima: si apre quella pagina. */
    onshow: (id: string) => void;
  } = $props();

  type Mode = 'move' | Pull;
  type Drag = { id: string; mode: Mode; startCol: number; startRow: number; orig: Rect; cand: Rect; valid: boolean };

  /** La parte dello schermo dove stanno i widget: tutto, meno la fascia dei pallini quando le pagine sono più di una. */
  const area = $derived({ w: device.w, h: device.h - dotsBand(doc) });
  let deviceEl = $state<HTMLDivElement>();
  /** Lo spazio a disposizione dell'anteprima. */
  let availW = $state(0);
  let availH = $state(0);
  let drag = $state<Drag | null>(null);
  /** Dove si trova il puntatore quando il widget trascinato è uscito dallo schermo del tablet. */
  let carry = $state<{ x: number; y: number } | null>(null);
  const carried = $derived(drag && carry ? (page.widgets.find((x) => x.id === drag!.id) ?? null) : null);
  /** Un widget in arrivo da fuori (appoggio o galleria): dove cadrebbe e se ci sta. */
  let place = $state<{ cand: Rect; valid: boolean } | null>(null);

  const isOverShelf = (e: PointerEvent) => !!document.elementFromPoint(e.clientX, e.clientY)?.closest('[data-shelf]');

  /** Chiamato mentre si trascina un widget da fuori: mostra dove cadrebbe, centrato sotto il puntatore. */
  export function hoverPlace(e: PointerEvent, size: { w: number; h: number }) {
    const r = deviceEl!.getBoundingClientRect();
    if (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) {
      place = null;
      return;
    }
    const c = cellAt(e);
    const { cols, rows } = doc.grid;
    const w = Math.min(size.w, cols);
    const h = Math.min(size.h, rows);
    const cand = {
      x: clamp(c.col - Math.floor((w - 1) / 2), 0, cols - w),
      y: clamp(c.row - Math.floor((h - 1) / 2), 0, rows - h),
      w,
      h,
    };
    place = { cand, valid: fits(doc.grid, page.widgets, cand) };
  }

  /** Fine del trascinamento da fuori: restituisce il rettangolo dove piazzare, o null se lì non si può. */
  export function dropPlace(): Rect | null {
    const p = place;
    place = null;
    return p && p.valid ? p.cand : null;
  }

  // L'anteprima è disegnata alle misure vere dello schermo del tablet e poi rimpicciolita in blocco:
  // testi, margini e proporzioni sono quelli che si vedranno sul dispositivo.
  // Con l'appoggio allargato molto lo spazio può farsi minimo: l'anteprima non scende sotto un decimo.
  const scale = $derived(availW > 0 ? Math.max(0.1, Math.min((availW - 48) / device.w, (availH - 48) / device.h, 1)) : 0.5);
  $effect(() => {
    zoom = scale;
  });

  /** Posizione del puntatore in blocchi di griglia (con la parte decimale). */
  function cellAt(e: PointerEvent) {
    const r = deviceEl!.getBoundingClientRect();
    const s = r.width / device.w;
    const px = (e.clientX - r.left) / s;
    const py = (e.clientY - r.top) / s;
    const { cols, rows, gap, padding } = doc.grid;
    const cw = (device.w - 2 * padding - (cols - 1) * gap) / cols;
    const ch = (area.h - 2 * padding - (rows - 1) * gap) / rows;
    return {
      col: Math.floor((px - padding + gap / 2) / (cw + gap)),
      row: Math.floor((py - padding + gap / 2) / (ch + gap)),
    };
  }

  const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));

  function start(e: PointerEvent, w: WidgetDef, mode: Mode) {
    if (e.button !== 0) return;
    e.preventDefault();
    e.stopPropagation();
    (document.activeElement as HTMLElement | null)?.blur?.();
    selectedId = w.id;
    const c = cellAt(e);
    const orig = { x: w.x, y: w.y, w: w.w, h: w.h };
    drag = { id: w.id, mode, startCol: c.col, startRow: c.row, orig, cand: { ...orig }, valid: true };
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
  }

  function move(e: PointerEvent) {
    if (!drag) return;
    const w = page.widgets.find((x) => x.id === drag!.id);
    if (!w) return;
    if (drag.mode === 'move') {
      overShelf = isOverShelf(e);
      moving = true;
      const r = deviceEl!.getBoundingClientRect();
      const outside = e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
      carry = outside ? { x: e.clientX, y: e.clientY } : null;
      if (outside) {
        // Fuori dallo schermo del tablet (verso l'appoggio o altrove) la griglia non c'entra più:
        // il widget resta dov'era arrivato e non si segnala nessun posto occupato.
        drag.cand = { x: w.x, y: w.y, w: w.w, h: w.h };
        drag.valid = true;
        return;
      }
    }
    const c = cellAt(e);
    const { cols, rows } = doc.grid;
    const [minW, minH] = minFor(w.type, doc.grid, device);
    const o = drag.orig;
    const cand = { ...o };
    if (drag.mode === 'move') {
      cand.x = clamp(o.x + c.col - drag.startCol, 0, cols - o.w);
      cand.y = clamp(o.y + c.row - drag.startRow, 0, rows - o.h);
    } else {
      if (drag.mode !== 's') cand.w = clamp(c.col - o.x + 1, Math.min(minW, cols - o.x), cols - o.x);
      if (drag.mode !== 'e') cand.h = clamp(c.row - o.y + 1, Math.min(minH, rows - o.y), rows - o.y);
    }
    const ok = fits(doc.grid, page.widgets, cand, w.id);
    drag.cand = cand;
    drag.valid = ok;
    // Ogni passo valido viene applicato subito: il tablet segue il trascinamento in tempo reale.
    if (ok && (w.x !== cand.x || w.y !== cand.y || w.w !== cand.w || w.h !== cand.h)) {

      w.x = cand.x;
      w.y = cand.y;
      w.w = cand.w;
      w.h = cand.h;
    }
  }

  function end(e: PointerEvent) {
    const d = drag;
    drag = null;
    overShelf = false;
    moving = false;
    carry = null;
    if (!d || d.mode !== 'move' || e.type !== 'pointerup' || !isOverShelf(e)) return;
    // Rilasciato sull'appoggio: viene messo da parte con la posizione e la misura che aveva prima del trascinamento.
    const w = page.widgets.find((x) => x.id === d.id);
    if (w) Object.assign(w, d.orig);
    onpark(d.id);
  }
</script>

<div class="stage" bind:clientWidth={availW} bind:clientHeight={availH}>
  {#if carried && carry}
    <div class="ui-carry" style="left:{carry.x}px;top:{carry.y}px">
      <WidgetPreview w={carried} grid={doc.grid} device={area} maxW={200} maxH={140} />
    </div>
  {/if}
  <div class="frame" style="width:{device.w * scale}px;height:{device.h * scale}px">
    <div class="device" style="width:{device.w}px;height:{device.h}px;transform:scale({scale})">
     <div class="area" bind:this={deviceEl} style="height:{area.h}px">
      <Grid grid={doc.grid} widgets={page.widgets} />

      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <div
        class="overlay"
        style="--cols:{doc.grid.cols};--rows:{doc.grid.rows};--gap:{doc.grid.gap}px;--pad:{doc.grid.padding}px"
        onpointerdown={() => (selectedId = null)}
        onpointermove={move}
        onpointerup={end}
        onpointercancel={end}
      >
        <!-- Rosso: lì il widget non ci sta. Blu: è dove cadrebbe quello in arrivo da fuori. -->
        {#if drag && !drag.valid}
          <div class="ghost" style="grid-column:{drag.cand.x + 1} / span {drag.cand.w};grid-row:{drag.cand.y + 1} / span {drag.cand.h}"></div>
        {/if}
        {#if place}
          <div
            class="ghost"
            class:ok={place.valid}
            style="grid-column:{place.cand.x + 1} / span {place.cand.w};grid-row:{place.cand.y + 1} / span {place.cand.h}"
          ></div>
        {/if}

        {#each page.widgets as w (w.id)}
          <div
            class="box ui-pick"
            class:selected={selectedId === w.id}
            class:moving={drag?.id === w.id}
            class:away={drag?.id === w.id && carry !== null}
            style="grid-column:{w.x + 1} / span {w.w};grid-row:{w.y + 1} / span {w.h}"
            onpointerdown={(e) => start(e, w, 'move')}
          >
            {#if selectedId === w.id}
              <Handles onstart={(e, pull) => start(e, w, pull)} />
            {/if}
          </div>
        {/each}
      </div>
     </div>
      {#if doc.pages.length > 1}
        <Dots pages={doc.pages} current={doc.pages.findIndex((p) => p.id === page.id)} onpick={(i) => onshow(doc.pages[i].id)} />
      {/if}
    </div>
  </div>
</div>

<style>
  .stage {
    position: relative;
    flex: 1;
    min-width: 0;
    min-height: 0;
    display: grid;
    place-items: center;
    overflow: hidden;
    background:
      radial-gradient(circle at 1px 1px, rgba(255, 255, 255, 0.05) 1px, transparent 0) 0 0 / 22px 22px,
      #101010;
  }
  .box.moving.away {
    box-shadow: inset 0 0 0 3px var(--series-1);
    background: rgba(16, 16, 16, 0.72);
  }
  .frame {
    position: relative;
    border-radius: 14px;
    box-shadow:
      0 0 0 1px rgba(255, 255, 255, 0.14),
      0 0 0 9px #1c1c1c,
      0 0 0 10px rgba(255, 255, 255, 0.08),
      0 30px 80px rgba(0, 0, 0, 0.6);
  }
  .device {
    position: absolute;
    left: 0;
    top: 0;
    transform-origin: 0 0;
    overflow: hidden;
    border-radius: 14px;
    background: radial-gradient(120% 90% at 50% 0%, #151515 0%, var(--page) 62%);
  }
  .area {
    position: absolute;
    left: 0;
    top: 0;
    width: 100%;
  }
  .overlay {
    position: absolute;
    inset: 0;
    box-sizing: border-box;
    display: grid;
    grid-template-columns: repeat(var(--cols), minmax(0, 1fr));
    grid-template-rows: repeat(var(--rows), minmax(0, 1fr));
    gap: var(--gap);
    padding: var(--pad);
    touch-action: none;
  }
  .ghost {
    border: 2px solid var(--critical);
    background: rgba(220, 60, 61, 0.16);
    border-radius: 18px;
    pointer-events: none;
    z-index: 3;
  }
  .ghost.ok {
    border-color: var(--series-1);
    background: rgba(51, 140, 237, 0.2);
  }
  /* Contorno e maniglie sono quelli comuni (.ui-pick in ui.css, Handles.svelte): qui c'è solo chi sta sopra a chi. */
  .box {
    z-index: 1;
  }
  .box.selected {
    z-index: 2;
  }
  .box.moving {
    cursor: grabbing;
  }
</style>
