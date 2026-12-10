<script lang="ts">
  import { onMount } from 'svelte';
  import qrcode from 'qrcode-generator';
  import DeviceList, { type Device } from './DeviceList.svelte';
  import Button from './ui/Button.svelte';
  import Dialog from './ui/Dialog.svelte';
  import Glyph from './ui/Glyph.svelte';
  import Section from './ui/Section.svelte';

  let { onclose, say }: { onclose: () => void; say: (text: string) => void } = $props();

  type Offer = { code: string; token: string; expiresIn: number };
  type State = { lan: boolean; port: number; addresses: string[]; offer: Offer | null; devices: Device[] };

  let st = $state.raw<State | null>(null);
  let failed = $state(false);
  /** Il primo codice è stato chiesto: prima di allora non c'è niente di sensato da mostrare. */
  let ready = $state(false);
  /** Quando scade l'invito, sull'orologio di questa pagina. */
  let expiresAt = $state(0);
  let now = $state(Date.now());
  let address = $state('');
  /** Il dispositivo appena entrato con il codice che si stava mostrando. */
  let joined = $state<string | null>(null);

  let known = new Set<string>();
  let closed = false;

  const offer = $derived(st?.offer ?? null);
  const left = $derived(offer ? Math.max(0, Math.round((expiresAt - now) / 1000)) : 0);
  const clock = $derived(`${Math.floor(left / 60)}:${String(left % 60).padStart(2, '0')}`);
  const base = $derived(st && address ? `http://${address}:${st.port}` : '');
  const link = $derived(offer && base ? `${base}/#pair=${offer.token}` : '');

  // Il QR: moduli scuri come un unico tracciato, con il margine bianco che i lettori si aspettano.
  const qr = $derived.by(() => {
    if (!link) return null;
    const code = qrcode(0, 'M');
    code.addData(link);
    code.make();
    const n = code.getModuleCount();
    let d = '';
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) if (code.isDark(r, c)) d += `M${c + 4} ${r + 4}h1v1h-1z`;
    return { size: n + 8, d };
  });

  function take(next: State) {
    const had = st?.offer ?? null;
    if (had && !next.offer) {
      // L'invito è sparito: o qualcuno l'ha usato (c'è un dispositivo nuovo), o è scaduto.
      const fresh = next.devices.find((d) => !known.has(d.id));
      if (fresh) joined = fresh.name;
    }
    for (const d of next.devices) known.add(d.id);
    if (next.offer && next.offer.code !== had?.code) expiresAt = Date.now() + next.offer.expiresIn * 1000;
    if (!next.addresses.includes(address)) address = next.addresses[0] ?? '';
    st = next;
    failed = false;
  }

  async function call(method: 'GET' | 'POST'): Promise<boolean> {
    try {
      const res = await fetch('/api/admin/pairing', { method, cache: 'no-store' });
      if (!res.ok) throw new Error();
      take(await res.json());
      return true;
    } catch {
      failed = true;
      return false;
    }
  }

  function newCode() {
    joined = null;
    call('POST');
  }

  function close() {
    if (closed) return;
    closed = true;
    // Un codice lasciato in giro resterebbe valido fino alla scadenza: chiudendo lo si ritira.
    if (st?.offer) fetch('/api/admin/pairing', { method: 'DELETE', keepalive: true }).catch(() => {});
    onclose();
  }

  onMount(() => {
    (async () => {
      // Prima l'elenco (per sapere chi c'era già), poi il codice nuovo.
      await call('GET');
      await call('POST');
      ready = true;
    })();
    const poll = setInterval(() => ready && call('GET'), 1500);
    const tick = setInterval(() => (now = Date.now()), 500);
    return () => {
      clearInterval(poll);
      clearInterval(tick);
      close();
    };
  });
</script>

<Dialog title="Abbina un dispositivo" onclose={close} width={760} footer={false}>
  {#if !st || !ready}
    <div class="wait">{failed ? 'Il servizio non risponde.' : 'Preparo il codice…'}</div>
  {:else}
    <div class="stack">
      {#if !st.lan}
        <div class="ui-alert warn">
          ▲ La rete locale è chiusa: chiudi questa finestra e accendi <b>Accesso dalla rete locale</b> nelle Impostazioni, altrimenti
          tablet e telefoni non raggiungono questo PC.
        </div>
      {:else if !st.addresses.length}
        <div class="ui-alert warn">▲ Questo PC non risulta collegato a una rete locale.</div>
      {/if}

      <div class="offer">
        {#if joined}
          <div class="done">
            <Glyph name="done" size={44} stroke={2.2} />
            <div class="big">«{joined}» è abbinato</div>
            <p>Da adesso entra da solo, senza codice.</p>
            <Button onclick={newCode}>Abbina un altro dispositivo</Button>
          </div>
        {:else if offer && left > 0}
          <div class="qr" aria-hidden={!qr}>
            {#if qr}
              <svg viewBox="0 0 {qr.size} {qr.size}" shape-rendering="crispEdges" role="img" aria-label="Codice QR per abbinare un dispositivo">
                <rect width={qr.size} height={qr.size} fill="#fff" />
                <path d={qr.d} fill="#000" />
              </svg>
            {/if}
          </div>
          <div class="how">
            <div class="step"><span class="n">1</span><span>Inquadra il QR con la fotocamera del telefono o del tablet: si abbina da solo.</span></div>
            <div class="step">
              <span class="n">2</span>
              <span>
                Oppure sul dispositivo apri
                {#if st.addresses.length > 1}
                  <select class="ui-input small" bind:value={address} aria-label="Indirizzo di questo PC">
                    {#each st.addresses as a (a)}
                      <option value={a}>http://{a}:{st.port}</option>
                    {/each}
                  </select>
                {:else}
                  <b class="url">{base || '—'}</b>
                {/if}
                e scrivi questo codice:
              </span>
            </div>
            <div class="code" aria-label="Codice di abbinamento {offer.code.split('').join(' ')}">
              <span>{offer.code.slice(0, 3)}</span><span>{offer.code.slice(3)}</span>
            </div>
            <div class="life" class:soon={left <= 30}>Vale una volta sola · scade tra <b>{clock}</b></div>
          </div>
        {:else}
          <div class="done muted">
            <div class="big">Codice scaduto</div>
            <p>Un codice dura cinque minuti e vale per un solo dispositivo.</p>
            <Button variant="primary" onclick={newCode}>Nuovo codice</Button>
          </div>
        {/if}
      </div>
    </div>

    <Section title="Dispositivi abbinati">
      <DeviceList devices={st.devices} onstate={take} {say} />
    </Section>
  {/if}
</Dialog>

<style>
  p {
    margin: 0;
  }
  .wait {
    padding: 60px 0;
    color: var(--ink-2);
    text-align: center;
  }
  .stack {
    display: flex;
    flex-direction: column;
    gap: 14px;
    padding-bottom: 16px;
  }
  .offer {
    display: flex;
    align-items: center;
    gap: 26px;
    min-height: 252px;
    padding: 20px;
    border-radius: 16px;
    background: #111;
    border: 1px solid var(--border);
  }
  .qr {
    flex: none;
    width: 212px;
    height: 212px;
    border-radius: 12px;
    overflow: hidden;
    background: #fff;
  }
  .qr svg {
    display: block;
    width: 100%;
    height: 100%;
  }
  .how {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
    gap: 12px;
  }
  .step {
    display: flex;
    gap: 10px;
    color: var(--ink-2);
    font-size: 14px;
    line-height: 1.5;
  }
  .step .n {
    flex: none;
    display: grid;
    place-items: center;
    width: 22px;
    height: 22px;
    border-radius: 50%;
    background: #2a2a2a;
    color: var(--ink);
    font-size: 12px;
    font-weight: 600;
  }
  .url {
    color: var(--ink);
    font-weight: 600;
    white-space: nowrap;
  }
  .code {
    display: flex;
    gap: 0.35em;
    margin-left: 32px;
    font-size: 46px;
    font-weight: 650;
    font-variant-numeric: tabular-nums;
    letter-spacing: 0.08em;
    line-height: 1.1;
  }
  .life {
    margin-left: 32px;
    color: var(--ink-2);
    font-size: 13px;
    font-variant-numeric: tabular-nums;
  }
  .life b {
    color: var(--ink);
    font-weight: 600;
  }
  .life.soon b {
    color: var(--warning);
  }
  .done {
    flex: 1;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 10px;
    color: #3fb950;
    text-align: center;
  }
  .done.muted {
    color: var(--ink-2);
  }
  .done .big {
    color: var(--ink);
    font-size: 20px;
    font-weight: 650;
  }
  .done p {
    margin-bottom: 8px;
    color: var(--ink-2);
    font-size: 14px;
  }
  @media (max-width: 640px) {
    .offer {
      flex-direction: column;
    }
    .code,
    .life {
      margin-left: 0;
    }
  }
</style>
