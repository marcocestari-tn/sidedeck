import { MAX_PAGES, type Agg, type Grid, type Layout, type ListItem, type Orientation, type Page, type WidgetDef } from './layout';

export type Rect = { x: number; y: number; w: number; h: number };

const overlaps = (a: Rect, b: Rect) => a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;

const inBounds = (grid: Grid, r: Rect) => r.x >= 0 && r.y >= 0 && r.w >= 1 && r.h >= 1 && r.x + r.w <= grid.cols && r.y + r.h <= grid.rows;

/** I widget piazzati, di tutte le pagine. */
const placed = (layout: Layout) => layout.pages.flatMap((p) => p.widgets);

/** Il rettangolo sta nella griglia e non tocca gli altri widget della pagina (escluso quello che si sta spostando). */
export function fits(grid: Grid, widgets: WidgetDef[], r: Rect, ignoreId?: string): boolean {
  return inBounds(grid, r) && !widgets.some((o) => o.id !== ignoreId && overlaps(o, r));
}

/** Primo spazio libero di quella misura nella pagina, leggendo la griglia riga per riga. */
export function firstFree(grid: Grid, widgets: WidgetDef[], w: number, h: number): { x: number; y: number } | null {
  for (let y = 0; y + h <= grid.rows; y++) {
    for (let x = 0; x + w <= grid.cols; x++) {
      if (fits(grid, widgets, { x, y, w, h })) return { x, y };
    }
  }
  return null;
}

/** Il primo nome libero fatto di prefisso e numero. */
function firstUnused(prefix: string, used: Set<string>): string {
  for (let n = 1; ; n++) {
    const id = `${prefix}${n}`;
    if (!used.has(id)) return id;
  }
}

/** Un identificativo che nessun widget della dashboard usa: né sulle pagine né nell'appoggio. */
export function newId(layout: Layout, type: string): string {
  return firstUnused(`${type}-`, new Set([...placed(layout), ...(layout.parked ?? [])].map((w) => w.id)));
}

// ---------- pagine ----------

/** Aggiunge una pagina vuota in fondo. Restituisce null se sono già al limite. */
export function addPage(layout: Layout): Page | null {
  if (layout.pages.length >= MAX_PAGES) return null;
  const page: Page = { id: firstUnused('p', new Set(layout.pages.map((p) => p.id))), widgets: [] };
  layout.pages.push(page);
  return page;
}

/**
 * Toglie una pagina (mai l'ultima rimasta). I suoi widget non vanno persi: finiscono nell'appoggio.
 * Restituisce quanti ne ha messi da parte, oppure -1 se non l'ha tolta.
 */
export function removePage(layout: Layout, index: number): number {
  if (layout.pages.length <= 1 || !layout.pages[index]) return -1;
  const [page] = layout.pages.splice(index, 1);
  if (page.widgets.length) layout.parked = [...(layout.parked ?? []), ...page.widgets];
  return page.widgets.length;
}


// ---------- griglia (la stessa per tutte le pagine) ----------

/**
 * Cambia le misure della griglia. I widget che non ci stanno più non vengono schiacciati né persi:
 * finiscono nell'appoggio. Restituisce quanti ne ha messi da parte.
 */
export function applyGrid(layout: Layout, cols: number, rows: number): number {
  layout.grid.cols = cols;
  layout.grid.rows = rows;
  const out: WidgetDef[] = [];
  for (const page of layout.pages) {
    const keep = page.widgets.filter((w) => inBounds(layout.grid, w));
    if (keep.length === page.widgets.length) continue;
    out.push(...page.widgets.filter((w) => !inBounds(layout.grid, w)));
    page.widgets = keep;
  }
  if (out.length) layout.parked = [...(layout.parked ?? []), ...out];
  return out.length;
}

/** Il limite che il servizio accetta per colonne e righe. */
export const GRID_MAX = 48;

type Screen = { w: number; h: number };

/** Lo schermo di un dispositivo nel verso per cui la dashboard è disegnata (lo stesso, se non ne ha uno). */
export function oriented(screen: Screen, orientation: Orientation | undefined): Screen {
  return orientation && (orientation === 'portrait') !== screen.h > screen.w ? { w: screen.h, h: screen.w } : screen;
}

/** Un blocco di quella griglia su quello schermo, in pixel. */
function block(grid: Grid, screen: Screen): Screen {
  return {
    w: (screen.w - 2 * grid.padding - (grid.cols - 1) * grid.gap) / grid.cols,
    h: (screen.h - 2 * grid.padding - (grid.rows - 1) * grid.gap) / grid.rows,
  };
}

/**
 * La griglia non è fatta per quello schermo: i blocchi vengono larghi più del doppio dell'altezza, o il contrario
 * (la griglia di un tablet in orizzontale su un telefono in verticale). I widget ci stanno, ma schiacciati.
 */
export function misfit(grid: Grid, screen: Screen): boolean {
  const b = block(grid, screen);
  return b.w <= 0 || b.h <= 0 || b.w > 2 * b.h || b.h > 2 * b.w;
}

/**
 * Una griglia adatta a quello schermo: blocchi quasi quadrati di una cinquantina di pixel, colonne pari (due
 * widget affiancati si dividono lo schermo a metà) e, sugli schermi stretti, spazi più piccoli.
 */
export function fitGrid(grid: Grid, screen: Screen): Grid {
  const narrow = Math.min(screen.w, screen.h) < 500;
  const gap = narrow ? Math.min(grid.gap, 8) : grid.gap;
  const padding = narrow ? Math.min(grid.padding, 10) : grid.padding;
  const within = (n: number, min: number) => Math.max(min, Math.min(GRID_MAX, n));
  const cols = within(2 * Math.round((screen.w - 2 * padding + gap) / 104), 2);
  const stepW = (screen.w - 2 * padding + gap) / cols;
  const rows = within(Math.round((screen.h - 2 * padding + gap) / stepW), 1);
  return { cols, rows, gap, padding };
}

/** Si può raddoppiare solo finché la griglia resta entro il limite. */
export function canDouble(layout: Layout): boolean {
  return layout.grid.cols * 2 <= GRID_MAX && layout.grid.rows * 2 <= GRID_MAX;
}

/**
 * Griglia più fitta: il doppio dei blocchi in larghezza e in altezza. Ogni widget raddoppia posizione e misura,
 * quindi sullo schermo resta identico; da lì in poi si sposta e si ridimensiona a mezzi passi.
 */
export function doubleGrid(layout: Layout): boolean {
  if (!canDouble(layout)) return false;
  layout.grid.cols *= 2;
  layout.grid.rows *= 2;
  for (const w of [...placed(layout), ...(layout.parked ?? [])]) {
    w.x *= 2;
    w.y *= 2;
    w.w *= 2;
    w.h *= 2;
  }
  return true;
}

const even = (n: number) => n % 2 === 0;

/** Si può dimezzare solo se nessun widget piazzato è su un mezzo passo: altrimenti cambierebbe posto o misura. */
export function canHalve(layout: Layout): boolean {
  return even(layout.grid.cols) && even(layout.grid.rows) && placed(layout).every((w) => even(w.x) && even(w.y) && even(w.w) && even(w.h));
}

/** Griglia meno fitta: l'inverso di doubleGrid. I widget nell'appoggio si arrotondano per eccesso. */
export function halveGrid(layout: Layout): boolean {
  if (!canHalve(layout)) return false;
  layout.grid.cols /= 2;
  layout.grid.rows /= 2;
  for (const w of placed(layout)) {
    w.x /= 2;
    w.y /= 2;
    w.w /= 2;
    w.h /= 2;
  }
  for (const w of layout.parked ?? []) {
    w.x = Math.floor(w.x / 2);
    w.y = Math.floor(w.y / 2);
    w.w = Math.max(1, Math.ceil(w.w / 2));
    w.h = Math.max(1, Math.ceil(w.h / 2));
  }
  return true;
}

/** Scrive nel widget (o in una sua riga) i sensori scelti; l'operazione c'è solo se sono più di uno. */
export function setSensors(target: WidgetDef | ListItem, ids: string[], agg: Agg | undefined) {
  target.sensors = ids;
  if (agg) target.agg = agg;
  else delete target.agg;
}
