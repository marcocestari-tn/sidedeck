<script lang="ts">
  import { onMount, tick } from 'svelte';
  import DeviceList, { type Device } from './DeviceList.svelte';
  import Button from './ui/Button.svelte';
  import Dialog from './ui/Dialog.svelte';
  import Facts from './ui/Facts.svelte';
  import Glyph, { type GlyphName } from './ui/Glyph.svelte';
  import Section from './ui/Section.svelte';
  import Setting from './ui/Setting.svelte';
  import Switch from './ui/Switch.svelte';

  let {
    onclose,
    onpair,
    onrestored,
    say,
  }: {
    onclose: () => void;
    /** Passa alla finestra con codice e QR. */
    onpair: () => void;
    /** Un backup ha rimesso le dashboard: l'editor deve riprendere dal servizio quella aperta. */
    onrestored: () => void;
    say: (text: string) => void;
  } = $props();

  type Prefs = { idleScreen: boolean };
  type Service = {
    lan: boolean;
    canChangeLan: boolean;
    port: number;
    addresses: string[];
    sensors: 'starting' | 'running' | 'error';
    fullSensors: boolean;
    elevated: boolean;
    clients: number;
  };
  type Tab = 'devices' | 'screen' | 'backup' | 'service';
  /** Il formato dei backup che questa versione sa ripristinare: una dashboard per dispositivo. */
  const BACKUP_FORMAT = 2;
  /** Un file di backup scelto e già letto: cosa contiene, detto prima di applicarlo. */
  type Chosen = {
    file: string;
    doc: unknown;
    created: string | null;
    /** Riga per riga: la parte, cosa c'è nel file, e se manca (allora quella parte resta com'è). */
    parts: { what: string; text: string; missing: boolean }[];
    /** Dispositivi abbinati adesso che nel backup non ci sono: dopo il ripristino restano fuori. */
    dropped: string[];
  };

  const TABS: { key: Tab; label: string; icon: GlyphName }[] = [
    { key: 'devices', label: 'Dispositivi', icon: 'wifi' },
    { key: 'screen', label: 'Schermo', icon: 'screen' },
    { key: 'backup', label: 'Backup', icon: 'download' },
    { key: 'service', label: 'Servizio', icon: 'pulse' },
  ];

  let tab = $state<Tab>('devices');
  let devices = $state.raw<Device[] | null>(null);
  let prefs = $state.raw<Prefs | null>(null);
  let svc = $state.raw<Service | null>(null);
  let misses = $state(0);
  let busy = $state(false);
  let lanBusy = $state(false);
  let lanError = $state<string | null>(null);
  let copied = $state<string | null>(null);
  let picker = $state<HTMLInputElement>();
  let found = $state<HTMLDivElement>();
  let chosen = $state.raw<Chosen | null>(null);
  let backupBusy = $state(false);
  let backupError = $state<string | null>(null);

  const urls = $derived(svc ? svc.addresses.map((a) => `http://${a}:${svc!.port}`) : []);
  const sensorsText = $derived(
    !svc
      ? '—'
      : svc.sensors === 'starting'
        ? 'In avvio…'
        : svc.sensors === 'error'
          ? 'Errore di lettura'
          : svc.fullSensors
            ? 'Tutti disponibili'
            : 'Limitati',
  );
  const sensorsHint = $derived(
    !svc || svc.sensors !== 'running' || svc.fullSensors
      ? null
      : !svc.elevated
        ? 'Il servizio non gira come amministratore: mancano temperature e potenza del processore e i sensori della scheda madre.'
        : 'Il driver PawnIO non è installato: mancano temperature e potenza del processore e i sensori della scheda madre.',
  );

  const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

  async function readService(): Promise<boolean> {
    try {
      const res = await fetch('/api/admin/state', { cache: 'no-store' });
      if (!res.ok) throw new Error();
      svc = await res.json();
      misses = 0;
      return true;
    } catch {
      misses++;
      return false;
    }
  }

  async function readDevices() {
    try {
      const res = await fetch('/api/admin/pairing', { cache: 'no-store' });
      if (res.ok) devices = (await res.json()).devices;
    } catch {
      /* ci riprova il prossimo giro */
    }
  }

  async function readPrefs() {
    try {
      const res = await fetch('/api/admin/settings', { cache: 'no-store' });
      if (res.ok) prefs = await res.json();
    } catch {
      /* ci riprova il prossimo giro */
    }
  }

  async function setPrefs(change: Partial<Prefs>) {
    if (busy) return;
    busy = true;
    try {
      const res = await fetch('/api/admin/settings', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(change),
      });
      if (!res.ok) throw new Error();
      prefs = await res.json();
    } catch {
      say('Modifica non riuscita: il servizio non ha risposto.');
    }
    busy = false;
  }

  /** Apre o chiude l'accesso dalla rete locale: il servizio mette o toglie la regola nel firewall di Windows. */
  async function setLan(enabled: boolean) {
    if (lanBusy || !svc) return;
    lanBusy = true;
    lanError = null;
    try {
      const res = await fetch('/api/admin/lan', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ enabled }),
      });
      const body = await res.json();
      if (res.ok) svc = body;
      else lanError = body.error ?? 'Modifica non riuscita.';
    } catch {
      lanError = 'Il servizio non ha risposto.';
    }
    // Dopo il cambio il servizio riapre l'ascolto e per qualche secondo non risponde: si aspetta che torni.
    const until = Date.now() + 15000;
    await sleep(800);
    while (Date.now() < until && !(await readService())) await sleep(500);
    misses = 0;
    lanBusy = false;
    if (!lanError && svc) say(svc.lan ? 'Rete locale aperta: i dispositivi abbinati possono collegarsi.' : 'Rete locale chiusa: la dashboard si vede solo da questo PC.');
    readDevices();
  }

  async function copy(text: string) {
    try {
      await navigator.clipboard.writeText(text);
      copied = text;
      setTimeout(() => (copied = null), 1600);
    } catch {
      /* appunti non disponibili: l'indirizzo resta selezionabile a mano */
    }
  }

  /** Salva il backup dove si vuole: con la finestra "Salva con nome" dove il browser la offre, altrimenti nei download. */
  async function saveBackup() {
    if (backupBusy) return;
    backupBusy = true;
    backupError = null;
    try {
      const res = await fetch('/api/admin/backup', { cache: 'no-store' });
      if (!res.ok) throw new Error();
      const text = await res.text();
      const d = new Date();
      const two = (n: number) => String(n).padStart(2, '0');
      const name = `SideDeck-backup-${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}.sidedeck`;
      const saveAs = (window as any).showSaveFilePicker as ((o: object) => Promise<any>) | undefined;
      let saved = false;
      if (saveAs) {
        try {
          const handle = await saveAs({ suggestedName: name, types: [{ description: 'Backup di SideDeck', accept: { 'application/x-sidedeck': ['.sidedeck'] } }] });
          const out = await handle.createWritable();
          await out.write(text);
          await out.close();
          saved = true;
          say(`Backup salvato: ${handle.name}`);
        } catch (e) {
          // Finestra chiusa senza scegliere: non si salva niente. Ogni altro intoppo: si ripiega sui download.
          if ((e as { name?: string })?.name === 'AbortError') saved = true;
        }
      }
      if (!saved) {
        const url = URL.createObjectURL(new Blob([text], { type: 'application/octet-stream' }));
        const a = document.createElement('a');
        a.href = url;
        a.download = name;
        a.click();
        setTimeout(() => URL.revokeObjectURL(url), 2000);
        say(`Backup salvato nei download: ${name}`);
      }
    } catch {
      backupError = 'Backup non riuscito: il servizio non ha risposto.';
    }
    backupBusy = false;
  }

  /** Legge il file scelto e prepara il riassunto: non cambia ancora niente. */
  async function chooseBackup(e: Event) {
    const input = e.currentTarget as HTMLInputElement;
    const file = input.files?.[0];
    input.value = ''; // così lo stesso file si può scegliere di nuovo
    if (!file) return;
    chosen = null;
    backupError = null;
    let doc: any;
    try {
      doc = JSON.parse(await file.text());
    } catch {
      doc = null;
    }
    if (!doc || typeof doc !== 'object' || doc.app !== 'SideDeck' || doc.kind !== 'backup') {
      backupError = `«${file.name}» non è un backup di SideDeck.`;
      return;
    }
    if (typeof doc.format !== 'number' || doc.format < BACKUP_FORMAT) {
      backupError = `«${file.name}» è un backup di una versione precedente di SideDeck, che aveva una dashboard sola: non si può più ripristinare.`;
      return;
    }
    if (doc.format > BACKUP_FORMAT) {
      backupError = `«${file.name}» è un backup di una versione più recente di SideDeck: aggiorna il programma e riprova.`;
      return;
    }
    const parts: Chosen['parts'] = [];
    const untouched = 'Non presente nel file: resta com’è adesso';
    if (!doc.dashboards || typeof doc.dashboards !== 'object') parts.push({ what: 'Dashboard', text: untouched, missing: true });
    else {
      // Una per proprietario: questo PC oppure un dispositivo, con il nome che ha nel backup (o adesso).
      const names = new Map<string, string>([...(devices ?? []), ...(Array.isArray(doc.devices) ? doc.devices : [])].map((d: any) => [String(d?.id), String(d?.name ?? 'Dispositivo')]));
      const list = Object.entries<any>(doc.dashboards).map(([owner, layout]) => {
        const pages: any[] = Array.isArray(layout?.pages) ? layout.pages : [];
        const n = pages.reduce((sum, p) => sum + (Array.isArray(p?.widgets) ? p.widgets.length : 0), 0);
        return `${owner === 'local' ? 'Questo PC' : (names.get(owner) ?? 'Dispositivo non più abbinato')} (${pages.length > 1 ? `${pages.length} pagine, ` : ''}${n === 1 ? '1 widget' : `${n} widget`})`;
      });
      parts.push({ what: 'Dashboard', text: list.length ? list.join(', ') : 'Tutte predefinite', missing: false });
    }
    if (doc.prefs && typeof doc.prefs === 'object') parts.push({ what: 'Orologio a PC spento', text: doc.prefs.idleScreen === false ? 'Spento' : 'Acceso', missing: false });
    else parts.push({ what: 'Impostazioni', text: untouched, missing: true });
    let dropped: string[] = [];
    if (Array.isArray(doc.devices)) {
      const names = doc.devices.map((d: any) => String(d?.name ?? 'Dispositivo'));
      parts.push({ what: 'Dispositivi abbinati', text: names.length ? `${names.length}: ${names.join(', ')}` : 'Nessuno', missing: false });
      const kept = new Set(doc.devices.map((d: any) => d?.id));
      dropped = (devices ?? []).filter((d) => !kept.has(d.id)).map((d) => d.name);
    } else parts.push({ what: 'Dispositivi abbinati', text: untouched, missing: true });
    const when = typeof doc.created === 'string' ? new Date(doc.created) : null;
    chosen = {
      file: file.name,
      doc,
      created: when && !isNaN(when.getTime()) ? when.toLocaleString('it-IT', { dateStyle: 'long', timeStyle: 'short' }) : null,
      parts,
      dropped,
    };
    // Il riassunto finisce sotto il bordo della scheda: lo si porta in vista, pulsante di conferma compreso.
    await tick();
    found?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }

  /** Applica il backup scelto. Il servizio controlla tutto prima di toccare qualcosa. */
  async function restoreBackup() {
    if (backupBusy || !chosen) return;
    backupBusy = true;
    backupError = null;
    try {
      const res = await fetch('/api/admin/restore', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(chosen.doc),
      });
      const body = await res.json().catch(() => null);
      if (!res.ok || !body) backupError = body?.error ?? 'Ripristino non riuscito.';
      else {
        // Tutto quello che si vede qui e nell'editor deve dire subito la stessa cosa del servizio.
        prefs = body.prefs;
        if (body.applied?.dashboards) onrestored();
        chosen = null;
        say('Backup ripristinato.');
        await Promise.all([readDevices(), readService()]);
      }
    } catch {
      backupError = 'Ripristino non riuscito: il servizio non ha risposto.';
    }
    backupBusy = false;
  }

  /** Frecce su e giù tra le schede, come in ogni elenco di schede. */
  function onTabKey(e: KeyboardEvent) {
    if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
    e.preventDefault();
    const i = TABS.findIndex((t) => t.key === tab);
    const next = TABS[(i + (e.key === 'ArrowDown' ? 1 : TABS.length - 1)) % TABS.length];
    tab = next.key;
    document.getElementById(`settings-tab-${next.key}`)?.focus();
  }

  onMount(() => {
    readService();
    readDevices();
    readPrefs();
    // Lo stato (chi è collegato, rete, sensori) cambia da solo: si rinfresca ogni tanto.
    const poll = setInterval(() => {
      if (lanBusy) return;
      readService();
      readDevices();
      if (!prefs) readPrefs();
    }, 3000);
    return () => clearInterval(poll);
  });
</script>

<Dialog title="Impostazioni" {onclose} width={880} footer={false} flush>
  <div class="body">
    <!-- svelte-ignore a11y_no_noninteractive_element_to_interactive_role -->
    <nav class="tabs" role="tablist" aria-orientation="vertical" aria-label="Sezioni delle impostazioni" onkeydown={onTabKey}>
      {#each TABS as t (t.key)}
        <button
          id="settings-tab-{t.key}"
          class="tab"
          class:on={tab === t.key}
          role="tab"
          aria-selected={tab === t.key}
          aria-controls="settings-pane"
          tabindex={tab === t.key ? 0 : -1}
          onclick={() => (tab = t.key)}
        >
          <Glyph name={t.icon} size={18} stroke={1.9} />
          {t.label}
        </button>
      {/each}
    </nav>

    <div class="pane" id="settings-pane" role="tabpanel" aria-labelledby="settings-tab-{tab}">
      {#if misses >= 3 && !lanBusy}
        <div class="ui-alert">▲ Il servizio non risponde. Nuovo tentativo in corso…</div>
      {/if}

      {#if tab === 'devices'}
        <Section title="Rete locale">
          <Setting title="Accesso dalla rete locale">
            {#snippet control()}
              <Switch checked={svc?.lan ?? false} label="Accesso dalla rete locale" disabled={!svc || lanBusy || !svc.canChangeLan} onchange={setLan} />
            {/snippet}
            {#if !svc}
              Leggo lo stato…
            {:else if lanBusy}
              Cambio in corso…
            {:else if svc.lan}
              Aperto: tablet e telefoni della tua rete raggiungono questo PC. I dati li vede solo chi è abbinato.
            {:else}
              Chiuso: la dashboard si vede solo da questo PC e nel firewall di Windows non c'è nessuna regola.
            {/if}
          </Setting>
          {#if svc && !svc.canChangeLan}
            <p class="ui-hint">Per aprire o chiudere il firewall il servizio deve girare come amministratore.</p>
          {/if}
          {#if lanError}
            <p class="ui-hint bad">▲ {lanError}</p>
          {/if}
          {#if svc?.lan}
            {#each urls as url (url)}
              <div class="addr ui-box">
                <span class="lbl">Indirizzo da aprire sul dispositivo</span>
                <code>{url}</code>
                <Button small icon="copy" onclick={() => copy(url)}>{copied === url ? 'Copiato' : 'Copia'}</Button>
              </div>
            {:else}
              <p class="ui-hint">Nessuna rete collegata: controlla cavo o Wi-Fi del PC.</p>
            {/each}
            {#if urls.length}
              <p class="ui-hint">Il firewall lascia passare solo i dispositivi della stessa rete, e solo se in Windows la rete è impostata come privata.</p>
            {/if}
          {/if}
        </Section>

        <Section title="Dispositivi abbinati">
          {#snippet aside()}
            <Button small icon="qr" onclick={onpair}>Abbina un dispositivo…</Button>
          {/snippet}
          {#if devices}
            <DeviceList {devices} onstate={(s) => (devices = s.devices)} {say} />
            {#if devices.length}
              <p class="ui-hint">
                Il nome si cambia cliccandoci sopra. <b>Animazioni automatiche</b>: movimento fluido sui computer, valori a scatto su tablet e
                telefoni. Su un tablet economico le animazioni impegnavano la grafica del browser per più di un core intero (115% contro 20%
                senza): scegli <b>Sempre</b> solo su dispositivi veloci.
              </p>
            {/if}
          {:else}
            <p class="ui-hint">Carico l'elenco…</p>
          {/if}
        </Section>
      {:else if tab === 'screen'}
        <Section title="Quando il PC è spento">
          <Setting title="Mostra l'orologio">
            {#snippet control()}
              <Switch
                checked={prefs?.idleScreen ?? false}
                label="Mostra l'orologio quando il PC è spento"
                disabled={!prefs || busy}
                onchange={(on) => setPrefs({ idleScreen: on })}
              />
            {/snippet}
            Se il PC non risponde da una decina di secondi, al posto dei widget fermi compare un orologio scuro che ogni minuto cambia posizione.
            Quando il PC torna, torna la dashboard. Vale per le pagine già aperte: a PC spento non se ne possono aprire di nuove.
          </Setting>
        </Section>
      {:else if tab === 'backup'}
        <Section title="Salva">
          <Setting title="Salva un backup">
            {#snippet control()}
              <Button icon="download" disabled={backupBusy} onclick={saveBackup}>Salva backup…</Button>
            {/snippet}
            Un solo file con le dashboard di tutti i dispositivi, le impostazioni e i dispositivi abbinati. Lo metti dove vuoi: una chiavetta, il cloud, un altro disco.
          </Setting>
        </Section>
        <Section title="Ripristina">
          <Setting title="Ripristina da un backup">
            {#snippet control()}
              <Button icon="upload" disabled={backupBusy} onclick={() => picker?.click()}>Scegli file…</Button>
            {/snippet}
            Scegli un file salvato da qui. Prima di applicarlo vedi cosa contiene; finché non confermi non cambia niente.
          </Setting>
          <!-- Il selettore di file vero resta nascosto: lo apre il pulsante qui sopra. -->
          <input bind:this={picker} class="file" type="file" accept=".sidedeck" tabindex="-1" aria-hidden="true" onchange={chooseBackup} />
          {#if backupError}
            <p class="ui-hint bad" role="alert">▲ {backupError}</p>
          {/if}
          {#if chosen}
            <div bind:this={found} class="found ui-box" role="group" aria-label="Contenuto del backup scelto">
              <div class="what">{chosen.file}</div>
              <p class="when">{chosen.created ? `Salvato il ${chosen.created}` : 'Data del salvataggio non indicata'}</p>
              <Facts plain items={chosen.parts.map((p) => ({ label: p.what, value: p.text, dim: p.missing }))} />
              {#if chosen.dropped.length}
                <p class="ui-hint bad">
                  ▲ {chosen.dropped.length === 1 ? 'Un dispositivo abbinato adesso non è nel backup e verrà scollegato' : 'Questi dispositivi abbinati adesso non sono nel backup e verranno scollegati'}:
                  {chosen.dropped.join(', ')}. Per rientrare andranno abbinati di nuovo.
                </p>
              {/if}
              <div class="confirm">
                <Button variant="primary" disabled={backupBusy} onclick={restoreBackup}>{backupBusy ? 'Ripristino…' : 'Ripristina questo backup'}</Button>
                <Button disabled={backupBusy} onclick={() => (chosen = null)}>Annulla</Button>
              </div>
            </div>
          {/if}
          <p class="ui-hint">
            Un ripristino sostituisce le dashboard, le impostazioni e i dispositivi di adesso, e non si torna indietro: conviene salvare un backup prima.
            <br /><b>Cosa non c'è nel backup</b>: l'apertura della rete locale (è una regola del firewall di Windows: si riapre da
            «Dispositivi») e le chiavi dei dispositivi, di cui c'è solo l'impronta: con il file nessuno può entrare al posto loro.
          </p>
        </Section>
      {:else}
        <Section title="Stato">
          <Facts
            items={[
              { label: 'Sensori', value: sensorsText },
              { label: 'Pagine collegate adesso', value: svc?.clients ?? '—' },
              { label: 'Porta', value: svc?.port ?? '—' },
            ]}
          />
          {#if sensorsHint}
            <p class="ui-hint">▲ {sensorsHint}</p>
          {/if}
        </Section>
        <Section title="Componenti di terze parti">
          <p class="ui-hint">
            I sensori sono letti con <a href="https://github.com/LibreHardwareMonitor/LibreHardwareMonitor" target="_blank" rel="noopener">LibreHardwareMonitor</a>
            (licenza MPL 2.0) e con il driver <a href="https://pawnio.eu" target="_blank" rel="noopener">PawnIO</a> di namazso (licenza GPL 2).
          </p>
        </Section>
      {/if}
    </div>
  </div>
</Dialog>

<style>
  .body {
    /* Altezza uguale per tutte le schede: passando dall'una all'altra la finestra non cambia misura.
       Su schermi bassi si accorcia, e a scorrere è solo il contenuto della scheda. */
    flex: 0 1 500px;
    display: flex;
    min-height: 0;
  }
  .tabs {
    flex: none;
    display: flex;
    flex-direction: column;
    gap: 4px;
    width: 208px;
    padding: 16px 12px;
    border-right: 1px solid var(--border);
    background: #141414;
  }
  .tab {
    display: flex;
    align-items: center;
    gap: 10px;
    height: 40px;
    padding: 0 12px;
    border: none;
    border-radius: 10px;
    background: none;
    color: var(--ink-2);
    font-size: 14px;
    text-align: left;
    white-space: nowrap;
    cursor: pointer;
  }
  .tab:hover {
    background: #1f1f1f;
    color: var(--ink);
  }
  .tab.on {
    background: #262626;
    color: var(--ink);
    font-weight: 600;
  }
  .tab:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 2px;
  }
  .pane {
    flex: 1;
    min-width: 0;
    padding: 4px 24px 24px;
    overflow-y: auto;
  }
  .pane > .ui-alert {
    margin: 16px 0 4px;
  }
  /* Un indirizzo da aprire sul dispositivo, con il pulsante che lo copia. */
  .addr {
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 9px 10px 9px 16px;
    -webkit-user-select: text;
    user-select: text;
  }
  .lbl {
    color: var(--ink-2);
    font-size: 13px;
  }
  code {
    flex: 1;
    min-width: 0;
    font-family: ui-monospace, 'Cascadia Mono', Consolas, monospace;
    font-size: 15px;
    text-align: right;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .file {
    display: none;
  }
  /* Il backup scelto: che cosa contiene, prima di applicarlo. */
  .found {
    display: flex;
    flex-direction: column;
    gap: 10px;
    padding: 14px 16px;
    border-color: var(--series-1);
  }
  .what {
    font-weight: 600;
    overflow-wrap: anywhere;
  }
  .when {
    margin: -8px 0 0;
    color: var(--ink-2);
    font-size: 13px;
  }
  .confirm {
    display: flex;
    gap: 8px;
    margin-top: 4px;
  }
  /* Finestre strette: le schede passano sopra, in riga. */
  @media (max-width: 720px) {
    .body {
      flex-direction: column;
    }
    .tabs {
      flex-direction: row;
      width: auto;
      padding: 10px 12px;
      border-right: none;
      border-bottom: 1px solid var(--border);
      overflow-x: auto;
    }
  }
</style>
