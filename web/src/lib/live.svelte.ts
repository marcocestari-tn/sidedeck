// Collegamento al servizio sul PC: catalogo sensori, ultimo campione e storico.

import type { Layout, WidgetDef } from './layout';
import { follow, tr } from './i18n';

export type SensorInfo = { id: string; name: string; hw: string; type: string };
export type Motion = 'auto' | 'on' | 'off';
/** 'unpaired': il PC risponde, ma questo dispositivo non è ancora abbinato (serve il codice mostrato dall'editor). */
export type Status = 'connecting' | 'starting' | 'live' | 'offline' | 'error' | 'unpaired';
/** Perché un tocco non ha avuto effetto sul PC. */
export type Refusal = 'offline' | 'helper' | 'failed';
/** Come lo si dice, in due parole, sul widget toccato. */
export const REFUSAL: Record<Refusal, string> = { offline: tr('refusal.offline'), helper: tr('refusal.helper'), failed: tr('common.failed') };

/** Cosa sta suonando il riproduttore del PC (Spotify), per il widget «Spotify». I tempi sono in secondi. */
export type Player = {
  title: string;
  artist: string;
  album: string;
  playing: boolean;
  /** Il riproduttore si dichiara in riproduzione ma il brano non avanza (a fine coda, o se non riesce a partire). */
  still: boolean;
  /** Il punto del brano nel momento in cui il PC lo ha detto: quello di adesso lo dà positionOf. */
  position: number;
  /** Zero se il riproduttore non la dice. */
  duration: number;
  shuffle: boolean;
  repeat: 'none' | 'track' | 'list';
  /** Cosa il riproduttore permette in questo momento. */
  can: { seek: boolean; next: boolean; previous: boolean; shuffle: boolean; repeat: boolean };
  /** Identificativo della copertina (vedi coverUrl), se c'è. */
  cover: string | null;
};
/** Quello che il widget «Spotify» può chiedere al riproduttore (stessi nomi di SideDeck.Shared/PlayerCommand.cs). */
export type PlayerAsk = 'toggle' | 'next' | 'previous' | 'shuffle' | 'repeat' | 'seek' | 'open';
/** Quello che il widget «Volume» può chiedere al PC (stessi nomi di SideDeck.Shared/VolumeCommand.cs). */
export type VolumeAsk = 'volUp' | 'volDown' | 'mute' | 'micMute' | 'set';
/** Cosa può chiedere il widget «Cambio pagina»: gli stessi nomi di PagerCommand.cs sul PC. */
export type PagerAsk = 'next' | 'prev';

class Live {
  status = $state<Status>('connecting');
  error = $state<string | null>(null);
  sensors = $state.raw<SensorInfo[]>([]);
  values = $state.raw<(number | null)[]>([]);
  /** Aumenta a ogni campione: i grafici lo leggono per sapere quando ridisegnare. */
  tick = $state(0);
  /** Quanti campioni di storico tiene il servizio per ogni sensore: il massimo che un grafico può mostrare. */
  historyLength = $state(300);
  /** Ogni quanti millisecondi arriva un campione. */
  intervalMs = $state(1000);
  driverFull = $state(true);
  netPrimary = $state<string | null>(null);
  /** Il programma di cui il servizio sta contando i fotogrammi (i sensori FPS), o null se non c'è un gioco in esecuzione. */
  game = $state<string | null>(null);
  /** Layout in uso, mandato dal servizio all'avvio e a ogni modifica fatta dall'editor. */
  layout = $state.raw<Layout | null>(null);
  /**
   * Per l'editor: l'ultima dashboard cambiata sul servizio. Di chi è (null: tutte) e quale editor l'ha cambiata
   * (null: nessuno, è arrivata da fuori). Ogni avviso è un oggetto nuovo.
   */
  edited = $state.raw<{ owner: string | null; by: string | null } | null>(null);
  /** La pagina (identificativo) che l'editor chiede di mostrare; chi la mostra la rimette a null. */
  goto = $state<string | null>(null);
  /** Il PC chiede di sfogliare: una pagina avanti (1) o indietro (-1) da quella che si guarda. Lo raccoglie Pages. */
  turn = $state<{ step: number } | null>(null);
  /** Un pulsante appena toccato che non ha funzionato, e perché: resta qui qualche secondo, il tempo di dirlo. */
  refused = $state<{ id: string; why: Refusal } | null>(null);
  /** Cosa sta suonando il riproduttore del PC; null se è chiuso o non ha niente da suonare. */
  player = $state.raw<Player | null>(null);
  /**
   * Gli stati del PC che i tasti seguono (audio muto, microfono muto), per nome: vero, falso, oppure non si sa.
   * Cambiano solo quando lo dice il PC, mai al tocco: servono proprio a vedere se il tocco ha avuto effetto.
   */
  states = $state.raw<Record<string, boolean | null | undefined>>({});
  /** Il volume del PC, da 0 a 100, per il widget «Volume»; null se non si sa. Anche questo lo dice solo il PC. */
  volume = $state<number | null>(null);
  /** Animazioni dei widget, scelte sul PC per questo dispositivo: 'auto' lascia decidere alla pagina. */
  motion = $state<Motion>('auto');
  /** A PC spento mostrare l'orologio al posto dei widget fermi (impostazione generale, scelta sul PC). */
  idleScreen = $state(true);
}

export const live = new Live();

// Lo storico non è reattivo: è grande e cambia ogni secondo. I grafici ridisegnano su live.tick.
const history = new Map<number, number[]>();
/** I sensori di cui si tiene lo storico, ognuno con quanti campioni servono al grafico più lungo che lo mostra. */
const tracked = new Map<number, number>();
const EMPTY: number[] = [];

let ws: WebSocket | null = null;
let everConnected = false;
let lastMessageAt = 0;
let started = false;
let role: 'display' | 'editor' = 'display';

function deviceKind(): string {
  const ua = navigator.userAgent;
  if (/iPad/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1)) return 'iPad';
  if (/iPhone/.test(ua)) return 'iPhone';
  if (/Android/.test(ua)) return 'Android';
  if (/Windows/.test(ua)) return 'Windows';
  if (/Macintosh/.test(ua)) return 'Mac';
  return 'Altro';
}

/** Dice al servizio cos'è questa pagina e quanto è grande: l'editor usa queste misure per l'anteprima. */
function sendDevice() {
  if (ws && ws.readyState === WebSocket.OPEN) {
    ws.send(
      JSON.stringify({
        type: 'device',
        role,
        w: window.innerWidth,
        h: window.innerHeight,
        dpr: window.devicePixelRatio || 1,
        kind: deviceKind(),
      }),
    );
  }
}

/** Quanti campioni sono arrivati da quando la pagina è aperta: il numero d'ordine dell'ultimo. */
let samples = 0;
export const sampleCount = () => samples;

/** Quanti campioni fanno quei minuti, entro lo storico che il servizio tiene. */
export function samplesFor(minutes: number): number {
  return Math.max(2, Math.min(live.historyLength, Math.round((minutes * 60000) / live.intervalMs)));
}

/** I minuti di storico che il servizio tiene: più di così un grafico non può mostrare. */
export const maxMinutes = () => Math.max(1, Math.floor((live.historyLength * live.intervalMs) / 60000));

/**
 * Chiede al servizio lo storico di un sensore (gli ultimi `samples` campioni) e da lì in poi lo tiene aggiornato.
 * Se un grafico ne vuole più di quanti se ne stanno tenendo, si richiede: altrimenti si riempirebbe col tempo.
 */
export function track(idx: number, samples: number) {
  if (idx < 0 || (tracked.get(idx) ?? 0) >= samples) return;
  tracked.set(idx, samples);
  if (!history.has(idx)) history.set(idx, []);
  requestHistory([idx], samples);
}

export function series(idx: number): number[] {
  return history.get(idx) ?? EMPTY;
}

/**
 * Questa pagina è una dashboard, non l'editor. Nell'editor i tasti restano come sono stati configurati: lì si
 * sceglie il loro aspetto, e uno stato del PC (il microfono tenuto muto) non deve coprirlo.
 */
export const onDisplay = () => role === 'display';

let refusedTimer: ReturnType<typeof setTimeout> | undefined;

/** La vibrazione al tocco, se la dashboard la chiede e il dispositivo la sa fare: altrimenti non succede niente. */
function buzz(pattern: number | number[]) {
  if (!live.layout?.haptics) return;
  try {
    navigator.vibrate?.(pattern);
  } catch {
    // Un browser che non la permette in questo momento: il tasto funziona lo stesso.
  }
}

function refuse(id: string, why: Refusal) {
  buzz([35, 70, 35]);
  live.refused = { id, why };
  clearTimeout(refusedTimer);
  refusedTimer = setTimeout(() => (live.refused = null), 2500);
}

/**
 * Un pulsante è stato toccato. Cambiare pagina lo fa questa pagina da sola; per il resto si dice al PC soltanto
 * quale pulsante è stato premuto: cosa fa lo sa il PC, e se non ci riesce risponde. Nell'editor i pulsanti si
 * guardano e basta. Restituisce true se il tocco è stato raccolto.
 */
export function act(w: WidgetDef): boolean {
  if (role !== 'display' || !w.action) return false;
  if (w.action.kind === 'page') live.goto = w.action.page;
  else if (ws && ws.readyState === WebSocket.OPEN) ws.send(JSON.stringify({ type: 'press', id: w.id }));
  else {
    refuse(w.id, 'offline');
    return true;
  }
  buzz(14);
  return true;
}

/** Quando è arrivato (o è stato previsto) lo stato del riproduttore, sull'orologio di questa pagina. */
let playerAt = 0;

function setPlayer(player: Player | null) {
  live.player = player;
  playerAt = performance.now();
}

/** A che punto è il brano adesso, in secondi: mentre suona avanza da solo tra un messaggio del PC e l'altro. */
export function positionOf(player: Player): number {
  const at = player.position + (player.playing && !player.still ? (performance.now() - playerAt) / 1000 : 0);
  return player.duration > 0 ? Math.min(at, player.duration) : at;
}

/** L'indirizzo della copertina del brano in corso. */
export const coverUrl = (id: string) => `/api/player/cover/${id}`;

/**
 * Il widget «Spotify» chiede qualcosa al riproduttore. Come per i pulsanti: al PC si dice solo quale widget e
 * quale comando (per lo spostamento, il punto del brano), e nell'editor non succede niente. Pausa e spostamento
 * si vedono subito, senza aspettare che il PC li confermi: se non riescono, il PC ridice com'è davvero.
 * Restituisce true se il tocco è stato raccolto.
 */
export function ask(w: WidgetDef, command: PlayerAsk, position?: number): boolean {
  if (role !== 'display') return false;
  if (!ws || ws.readyState !== WebSocket.OPEN) {
    refuse(w.id, 'offline');
    return true;
  }
  ws.send(JSON.stringify({ type: 'player', id: w.id, command, position }));
  const now = live.player;
  if (now && command === 'toggle') setPlayer({ ...now, position: positionOf(now), playing: !now.playing });
  else if (now && command === 'seek' && position !== undefined) setPlayer({ ...now, position });
  buzz(14);
  return true;
}

/** Stati e volume del PC, come arrivano all'inizio del collegamento e a ogni cambio. */
function setStates(msg: any) {
  live.states = msg?.states ?? {};
  live.volume = typeof msg?.volume === 'number' ? msg.volume : null;
}

/**
 * Il widget «Volume» chiede qualcosa all'audio del PC: al PC si dice solo quale widget e quale comando (per «set»,
 * il livello da 0 a 100), e nell'editor non succede niente. Qui non si anticipa niente: muto, microfono e volume
 * cambiano sulla pagina quando lo dice il PC. Restituisce true se il tocco è stato raccolto.
 */
export function tune(w: WidgetDef, command: VolumeAsk, level?: number): boolean {
  if (role !== 'display') return false;
  if (!ws || ws.readyState !== WebSocket.OPEN) {
    // Trascinando la barra ne arrivano molti di fila: lo si dice una volta sola.
    if (command !== 'set' || live.refused?.id !== w.id) refuse(w.id, 'offline');
    return true;
  }
  ws.send(JSON.stringify({ type: 'volume', id: w.id, command, level }));
  if (command !== 'set') buzz(14);
  return true;
}

/**
 * Il widget «Cambio pagina» chiede di sfogliare la dashboard di un altro dispositivo: al PC si dice solo quale
 * widget e in che verso; quale dispositivo sia lo sa il PC. Nell'editor non succede niente. Restituisce true se
 * il tocco è stato raccolto.
 */
export function flip(w: WidgetDef, command: PagerAsk): boolean {
  if (role !== 'display') return false;
  if (!ws || ws.readyState !== WebSocket.OPEN) {
    refuse(w.id, 'offline');
    return true;
  }
  ws.send(JSON.stringify({ type: 'pager', id: w.id, command }));
  buzz(14);
  return true;
}

/** Quanti sensori il servizio accetta in una richiesta di storico. */
const HISTORY_BATCH = 64;

function requestHistory(idx: number[], n: number) {
  if (!ws || ws.readyState !== WebSocket.OPEN) return;
  for (let i = 0; i < idx.length; i += HISTORY_BATCH) {
    ws.send(JSON.stringify({ type: 'history', idx: idx.slice(i, i + HISTORY_BATCH), n }));
  }
}

/** Impostazioni decise sul PC: arrivano con /api/session a ogni collegamento e, a collegamento aperto, a ogni cambio. */
function applySettings(s: any) {
  if (!s || typeof s !== 'object') return;
  live.motion = s.motion === 'on' || s.motion === 'off' ? s.motion : 'auto';
  live.idleScreen = s.idleScreen !== false;
  follow(s.language);
}

function handle(msg: any) {
  lastMessageAt = Date.now();
  if (msg.type === 'settings') {
    applySettings(msg.settings);
    return;
  }
  if (msg.type === 'hello') {
    // Il servizio è stato aggiornato mentre questa pagina era aperta: si ricarica per prendere il codice nuovo,
    // che può leggere il layout in un formato diverso.
    if (typeof msg.build === 'string' && msg.build) {
      if (build && build !== msg.build) {
        location.reload();
        return;
      }
      build = msg.build;
    }
    live.sensors = msg.sensors ?? [];
    live.values = msg.v ?? [];
    live.historyLength = msg.historyLength ?? 300;
    live.intervalMs = msg.intervalMs ?? 1000;
    live.driverFull = msg.driver?.full ?? true;
    live.netPrimary = msg.net?.primary ?? null;
    live.error = msg.error ?? null;
    if (msg.layout) live.layout = msg.layout;
    setPlayer(msg.player ?? null);
    setStates(msg);
    live.status = msg.state === 'running' ? 'live' : msg.state === 'error' ? 'error' : 'starting';
    for (const idx of tracked.keys()) history.set(idx, []);
    // Una richiesta per ogni lunghezza: a ogni sensore i campioni che servono a lui.
    if (msg.state === 'running') for (const n of new Set(tracked.values())) requestHistory([...tracked].filter(([, need]) => need === n).map(([idx]) => idx), n);
  } else if (msg.type === 'sample') {
    const v: (number | null)[] = msg.v;
    live.values = v;
    live.game = msg.game ?? null;
    samples++;
    for (const [idx, need] of tracked) {
      const arr = history.get(idx)!;
      arr.push(v[idx] ?? NaN);
      if (arr.length > need) arr.splice(0, arr.length - need);
    }
    live.tick++;
  } else if (msg.type === 'layout') {
    live.layout = msg.layout;
  } else if (msg.type === 'dashboard') {
    live.edited = { owner: typeof msg.owner === 'string' ? msg.owner : null, by: typeof msg.by === 'string' ? msg.by : null };
  } else if (msg.type === 'player') {
    setPlayer(msg.player ?? null);
  } else if (msg.type === 'states') {
    setStates(msg);
  } else if (msg.type === 'page') {
    if (msg.step === 1 || msg.step === -1) live.turn = { step: msg.step };
    else live.goto = typeof msg.page === 'string' ? msg.page : null;
  } else if (msg.type === 'pressed') {
    if (typeof msg.id !== 'string') return;
    if (!msg.ok) refuse(msg.id, msg.reason === 'helper' ? 'helper' : 'failed');
    else if (live.refused?.id === msg.id) live.refused = null;
  } else if (msg.type === 'history') {
    for (const [key, arr] of Object.entries(msg.series as Record<string, (number | null)[]>)) {
      history.set(Number(key), arr.map((x) => x ?? NaN));
    }
    live.tick++;
  }
}

/** Impronta delle pagine con cui questa è nata (la manda il servizio a ogni collegamento). */
let build = '';

function open() {
  const proto = location.protocol === 'https:' ? 'wss' : 'ws';
  const socket = new WebSocket(`${proto}://${location.host}/ws`);
  ws = socket;
  socket.onopen = () => {
    everConnected = true;
    lastMessageAt = Date.now();
    sendDevice();
  };
  socket.onmessage = (e) => {
    try {
      handle(JSON.parse(e.data));
    } catch (err) {
      console.error('Messaggio non valido', err);
    }
  };
  socket.onclose = () => {
    if (ws === socket) ws = null;
    live.status = everConnected ? 'offline' : 'connecting';
    // Senza il PC non si sa più cosa suona, né se è muto, né a che volume è.
    setPlayer(null);
    setStates(null);
    // Si ripassa dal controllo dell'abbinamento: se nel frattempo il dispositivo è stato rimosso dal PC,
    // invece di riprovare all'infinito compare la richiesta del codice.
    setTimeout(begin, 2000);
  };
  socket.onerror = () => socket.close();
}

// ---------- abbinamento ----------

/** Segreto arrivato con il QR (http://pc:porta/#pair=...): si usa una volta e sparisce subito dalla barra dell'indirizzo. */
let qrSecret: string | null = null;

function takeQrSecret(): boolean {
  const found = /(?:^#|&)pair=([\w-]+)/.exec(location.hash);
  if (!found) return false;
  qrSecret = found[1];
  // "history" in questo file è lo storico dei sensori: quello del browser va chiamato per esteso.
  window.history.replaceState(null, '', location.pathname + location.search);
  return true;
}

/** true = si può entrare, false = serve il codice, null = il PC non risponde. */
async function sessionOk(): Promise<boolean | null> {
  try {
    const res = await fetch('/api/session', { cache: 'no-store' });
    if (!res.ok) return null;
    const body = await res.json();
    follow(body.language);
    applySettings(body.settings);
    return body.paired === true;
  } catch {
    return null;
  }
}

function deviceName(): string {
  const kind = deviceKind();
  return kind === 'Android' ? tr('lib.live.deviceAndroid') : kind === 'Altro' ? tr('lib.live.device') : kind;
}

/** Consegna al PC il codice scritto a mano (o il segreto del QR). Se va bene, parte il collegamento. */
export async function pair(secret: string): Promise<string | null> {
  try {
    const res = await fetch('/api/pair', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ secret, name: deviceName() }),
    });
    const body = await res.json().catch(() => ({}));
    if (!res.ok) return body.error ?? tr('lib.live.pairRefused');
  } catch {
    return tr('lib.live.pairNoAnswer');
  }
  live.status = 'connecting';
  open();
  return null;
}

async function begin() {
  const ok = await sessionOk();
  if (ok === false) {
    const secret = qrSecret;
    qrSecret = null;
    // Arrivati dal QR: l'abbinamento si fa da solo. Se il QR è scaduto si ricade sul codice a mano.
    if (secret && (await pair(secret)) === null) return;
    live.status = 'unpaired';
    return;
  }
  // Abbinato, oppure PC che non risponde: in entrambi i casi si prova il collegamento (e si riprova finché torna).
  open();
}

export function connect(as: 'display' | 'editor' = 'display') {
  if (started) return;
  started = true;
  role = as;
  takeQrSecret();
  begin();
  // Pagina già aperta sulla richiesta del codice e QR inquadrato dopo: cambia solo il pezzo dopo il #, senza ricaricare.
  window.addEventListener('hashchange', () => {
    if (takeQrSecret() && live.status === 'unpaired') begin();
  });
  // Schermo intero e rotazione cambiano le misure: il servizio va tenuto aggiornato.
  let resizeTimer: ReturnType<typeof setTimeout> | undefined;
  window.addEventListener('resize', () => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(sendDevice, 300);
  });
  // Se il PC sparisce senza chiudere il collegamento (sospensione, cavo), ce ne accorgiamo da qui.
  setInterval(() => {
    if (ws && ws.readyState === WebSocket.OPEN && Date.now() - lastMessageAt > 6000) ws.close();
  }, 2000);
}
