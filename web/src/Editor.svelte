<script lang="ts">
  import { onMount, untrack } from 'svelte';
  import { live, connect } from './lib/live.svelte';
  import { tr } from './lib/i18n';
  import { MAX_PAGES, dotsBand, pageName, type Layout, type WidgetDef } from './lib/layout';
  import { minFor, sizeFor } from './lib/widgetTypes';
  import { peers, type PeerPage } from './lib/peers.svelte';
  import { addPage, firstFree, fits, newId, oriented, removePage, type Rect } from './lib/layoutOps';
  import Stage from './editor/Stage.svelte';
  import Shelf from './editor/Shelf.svelte';
  import PageTabs from './editor/PageTabs.svelte';
  import PageDialog from './editor/PageDialog.svelte';
  import PairDialog from './editor/PairDialog.svelte';
  import DashboardDialog from './editor/DashboardDialog.svelte';
  import SettingsDialog from './editor/SettingsDialog.svelte';
  import WidgetPreview from './editor/WidgetPreview.svelte';
  import Inspector from './editor/Inspector.svelte';
  import Button from './editor/ui/Button.svelte';

  type Size = { w: number; h: number };
  /** Una dashboard aperta adesso su uno schermo: di chi è e quanto è grande. */
  type Display = Size & { owner: string };
  type Device = { id: string; name: string; online: boolean; screen: Size | null };
  /** Chi ha una dashboard: questo PC (chi la guarda dal browser del PC) oppure un dispositivo abbinato. */
  type Target = { key: string; name: string; online: boolean; screen: Size | null };

  const LOCAL = 'local';
  const REMEMBER = 'sidedeck.editor.device';
  /**
   * Il nome di questo editor, a caso: lo dice al servizio con ogni modifica, per riconoscere le proprie quando il
   * servizio avvisa che una dashboard è cambiata.
   */
  const ME = crypto.randomUUID();
  const SIGNED = { 'X-SideDeck-Editor': ME };

  // Ogni dispositivo ha la sua dashboard: qui si sceglie su quale lavorare. `doc` è una copia di quella di
  // `docKey`: il servizio riceve ogni modifica e la gira alle pagine che la mostrano.
  let doc = $state<Layout | null>(null);
  let docKey = $state<string | null>(null);
  /** Il dispositivo scelto. Manca finché non è arrivato l'elenco dal servizio. */
  let targetKey = $state<string | null>(null);
  let devices = $state.raw<Device[]>([]);
  /** La pagina aperta nell'anteprima, per identificativo; senza (o se non c'è più) è la prima. */
  let pageId = $state<string | null>(null);
  let selectedId = $state<string | null>(null);
  let saving = $state(false);
  let saveError = $state<string | null>(null);
  let notice = $state<string | null>(null);
  let pairing = $state(false);
  let settingsOpen = $state(false);
  let dashboardOpen = $state(false);
  /** È aperta la finestra della pagina (quella aperta nell'anteprima). */
  let pageOpen = $state(false);
  let displays = $state.raw<Display[]>([]);
  /** Il programma di supporto (quello che esegue sul PC le azioni dei pulsanti) è collegato al servizio. */
  let helper = $state(true);
  /** L'ultimo pulsante che sul PC non ha funzionato: di quale dashboard, quale widget e perché. */
  let pressFailure = $state.raw<{ owner: string; id: string; error: string } | null>(null);

  let lastQueued = '';
  /** La modifica che aspetta il suo piccolo intervallo prima di partire. */
  let queued: { key: string; json: string } | null = null;
  /** Le versioni da mandare, l'ultima per ogni dashboard. */
  const pending = new Map<string, string>();
  let pushTimer: ReturnType<typeof setTimeout> | undefined;
  let noticeTimer: ReturnType<typeof setTimeout> | undefined;

  const targets = $derived.by<Target[]>(() => {
    // Questo PC non ha uno schermo fisso: vale la finestra in cui la dashboard è aperta adesso, se c'è.
    const here = displays.find((d) => d.owner === LOCAL && d.w > 0 && d.h > 0);
    return [
      { key: LOCAL, name: tr('editor.main.thisPc'), online: displays.some((d) => d.owner === LOCAL), screen: here ? { w: here.w, h: here.h } : null },
      ...devices.map((d) => ({ key: d.id, name: d.name, online: d.online, screen: d.screen })),
    ];
  });
  const target = $derived(targets.find((t) => t.key === targetKey) ?? targets[0]);
  /** Come si legge un dispositivo nell'elenco: il nome, lo schermo se si sa, e se è collegato adesso. */
  function optionText(t: Target): string {
    if (!t.screen) return t.online ? tr('editor.main.optionOnline', { name: t.name }) : t.name;
    const params = { w: t.screen.w, h: t.screen.h, name: t.name };
    return t.online ? tr('editor.main.optionScreenOnline', params) : tr('editor.main.optionScreen', params);
  }
  /**
   * L'anteprima ha la misura dello schermo del dispositivo scelto, ricordata anche quando è spento, e il verso per
   * cui la dashboard è disegnata: se è fissato, il dispositivo la mostra così comunque lo si tenga.
   */
  const device = $derived<Size>(
    oriented(target.screen && target.screen.w > 0 && target.screen.h > 0 ? { w: target.screen.w, h: target.screen.h } : { w: 1280, h: 800 }, doc?.orientation),
  );
  /** Lo spazio dei widget su quello schermo: con più pagine, in fondo c'è la fascia dei pallini. Le anteprime dei widget si misurano su questo. */
  const area = $derived<Size>({ w: device.w, h: device.h - (doc ? dotsBand(doc) : 0) });
  const pageIndex = $derived(doc ? Math.max(0, doc.pages.findIndex((p) => p.id === pageId)) : 0);
  const page = $derived(doc ? doc.pages[pageIndex] : null);
  // Si seleziona un widget della pagina aperta oppure dell'appoggio, che è comune a tutte le pagine.
  const selected = $derived(
    page && selectedId ? (page.widgets.find((w) => w.id === selectedId) ?? doc!.parked?.find((w) => w.id === selectedId) ?? null) : null,
  );
  /** Il widget selezionato è nello spazio di appoggio, non sulla griglia. */
  const selectedParked = $derived(!!selected && !!page && !page.widgets.includes(selected));

  let stage = $state<ReturnType<typeof Stage>>();
  let overShelf = $state(false);
  /** Etichetta che segue il puntatore mentre si trascina un widget dall'appoggio o dalla galleria. */
  let chip = $state<{ x: number; y: number; w: WidgetDef } | null>(null);
  let moving = $state(false);
  /** Di quanto l'anteprima è rimpicciolita rispetto allo schermo vero: i widget dell'appoggio lo sono uguale. */
  let zoom = $state(1);

  // Il documento come testo: è quello che parte verso il servizio.
  const serialized = $derived(doc ? JSON.stringify(doc) : '');

  // La dashboard del dispositivo scelto arriva dal servizio; da lì in poi comanda l'editor.
  $effect(() => {
    if (live.status !== 'live' || !targetKey || targetKey === docKey) return;
    load(targetKey);
  });

  $effect(() => {
    if (targetKey) localStorage.setItem(REMEMBER, targetKey);
  });

  const dashboardUrl = (key: string) => `/api/admin/dashboards/${encodeURIComponent(key)}`;

  /** Apre la dashboard di un dispositivo. Le modifiche ancora in attesa partono prima, verso la dashboard a cui appartengono. */
  async function load(key: string) {
    flush();
    try {
      const res = await fetch(dashboardUrl(key), { cache: 'no-store' });
      if (key !== targetKey) return; // nel frattempo se n'è scelto un altro
      if (res.status === 404) {
        // Il dispositivo non è più abbinato.
        targetKey = LOCAL;
        return;
      }
      if (!res.ok) throw new Error();
      adopt((await res.json()).layout, key);
      selectedId = null;
    } catch {
      // Servizio non pronto o irraggiungibile: si riprova tra poco, se la scelta è ancora quella.
      setTimeout(() => {
        if (key === targetKey && key !== docKey) load(key);
      }, 1500);
    }
  }

  /** Il contenuto di esempio con cui nasce un widget nuovo, per tipo: lo prepara il servizio con i sensori di questo PC. */
  let samples = $state.raw<Record<string, Partial<WidgetDef>>>({});
  $effect(() => {
    // Il servizio li ha pronti da quando si dichiara in funzione, non prima.
    if (live.status !== 'live') return;
    fetch('/api/admin/samples')
      .then((res) => res.json())
      .then((list: WidgetDef[]) => (samples = Object.fromEntries(list.map((s) => [s.type, s]))))
      .catch(() => {});
  });

  /** Il documento diventa la dashboard di `key` come l'ha il servizio, senza rimandargliela indietro. */
  function adopt(layout: unknown, key: string) {
    lastQueued = JSON.stringify(layout);
    // La dashboard che si lascia diventa «un altro dispositivo», con le pagine come sono qui adesso.
    if (doc && docKey && docKey !== key) peerPages = { ...peerPages, [docKey]: doc.pages.map((p, i) => ({ id: p.id, name: pageName(p, i) })) };
    docKey = key;
    doc = JSON.parse(lastQueued);
    // Un'altra dashboard, o la stessa rifatta dal servizio: si riparte dalla prima pagina.
    pageId = null;
  }

  // Qualsiasi modifica al documento parte verso il servizio, raggruppata in piccoli intervalli.
  $effect(() => {
    if (!doc || !docKey) return;
    const json = serialized;
    if (json === lastQueued) return;
    lastQueued = json;
    queued = { key: docKey, json };
    clearTimeout(pushTimer);
    pushTimer = setTimeout(flush, 60);
  });

  /** Manda subito la modifica in attesa, alla dashboard a cui appartiene (non a quella aperta in quel momento). */
  function flush() {
    clearTimeout(pushTimer);
    if (!queued) return;
    const { key, json } = queued;
    queued = null;
    push(key, json);
  }

  // Un solo invio alla volta, e per ogni dashboard vince sempre l'ultima versione.
  async function push(key: string, json: string) {
    pending.set(key, json);
    if (saving) return;
    saving = true;
    while (pending.size > 0) {
      const [owner, body] = pending.entries().next().value!;
      pending.delete(owner);
      try {
        const res = await fetch(dashboardUrl(owner), { method: 'PUT', headers: { 'Content-Type': 'application/json', ...SIGNED }, body });
        if (res.ok) saveError = null;
        else saveError = (await res.json()).error ?? tr('editor.main.saveRejected');
      } catch {
        // Servizio irraggiungibile (per esempio durante un cambio di rete): si riprova con la versione più recente.
        saveError = tr('editor.main.saveRetry');
        if (!pending.has(owner)) pending.set(owner, body);
        await new Promise((r) => setTimeout(r, 1200));
      }
    }
    saving = false;
  }

  // ---------- gli altri dispositivi ----------

  // Un pulsante può far cambiare pagina a un altro dispositivo: per sceglierla, e per raccontare l'azione con i
  // nomi veri, servono le pagine delle altre dashboard. Si leggono una volta (di nuovo dopo che il servizio è
  // mancato) e poi quando il servizio dice che sono cambiate.
  let peerPages = $state.raw<Record<string, PeerPage[]>>({});
  const asked = new Set<string>();

  async function loadPeer(key: string) {
    try {
      const res = await fetch(dashboardUrl(key), { cache: 'no-store' });
      if (!res.ok) return;
      const layout: Layout = (await res.json()).layout;
      peerPages = { ...peerPages, [key]: layout.pages.map((p, i) => ({ id: p.id, name: pageName(p, i) })) };
    } catch {
      // Servizio irraggiungibile: si rilegge al prossimo cambio.
    }
  }

  $effect(() => {
    if (live.status !== 'live') return asked.clear();
    for (const t of targets) {
      if (asked.has(t.key)) continue;
      asked.add(t.key);
      loadPeer(t.key);
    }
  });
  $effect(() => {
    const e = live.edited;
    if (!e) return;
    // Le proprie modifiche alla dashboard aperta non servono: le sue pagine si prendono da qui quando la si lascia.
    untrack(() => {
      if (e.owner === null) for (const t of targets) loadPeer(t.key);
      else if (e.owner !== docKey || e.by !== ME) loadPeer(e.owner);
    });
  });
  $effect(() => {
    peers.list = targets.filter((t) => t.key !== docKey).map((t) => ({ key: t.key, name: t.name, pages: peerPages[t.key] ?? null }));
    peers.self = docKey;
  });

  // ---------- modifiche fatte da fuori ----------

  /**
   * La dashboard aperta è stata cambiata da qualcun altro (un altro editor, uno script, un ripristino), o può
   * esserlo stata mentre il collegamento mancava: va ripresa dal servizio, altrimenti la prossima modifica fatta
   * qui partirebbe dalla copia vecchia e cancellerebbe la sua.
   */
  let stale = $state(false);
  /** Aumenta quando si è dovuto aspettare (una finestra aperta): fa riprovare. */
  let retry = $state(0);

  $effect(() => {
    const e = live.edited;
    if (e && e.by !== ME && (e.owner === null || e.owner === untrack(() => docKey))) stale = true;
  });

  let wasLive = false;
  $effect(() => {
    const is = live.status === 'live';
    if (is && !wasLive && untrack(() => docKey)) stale = true;
    wasLive = is;
  });

  // La si riprende appena l'editor è fermo: non a metà di un trascinamento, né con una modifica sua in viaggio.
  $effect(() => {
    void retry;
    if (!stale || moving || chip || saving) return;
    // Una finestra aperta lavora su un pezzo del documento che ha in mano: si aspetta che venga chiusa.
    if (document.querySelector('dialog[open]')) {
      const t = setTimeout(() => retry++, 700);
      return () => clearTimeout(t);
    }
    untrack(refresh);
  });

  async function refresh() {
    const key = docKey;
    // Una modifica fatta qui sta per partire: quando è arrivata si ripassa di qui.
    if (!key || queued || pending.size > 0) return;
    stale = false;
    try {
      const res = await fetch(dashboardUrl(key), { cache: 'no-store' });
      // Non c'è più (dispositivo rimosso): alla scelta pensa refreshDevices.
      if (!res.ok || key !== docKey) return;
      const layout = (await res.json()).layout;
      // Nel frattempo si è modificato qui: quella modifica è già in viaggio, e vale lei.
      if (queued || saving || JSON.stringify(layout) === lastQueued) return;
      const at = pageId;
      const chosen = selectedId;
      adopt(layout, key);
      // Si resta sulla pagina e sul widget di prima, se ci sono ancora.
      pageId = doc!.pages.some((p) => p.id === at) ? at : null;
      if (chosen && ![...doc!.pages.flatMap((p) => p.widgets), ...(doc!.parked ?? [])].some((w) => w.id === chosen)) selectedId = null;
      say(tr('editor.main.changedOutside'));
    } catch {
      // Servizio irraggiungibile: si riprova tra poco.
      setTimeout(() => (stale = true), 1500);
    }
  }

  function say(text: string) {
    notice = text;
    clearTimeout(noticeTimer);
    noticeTimer = setTimeout(() => (notice = null), 3500);
  }

  const clone = <T,>(v: T): T => JSON.parse(JSON.stringify(v));

  /** Un widget nuovo di quel tipo, con il contenuto di esempio, non ancora inserito da nessuna parte. */
  function makeWidget(type: string): WidgetDef {
    const [w, h] = sizeFor(type, doc!.grid, device);
    return { ...clone(samples[type] ?? {}), id: newId(doc!, type), type, x: 0, y: 0, w, h };
  }

  /** Toglie il widget da dove si trova (una pagina qualsiasi o l'appoggio) e lo restituisce. */
  function detach(id: string): WidgetDef | null {
    if (!doc) return null;
    for (const list of [...doc.pages.map((p) => p.widgets), doc.parked ?? []]) {
      const i = list.findIndex((x) => x.id === id);
      if (i < 0) continue;
      const [w] = list.splice(i, 1);
      if (doc.parked?.length === 0) delete doc.parked;
      return w;
    }
    return null;
  }

  /** Mette il widget nello spazio di appoggio: sparisce dalla dashboard ma resta com'è, pronto da rimettere. */
  function parkWidget(id: string) {
    if (!doc || !page?.widgets.some((w) => w.id === id)) return;
    const w = detach(id)!;
    doc.parked = [...(doc.parked ?? []), w];
    selectedId = id;
  }

  /** Piazza il widget sulla pagina aperta, togliendolo da dove si trova. */
  function placeAt(w: WidgetDef, r: Rect) {
    detach(w.id);
    page!.widgets.push({ ...clone(w), x: r.x, y: r.y, w: r.w, h: r.h });
    selectedId = w.id;
  }

  /** Piazza un widget appoggiato nel primo spazio libero della pagina aperta (stringendolo fino alla misura minima, se serve). */
  function placeNow(id: string) {
    const w = doc?.parked?.find((x) => x.id === id);
    if (!doc || !page || !w) return;
    const min = minFor(w.type, doc.grid, device);
    const sizes: [number, number][] = [[Math.min(w.w, doc.grid.cols), Math.min(w.h, doc.grid.rows)], min];
    for (const [ww, hh] of sizes) {
      const pos = firstFree(doc.grid, page.widgets, ww, hh);
      if (pos) {
        placeAt(w, { ...pos, w: ww, h: hh });
        return;
      }
    }
    say(tr('editor.main.noRoom'));
  }

  /**
   * Si è premuto su un widget dell'appoggio o della galleria. Un clic lo seleziona (quello della galleria
   * finisce prima nell'appoggio, dove si può personalizzare); trascinandolo lo si porta sulla griglia.
   */
  function grab(e: PointerEvent, w: WidgetDef, isNew: boolean) {
    if (!doc || e.button !== 0) return;
    e.preventDefault();
    (document.activeElement as HTMLElement | null)?.blur?.();
    const x0 = e.clientX;
    const y0 = e.clientY;
    let dragging = false;
    const onMove = (ev: PointerEvent) => {
      if (!dragging && Math.hypot(ev.clientX - x0, ev.clientY - y0) < 6) return;
      dragging = true;
      chip = { x: ev.clientX, y: ev.clientY, w };
      stage?.hoverPlace(ev, w);
    };
    const stop = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', onUp);
      window.removeEventListener('pointercancel', onCancel);
      chip = null;
    };
    const onCancel = () => {
      stop();
      stage?.dropPlace();
    };
    const onUp = (ev: PointerEvent) => {
      stop();
      if (!dragging) {
        if (isNew) {
          const fresh = makeWidget(w.type);
          doc!.parked = [...(doc!.parked ?? []), fresh];
          selectedId = fresh.id;
        } else {
          selectedId = w.id;
        }
        return;
      }
      stage?.hoverPlace(ev, w);
      const r = stage?.dropPlace();
      if (!r) return;
      placeAt(isNew ? makeWidget(w.type) : w, r);
    };
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', onUp);
    window.addEventListener('pointercancel', onCancel);
  }

  function removeWidget(id: string) {
    if (!doc) return;
    detach(id);
    if (selectedId === id) selectedId = null;
  }

  function duplicateWidget(id: string) {
    if (!doc || !page) return;
    const src = page.widgets.find((w) => w.id === id) ?? doc.parked?.find((w) => w.id === id);
    if (!src) return;
    const copy: WidgetDef = { ...clone(src), id: newId(doc, src.type) };
    const onPage = page.widgets.includes(src);
    const pos = onPage ? firstFree(doc.grid, page.widgets, src.w, src.h) : null;
    if (pos) {
      copy.x = pos.x;
      copy.y = pos.y;
      page.widgets.push(copy);
    } else {
      // Nessuno spazio libero (o l'originale è già da parte): la copia va nell'appoggio.
      doc.parked = [...(doc.parked ?? []), copy];
      if (onPage) say(tr('editor.main.copyParked'));
    }
    selectedId = copy.id;
  }

  // ---------- pagine ----------

  /**
   * Apre una pagina nell'anteprima. Gli schermi che mostrano questa dashboard la seguono: quello che si
   * modifica è quello che si vede sul dispositivo.
   */
  function showPage(id: string) {
    if (!doc || !docKey) return;
    // Un widget della griglia resta sulla pagina di prima; uno dell'appoggio è di tutte le pagine.
    if (selected && !selectedParked) selectedId = null;
    pageId = id;
    fetch(`${dashboardUrl(docKey)}/page`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ page: id }) }).catch(() => {});
  }

  function newPage() {
    const added = doc && addPage(doc);
    if (added) showPage(added.id);
    else say(tr('editor.main.maxPages', { max: MAX_PAGES }));
  }

  function deletePage() {
    if (!doc || !page) return;
    const at = pageIndex;
    const name = pageName(page, at);
    const parkedNow = removePage(doc, at);
    if (parkedNow < 0) return;
    // Si passa alla pagina che ha preso il suo posto (o all'ultima).
    showPage(doc.pages[Math.min(at, doc.pages.length - 1)].id);
    say(parkedNow === 0 ? tr('editor.main.pageRemoved', { name }) : tr('editor.main.pageRemovedParked', { count: parkedNow, name }));
  }

  /** Il servizio ha cambiato la dashboard aperta (è tornata quella predefinita): l'editor la fa sua. */
  async function replaceFrom(request: Promise<Response>, done: string) {
    const key = docKey;
    if (!key) return;
    flush();
    try {
      const res = await request;
      if (!res.ok) throw new Error();
      const layout = (await res.json()).layout;
      if (key !== docKey) return;
      adopt(layout, key);
      selectedId = null;
      say(done);
    } catch {
      say(tr('editor.main.noAnswer'));
    }
  }

  const resetDashboard = () => replaceFrom(fetch(dashboardUrl(docKey!), { method: 'DELETE', headers: SIGNED }), tr('editor.main.resetDone'));

  /** Un backup ha rimesso le dashboard: quella aperta va ripresa dal servizio (e il dispositivo scelto può non esserci più). */
  async function reload() {
    await refreshDevices();
    docKey = null;
  }

  function nudge(dx: number, dy: number) {
    if (!doc || !selected || selectedParked) return;
    const cand = { x: selected.x + dx, y: selected.y + dy, w: selected.w, h: selected.h };
    if (!fits(doc.grid, page!.widgets, cand, selected.id)) return;
    selected.x = cand.x;
    selected.y = cand.y;
  }

  function onKey(e: KeyboardEvent) {
    // Mentre si scrive in un campo, tasti e scorciatoie restano al campo.
    const t = e.target as HTMLElement | null;
    if (t && (['INPUT', 'SELECT', 'TEXTAREA'].includes(t.tagName) || t.isContentEditable)) return;
    // Con una finestra aperta (impostazioni, abbinamento, modifica di una riga) le scorciatoie del layout non devono agire sotto.
    if (document.querySelector('dialog[open]')) return;
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'd' && selectedId) {
      e.preventDefault();
      duplicateWidget(selectedId);
    } else if (e.key === 'Escape') {
      selectedId = null;
    } else if (e.key.startsWith('Arrow') && selected) {
      e.preventDefault();
      nudge(e.key === 'ArrowLeft' ? -1 : e.key === 'ArrowRight' ? 1 : 0, e.key === 'ArrowUp' ? -1 : e.key === 'ArrowDown' ? 1 : 0);
    }
  }

  /** Chi è abbinato, chi è collegato adesso e con che schermo: cambia da solo, si rinfresca ogni tanto. */
  async function refreshDevices() {
    try {
      const res = await fetch('/api/admin/state', { cache: 'no-store' });
      if (!res.ok) return;
      const state = await res.json();
      displays = state.displays ?? [];
      devices = state.devices ?? [];
      helper = state.helper !== false;
      pressFailure = state.pressFailure ?? null;
      // La prima volta: il dispositivo dell'ultima volta, altrimenti il primo abbinato, altrimenti questo PC.
      const wanted = targetKey ?? localStorage.getItem(REMEMBER) ?? devices[0]?.id ?? LOCAL;
      // Un dispositivo rimosso non ha più una dashboard: si torna a questo PC.
      targetKey = wanted === LOCAL || devices.some((d) => d.id === wanted) ? wanted : LOCAL;
    } catch {
      /* si riprova al giro dopo */
    }
  }

  onMount(() => {
    connect('editor');
    refreshDevices();
    const t = setInterval(refreshDevices, 3000);
    return () => clearInterval(t);
  });
</script>

<svelte:document onkeydown={onKey} />

<div class="editor">
  <header class="bar">
    <div class="brand">SideDeck<span>{tr('editor.main.badge')}</span></div>

    <label class="devsel">
      <span>{tr('editor.main.device')}</span>
      <select class="ui-input" bind:value={targetKey} title={tr('editor.main.deviceHint')}>
        {#each targets as t (t.key)}
          <option value={t.key}>{optionText(t)}</option>
        {/each}
      </select>
    </label>

    <div class="spacer"></div>

    <div class="status" class:bad={saveError !== null}>
      {#if saveError}
        ▲ {saveError}
      {:else if live.status !== 'live'}
        {tr('editor.main.connecting')}
      {:else if saving}
        {tr('editor.main.sending')}
      {:else if target.online}
        <span class="dot"></span> {tr('editor.main.liveOn', { name: target.name })}
      {:else if target.key === LOCAL}
        <span class="dot off"></span> {tr('editor.main.notOpenHere')}
      {:else}
        <span class="dot off"></span> {tr('editor.main.notConnected', { name: target.name })}
      {/if}
    </div>

    <Button icon="gear" onclick={() => (settingsOpen = true)} label={tr('editor.main.settings')} title={tr('editor.main.settingsHint')}>
      <span class="settext">{tr('editor.main.settings')}</span>
    </Button>
  </header>

  <div class="work">
    {#if doc && page}
      <div class="center">
        <PageTabs {doc} index={pageIndex} onshow={showPage} onedit={(id) => { showPage(id); pageOpen = true; }} onadd={newPage} />
        <Stage bind:this={stage} {doc} {page} {device} bind:selectedId bind:overShelf bind:moving bind:zoom onpark={parkWidget} onshow={showPage} />
      </div>
      <Shelf {doc} device={area} screen={device} {zoom} {selectedId} target={overShelf} armed={moving} ongrab={(e, w) => grab(e, w, false)} />
      <Inspector
        {doc}
        device={area}
        screen={device}
        {selected}
        parked={selectedParked}
        pageId={page.id}
        {helper}
        pressNote={pressFailure && pressFailure.owner === docKey && pressFailure.id === selectedId ? pressFailure.error : null}
        bind:selectedId
        ongrabnew={(e, w) => grab(e, w, true)}
        {placeNow}
        {removeWidget}
        {duplicateWidget}
        onsettings={() => (dashboardOpen = true)}
        {samples}
      />
    {:else}
      <div class="loading">{tr('editor.main.connecting')}</div>
    {/if}
  </div>

  {#if chip && doc}
    <div class="ui-carry" style="left:{chip.x}px;top:{chip.y}px">
      <WidgetPreview w={chip.w} grid={doc.grid} device={area} maxW={200} maxH={140} />
    </div>
  {/if}

  {#if notice}
    <div class="toast">{notice}</div>
  {/if}

  {#if pairing}
    <!-- All'abbinamento si arriva dalle Impostazioni: chiusa questa finestra si torna lì. -->
    <PairDialog onclose={() => { pairing = false; settingsOpen = true; }} {say} />
  {/if}

  {#if dashboardOpen && doc}
    <DashboardDialog {doc} screen={area} owner={target} onreset={resetDashboard} onclose={() => (dashboardOpen = false)} {say} />
  {/if}

  {#if pageOpen && doc}
    <PageDialog {doc} index={pageIndex} onremove={() => { pageOpen = false; deletePage(); }} onclose={() => (pageOpen = false)} />
  {/if}

  {#if settingsOpen}
    <SettingsDialog onclose={() => (settingsOpen = false)} onpair={() => { settingsOpen = false; pairing = true; }} onrestored={reload} {say} />
  {/if}
</div>

<style>
  .editor {
    position: absolute;
    inset: 0;
    display: flex;
    flex-direction: column;
    font-size: 14px;
  }
  .bar {
    flex: none;
    display: flex;
    align-items: center;
    gap: 14px;
    height: 56px;
    padding: 0 16px;
    background: #161616;
    border-bottom: 1px solid var(--border);
    overflow: hidden;
  }
  .bar > * {
    flex: none;
  }
  .bar > .devsel {
    flex: 0 1 auto;
  }
  .bar > .status {
    flex: 0 1 auto;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .bar > .spacer {
    flex: 1 1 0;
  }
  @media (max-width: 1100px) {
    .devsel > span,
    .brand span {
      display: none;
    }
  }
  /* Su finestre strette il pulsante delle impostazioni resta solo icona, così lo stato del collegamento si legge intero. */
  @media (max-width: 1240px) {
    .settext {
      display: none;
    }
  }
  @media (max-width: 1300px) {
    .bar {
      gap: 10px;
    }
    /* A cedere spazio è soprattutto il selettore dell'anteprima, non lo stato del collegamento. */
    .bar > .devsel {
      flex-shrink: 12;
      min-width: 200px;
    }
  }
  .brand {
    font-size: 16px;
    font-weight: 650;
    letter-spacing: -0.01em;
    white-space: nowrap;
  }
  .brand span {
    margin-left: 8px;
    padding: 2px 8px;
    border-radius: 999px;
    background: #262626;
    color: var(--ink-2);
    font-size: 12px;
    font-weight: 500;
    letter-spacing: 0;
  }
  .devsel {
    display: flex;
    align-items: center;
    gap: 8px;
    color: var(--ink-2);
    font-size: 13px;
    min-width: 0;
  }
  /* Il selettore dell'anteprima è il campo comune dell'editor, solo meno largo. */
  select {
    max-width: 320px;
    font-size: 13px;
  }
  .status {
    display: flex;
    align-items: center;
    gap: 7px;
    color: var(--ink-2);
    font-size: 13px;
    white-space: nowrap;
  }
  .status.bad {
    color: var(--ink);
  }
  .dot {
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: #0aac23;
  }
  .dot.off {
    background: var(--ink-2);
    opacity: 0.5;
  }
  .work {
    flex: 1;
    min-height: 0;
    display: flex;
  }
  /* Al centro: le schede delle pagine e, sotto, l'anteprima di quella aperta. */
  .center {
    flex: 1;
    min-width: 0;
    min-height: 0;
    display: flex;
    flex-direction: column;
  }
  .loading {
    flex: 1;
    display: grid;
    place-items: center;
    color: var(--ink-2);
  }
  .toast {
    position: absolute;
    left: 50%;
    bottom: 26px;
    transform: translateX(-50%);
    max-width: 70vw;
    padding: 12px 18px;
    border-radius: 12px;
    background: #2a2a2a;
    border: 1px solid var(--border);
    box-shadow: 0 10px 30px rgba(0, 0, 0, 0.5);
    font-size: 14px;
  }
</style>
