<script lang="ts" module>
  /** Chiave con cui le righe sanno se il loro elenco si può riordinare (e quindi se mostrare la maniglia). */
  export const ROWS = Symbol('rows');
  export type RowsContext = { readonly movable: boolean };

  /** La stessa lista con un elemento spostato da un posto a un altro. */
  export function moved<T>(list: T[], from: number, to: number): T[] {
    const next = [...list];
    next.splice(to, 0, ...next.splice(from, 1));
    return next;
  }
</script>

<script lang="ts">
  import { setContext, tick, type Snippet } from 'svelte';

  // Un elenco di righe (Row), una sotto l'altra. Con `onmove` si riordina: ogni riga mostra una maniglia, che si
  // trascina su e giù (o si sposta con le frecce da tastiera). Vale per qualunque elenco: chi lo usa dice solo
  // cosa fare quando una riga cambia posto.

  let {
    label,
    onmove,
    children,
  }: {
    label?: string;
    /** Una riga è stata portata dal posto `from` al posto `to` (contati da zero). */
    onmove?: (from: number, to: number) => void;
    children: Snippet;
  } = $props();

  setContext<RowsContext>(ROWS, {
    get movable() {
      return !!onmove;
    },
  });

  let ul = $state<HTMLUListElement>();
  let dragging = $state(false);

  const items = () => [...ul!.children] as HTMLElement[];
  const rowOf = (e: Event) => (e.target as HTMLElement).closest('.grip')?.closest('li') ?? null;

  function down(e: PointerEvent) {
    const row = onmove && e.button === 0 ? rowOf(e) : null;
    if (!row) return;
    e.preventDefault();
    const rows = items();
    const from = rows.indexOf(row);
    const boxes = rows.map((el) => el.getBoundingClientRect());
    const centers = boxes.map((b) => b.top + b.height / 2);
    // Di quanto si spostano le altre per fare posto: l'altezza della riga più lo spazio tra due righe.
    const step = boxes[from].height + (parseFloat(getComputedStyle(ul!).rowGap) || 0);
    const startY = e.clientY;
    let to = from;
    dragging = true;
    row.classList.add('moving');

    const move = (ev: PointerEvent) => {
      // La riga resta dentro l'elenco.
      const dy = Math.max(boxes[0].top - boxes[from].top, Math.min(boxes[boxes.length - 1].bottom - boxes[from].bottom, ev.clientY - startY));
      const center = centers[from] + dy;
      to = centers.filter((c, i) => i !== from && c < center).length;
      rows.forEach((el, i) => {
        const shift = i === from ? dy : from < to && i > from && i <= to ? -step : to < from && i >= to && i < from ? step : 0;
        el.style.transform = shift ? `translateY(${shift}px)` : '';
      });
    };
    const end = (ev: PointerEvent) => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', end);
      window.removeEventListener('pointercancel', end);
      dragging = false;
      row.classList.remove('moving');
      for (const el of rows) el.style.transform = '';
      if (ev.type === 'pointerup' && to !== from) onmove!(from, to);
    };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', end);
    window.addEventListener('pointercancel', end);
  }

  /** Da tastiera: con la maniglia a fuoco, freccia su e freccia giù spostano la riga di un posto. */
  async function key(e: KeyboardEvent) {
    const row = onmove && (e.key === 'ArrowUp' || e.key === 'ArrowDown') ? rowOf(e) : null;
    if (!row) return;
    e.preventDefault();
    const rows = items();
    const from = rows.indexOf(row);
    const to = from + (e.key === 'ArrowUp' ? -1 : 1);
    if (to < 0 || to >= rows.length) return;
    onmove!(from, to);
    await tick();
    items()[to]?.querySelector<HTMLElement>('.grip')?.focus();
  }
</script>

<ul bind:this={ul} class:dragging aria-label={label} onpointerdown={down} onkeydown={key}>
  {@render children()}
</ul>

<style>
  ul {
    display: flex;
    flex-direction: column;
    gap: 6px;
    margin: 0;
    padding: 0;
    list-style: none;
  }
  /* Mentre si trascina le altre righe scivolano per fare posto; quella in mano segue il puntatore, sopra le altre. */
  ul.dragging {
    cursor: grabbing;
    user-select: none;
  }
  ul.dragging > :global(li) {
    transition: transform 0.12s ease;
  }
  ul > :global(li.moving) {
    position: relative;
    z-index: 1;
    transition: none;
    box-shadow: 0 8px 22px rgba(0, 0, 0, 0.45);
    border-color: var(--series-1);
  }
</style>
