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
  import { language, tr } from '../lib/i18n';
  import Rich from '../lib/Rich.svelte';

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

  type Prefs = { idleScreen: boolean; language: string; languages: { code: string; name: string }[] };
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
    { key: 'devices', label: tr('editor.settings.tabs.devices'), icon: 'wifi' },
    { key: 'screen', label: tr('editor.settings.tabs.screen'), icon: 'screen' },
    { key: 'backup', label: tr('editor.settings.tabs.backup'), icon: 'download' },
    { key: 'service', label: tr('editor.settings.tabs.service'), icon: 'pulse' },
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
        ? tr('editor.settings.service.sensorsStarting')
        : svc.sensors === 'error'
          ? tr('editor.settings.service.sensorsError')
          : svc.fullSensors
            ? tr('editor.settings.service.sensorsFull')
            : tr('editor.settings.service.sensorsLimited'),
  );
  const sensorsHint = $derived(
    !svc || svc.sensors !== 'running' || svc.fullSensors
      ? null
      : !svc.elevated
        ? tr('editor.settings.service.notElevated')
        : tr('editor.settings.service.noDriver'),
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

  async function setPrefs(change: { idleScreen?: boolean; language?: string }) {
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
      say(tr('editor.settings.changeFailed'));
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
      else lanError = body.error ?? tr('editor.settings.lan.failed');
    } catch {
      lanError = tr('editor.settings.lan.serviceSilent');
    }
    // Dopo il cambio il servizio riapre l'ascolto e per qualche secondo non risponde: si aspetta che torni.
    const until = Date.now() + 15000;
    await sleep(800);
    while (Date.now() < until && !(await readService())) await sleep(500);
    misses = 0;
    lanBusy = false;
    if (!lanError && svc) say(svc.lan ? tr('editor.settings.lan.opened') : tr('editor.settings.lan.shut'));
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
          const handle = await saveAs({ suggestedName: name, types: [{ description: tr('editor.settings.backup.fileType'), accept: { 'application/x-sidedeck': ['.sidedeck'] } }] });
          const out = await handle.createWritable();
          await out.write(text);
          await out.close();
          saved = true;
          say(tr('editor.settings.backup.saved', { name: handle.name }));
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
        say(tr('editor.settings.backup.savedToDownloads', { name }));
      }
    } catch {
      backupError = tr('editor.settings.backup.saveFailed');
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
      backupError = tr('editor.settings.backup.notBackup', { file: file.name });
      return;
    }
    if (typeof doc.format !== 'number' || doc.format < BACKUP_FORMAT) {
      backupError = tr('editor.settings.backup.tooOld', { file: file.name });
      return;
    }
    if (doc.format > BACKUP_FORMAT) {
      backupError = tr('editor.settings.backup.tooNew', { file: file.name });
      return;
    }
    const parts: Chosen['parts'] = [];
    const untouched = tr('editor.settings.backup.untouched');
    if (!doc.dashboards || typeof doc.dashboards !== 'object') parts.push({ what: tr('editor.settings.backup.dashboards'), text: untouched, missing: true });
    else {
      // Una per proprietario: questo PC oppure un dispositivo, con il nome che ha nel backup (o adesso).
      const names = new Map<string, string>([...(devices ?? []), ...(Array.isArray(doc.devices) ? doc.devices : [])].map((d: any) => [String(d?.id), String(d?.name ?? tr('editor.settings.backup.device'))]));
      const list = Object.entries<any>(doc.dashboards).map(([owner, layout]) => {
        const pages: any[] = Array.isArray(layout?.pages) ? layout.pages : [];
        const n = pages.reduce((sum, p) => sum + (Array.isArray(p?.widgets) ? p.widgets.length : 0), 0);
        const name = owner === 'local' ? tr('editor.settings.backup.thisPc') : (names.get(owner) ?? tr('editor.settings.backup.unpairedDevice'));
        // Il nome per ultimo: è scritto dall'utente, e non deve passare per i segnaposto che vengono dopo.
        return pages.length > 1 ? tr('editor.settings.backup.dashboardSummaryPages', { count: n, pages: pages.length, name }) : tr('editor.settings.backup.dashboardSummary', { count: n, name });
      });
      parts.push({ what: tr('editor.settings.backup.dashboards'), text: list.length ? list.join(', ') : tr('editor.settings.backup.allDefault'), missing: false });
    }
    if (doc.prefs && typeof doc.prefs === 'object') parts.push({ what: tr('editor.settings.backup.idleClock'), text: doc.prefs.idleScreen === false ? tr('editor.settings.backup.off') : tr('editor.settings.backup.on'), missing: false });
    else parts.push({ what: tr('editor.settings.backup.settings'), text: untouched, missing: true });
    let dropped: string[] = [];
    if (Array.isArray(doc.devices)) {
      const names = doc.devices.map((d: any) => String(d?.name ?? tr('editor.settings.backup.device')));
      parts.push({ what: tr('editor.settings.backup.devices'), text: names.length ? `${names.length}: ${names.join(', ')}` : tr('editor.settings.backup.noDevices'), missing: false });
      const kept = new Set(doc.devices.map((d: any) => d?.id));
      dropped = (devices ?? []).filter((d) => !kept.has(d.id)).map((d) => d.name);
    } else parts.push({ what: tr('editor.settings.backup.devices'), text: untouched, missing: true });
    const when = typeof doc.created === 'string' ? new Date(doc.created) : null;
    chosen = {
      file: file.name,
      doc,
      created: when && !isNaN(when.getTime()) ? when.toLocaleString(language(), { dateStyle: 'long', timeStyle: 'short' }) : null,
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
      if (!res.ok || !body) backupError = body?.error ?? tr('editor.settings.backup.restoreFailed');
      else {
        // Tutto quello che si vede qui e nell'editor deve dire subito la stessa cosa del servizio.
        prefs = body.prefs;
        if (body.applied?.dashboards) onrestored();
        chosen = null;
        say(tr('editor.settings.backup.restored'));
        await Promise.all([readDevices(), readService()]);
      }
    } catch {
      backupError = tr('editor.settings.backup.restoreNoAnswer');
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

<Dialog title={tr('editor.settings.title')} {onclose} width={880} footer={false} flush>
  <div class="body">
    <!-- svelte-ignore a11y_no_noninteractive_element_to_interactive_role -->
    <nav class="tabs" role="tablist" aria-orientation="vertical" aria-label={tr('editor.settings.tabsLabel')} onkeydown={onTabKey}>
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
        <div class="ui-alert">▲ {tr('editor.settings.noAnswer')}</div>
      {/if}

      {#if tab === 'devices'}
        <Section title={tr('editor.settings.lan.section')}>
          <Setting title={tr('editor.settings.lan.title')}>
            {#snippet control()}
              <Switch checked={svc?.lan ?? false} label={tr('editor.settings.lan.label')} disabled={!svc || lanBusy || !svc.canChangeLan} onchange={setLan} />
            {/snippet}
            {#if !svc}
              {tr('editor.settings.lan.reading')}
            {:else if lanBusy}
              {tr('editor.settings.lan.changing')}
            {:else if svc.lan}
              {tr('editor.settings.lan.open')}
            {:else}
              {tr('editor.settings.lan.closed')}
            {/if}
          </Setting>
          {#if svc && !svc.canChangeLan}
            <p class="ui-hint">{tr('editor.settings.lan.needsAdmin')}</p>
          {/if}
          {#if lanError}
            <p class="ui-hint bad">▲ {lanError}</p>
          {/if}
          {#if svc?.lan}
            {#each urls as url (url)}
              <div class="addr ui-box">
                <span class="lbl">{tr('editor.settings.lan.address')}</span>
                <code>{url}</code>
                <Button small icon="copy" onclick={() => copy(url)}>{copied === url ? tr('editor.settings.lan.copied') : tr('editor.settings.lan.copy')}</Button>
              </div>
            {:else}
              <p class="ui-hint">{tr('editor.settings.lan.noNetwork')}</p>
            {/each}
            {#if urls.length}
              <p class="ui-hint">{tr('editor.settings.lan.firewallHint')}</p>
            {/if}
          {/if}
        </Section>

        <Section title={tr('editor.settings.paired.section')}>
          {#snippet aside()}
            <Button small icon="qr" onclick={onpair}>{tr('editor.settings.paired.pair')}</Button>
          {/snippet}
          {#if devices}
            <DeviceList {devices} onstate={(s) => (devices = s.devices)} {say} />
            {#if devices.length}
              <p class="ui-hint"><Rich key="editor.settings.paired.hint" /></p>
            {/if}
          {:else}
            <p class="ui-hint">{tr('editor.settings.paired.loading')}</p>
          {/if}
        </Section>
      {:else if tab === 'screen'}
        <Section title={tr('editor.settings.language.section')}>
          <Setting title={tr('editor.settings.language.title')}>
            {#snippet control()}
              <select
                class="ui-input language"
                aria-label={tr('editor.settings.language.label')}
                value={prefs?.language ?? ''}
                disabled={!prefs || busy}
                onchange={(e) => setPrefs({ language: e.currentTarget.value })}
              >
                {#each prefs?.languages ?? [] as l (l.code)}
                  <option value={l.code}>{l.name}</option>
                {/each}
              </select>
            {/snippet}
            {tr('editor.settings.language.hint')}
          </Setting>
        </Section>
        <Section title={tr('editor.settings.idle.section')}>
          <Setting title={tr('editor.settings.idle.title')}>
            {#snippet control()}
              <Switch
                checked={prefs?.idleScreen ?? false}
                label={tr('editor.settings.idle.label')}
                disabled={!prefs || busy}
                onchange={(on) => setPrefs({ idleScreen: on })}
              />
            {/snippet}
            {tr('editor.settings.idle.hint')}
          </Setting>
        </Section>
      {:else if tab === 'backup'}
        <Section title={tr('editor.settings.backup.saveSection')}>
          <Setting title={tr('editor.settings.backup.saveTitle')}>
            {#snippet control()}
              <Button icon="download" disabled={backupBusy} onclick={saveBackup}>{tr('editor.settings.backup.saveButton')}</Button>
            {/snippet}
            {tr('editor.settings.backup.saveHint')}
          </Setting>
        </Section>
        <Section title={tr('editor.settings.backup.restoreSection')}>
          <Setting title={tr('editor.settings.backup.restoreTitle')}>
            {#snippet control()}
              <Button icon="upload" disabled={backupBusy} onclick={() => picker?.click()}>{tr('editor.settings.backup.chooseFile')}</Button>
            {/snippet}
            {tr('editor.settings.backup.restoreHint')}
          </Setting>
          <!-- Il selettore di file vero resta nascosto: lo apre il pulsante qui sopra. -->
          <input bind:this={picker} class="file" type="file" accept=".sidedeck" tabindex="-1" aria-hidden="true" onchange={chooseBackup} />
          {#if backupError}
            <p class="ui-hint bad" role="alert">▲ {backupError}</p>
          {/if}
          {#if chosen}
            <div bind:this={found} class="found ui-box" role="group" aria-label={tr('editor.settings.backup.contentLabel')}>
              <div class="what">{chosen.file}</div>
              <p class="when">{chosen.created ? tr('editor.settings.backup.savedOn', { date: chosen.created }) : tr('editor.settings.backup.noDate')}</p>
              <Facts plain items={chosen.parts.map((p) => ({ label: p.what, value: p.text, dim: p.missing }))} />
              {#if chosen.dropped.length}
                <p class="ui-hint bad">▲ {tr('editor.settings.backup.dropped', { count: chosen.dropped.length, names: chosen.dropped.join(', ') })}</p>
              {/if}
              <div class="confirm">
                <Button variant="primary" disabled={backupBusy} onclick={restoreBackup}>{backupBusy ? tr('editor.settings.backup.restoring') : tr('editor.settings.backup.restore')}</Button>
                <Button disabled={backupBusy} onclick={() => (chosen = null)}>{tr('common.cancel')}</Button>
              </div>
            </div>
          {/if}
          <p class="ui-hint">
            {tr('editor.settings.backup.warning')}
            <br /><Rich key="editor.settings.backup.notIncluded" />
          </p>
        </Section>
      {:else}
        <Section title={tr('editor.settings.service.section')}>
          <Facts
            items={[
              { label: tr('editor.settings.service.sensors'), value: sensorsText },
              { label: tr('editor.settings.service.clients'), value: svc?.clients ?? '—' },
              { label: tr('editor.settings.service.port'), value: svc?.port ?? '—' },
            ]}
          />
          {#if sensorsHint}
            <p class="ui-hint">▲ {sensorsHint}</p>
          {/if}
        </Section>
        <Section title={tr('editor.settings.service.thirdParty')}>
          <p class="ui-hint">
            <Rich key="editor.settings.service.credits" links={['https://github.com/LibreHardwareMonitor/LibreHardwareMonitor', 'https://pawnio.eu']} />
          </p>
        </Section>
      {/if}
    </div>
  </div>
</Dialog>

<style>
  .language {
    flex: none;
    width: 170px;
  }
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
