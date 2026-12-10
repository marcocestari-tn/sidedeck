<script lang="ts">
  import { live, maxMinutes } from '../lib/live.svelte';
  import { DEFAULT_AGG, DEFAULT_MINUTES, MAX_LINES, indexOf, type Agg, type Layout, type ListItem, type WidgetDef } from '../lib/layout';
  import { fmt, rawText, rawUnit, typeLabel } from '../lib/format';
  import { inline, read, rowsFor } from '../lib/rows';
  import { colorFor, lineColor, sorted } from '../lib/thresholds';
  import ValueDialog from './ValueDialog.svelte';
  import ActionDialog from './ActionDialog.svelte';
  import KeyLook from './KeyLook.svelte';
  import { describe } from '../lib/actions';
  import { peers } from '../lib/peers.svelte';
  import { TYPES, sizeFor, typeInfo } from '../lib/widgetTypes';
  import IconPicker from './IconPicker.svelte';
  import SensorList from './SensorList.svelte';
  import WidgetPreview from './WidgetPreview.svelte';
  import Button from './ui/Button.svelte';
  import Check from './ui/Check.svelte';
  import IconButton from './ui/IconButton.svelte';
  import Row from './ui/Row.svelte';
  import Rows, { moved } from './ui/Rows.svelte';
  import Section from './ui/Section.svelte';

  let {
    doc,
    device,
    screen,
    selected,
    parked,
    pageId,
    helper,
    pressNote,
    selectedId = $bindable(),
    ongrabnew,
    placeNow,
    removeWidget,
    duplicateWidget,
    onsettings,
    samples,
  }: {
    doc: Layout;
    /** Lo spazio dei widget sullo schermo del dispositivo: le anteprime si misurano su questo. */
    device: { w: number; h: number };
    /** Lo schermo intero del dispositivo: da qui la misura con cui nasce un widget nuovo. */
    screen: { w: number; h: number };
    selected: WidgetDef | null;
    /** Il widget selezionato è nello spazio di appoggio: niente posizione, solo contenuto e misura. */
    parked: boolean;
    /** La pagina aperta nell'anteprima. */
    pageId: string;
    /** Il programma di supporto che esegue sul PC le azioni dei pulsanti è collegato al servizio. */
    helper: boolean;
    /** Perché il pulsante selezionato non ha funzionato l'ultima volta che è stato toccato, se è andata così. */
    pressNote: string | null;
    selectedId: string | null;
    /** Si è premuto su un widget della galleria: clic per metterlo nell'appoggio, trascinare per piazzarlo. */
    ongrabnew: (e: PointerEvent, w: WidgetDef) => void;
    placeNow: (id: string) => void;
    removeWidget: (id: string) => void;
    duplicateWidget: (id: string) => void;
    /** Apre «Personalizza dashboard»: nome, verso dello schermo, griglia, spazi. */
    onsettings: () => void;
    /** Il contenuto di esempio di ogni tipo di widget, con i sensori di questo PC. */
    samples: Record<string, Partial<WidgetDef>>;
  } = $props();

  // La galleria: un widget vero per ogni tipo, con il contenuto di esempio e i dati di questo PC.
  const gallery = $derived(
    TYPES.map((t) => {
      // La misura segue griglia e schermo: un widget nuovo nasce grande uguale, con i blocchi che servono.
      const [w, h] = sizeFor(t.type, doc.grid, screen);
      return { info: t, w: { ...samples[t.type], id: `galleria-${t.type}`, type: t.type, x: 0, y: 0, w, h } as WidgetDef };
    }),
  );

  const info = $derived(selected ? typeInfo(selected.type) : null);

  // Il valore del widget (al centro dell'indicatore, del widget Valore, del grafico, delle barre) si modifica in una
  // finestra, come le righe: nel pannello resta il riassunto di quello che c'è nel file.
  let valueOpen = $state(false);
  // L'unità è quella in cui il sensore dà il valore: è lì che si scrivono fondo scala e limiti.
  const scaleUnit = $derived(rawUnit(selected ? live.sensors[indexOf(selected.sensors?.[0], live.sensors)]?.type : undefined));

  // Ogni sezione del pannello porta il nome della parte di card che cambia, nell'ordine in cui sta sulla card.
  // Quali parti ha un widget (un valore suo, delle righe) lo dice il suo tipo: vedi lib/widgetTypes.
  /** Le righe del widget sono dettagli sotto il suo valore (e non il suo contenuto, come nell'elenco). */
  const details = $derived(info?.items === 'details');
  /** Le righe del widget sono le linee del suo grafico. */
  const lines = $derived(info?.items === 'lines');
  /** Come si chiama una riga di questo widget. */
  const rowWord = $derived(details ? 'dettaglio' : lines ? 'linea' : 'valore');

  // Righe (dettagli dell'indicatore, righe dell'elenco): nel pannello c'è il riassunto, la modifica è in una finestra.
  /** Posizione della riga aperta nella finestra di modifica. */
  let editing = $state<number | null>(null);
  const itemRows = $derived(selected ? rowsFor(selected.items, live.sensors, live.values) : []);
  // Il pulsante: nel pannello il riassunto di quello che fa, con la matita la finestra per cambiarlo.
  let actionOpen = $state(false);
  const actionRow = $derived(selected && info?.action ? describe(selected.action, doc) : null);

  // Passando a un altro widget le finestre si chiudono.
  $effect(() => {
    void selectedId;
    valueOpen = false;
    actionOpen = false;
    editing = null;
  });
  // La finestra si chiude anche se la riga non c'è più (ripristino, altro editor).
  $effect(() => {
    if (editing !== null && !selected?.items?.[editing]) editing = null;
  });

  const AGG_LABEL: Record<Agg, string> = { sum: 'somma', avg: 'media', max: 'massimo', each: 'uno per uno' };

  /** Una riga di testo che dice cosa c'è nella riga: i sensori, l'operazione, il totale. */
  function summary(item: ListItem): string {
    const ids = item.sensors ?? [];
    let text: string;
    if (!ids.length) text = 'Nessun sensore';
    else if (ids.length === 1) {
      const s = live.sensors[indexOf(ids[0], live.sensors)];
      text = s ? `${s.name} · ${s.hw}` : 'Sensore non presente su questo PC';
    } else text = `${ids.length} sensori · ${AGG_LABEL[item.agg ?? DEFAULT_AGG]}`;
    if (item.of !== undefined || item.free !== undefined) text += ' · usato / totale';
    if (lines && item.max !== undefined) text += ` · fondo scala ${rawText(item.max)}`;
    return text;
  }

  /** Il riassunto del valore del widget: i sensori, l'operazione, il numero di adesso e le opzioni scritte nel file. */
  const valueRow = $derived.by(() => {
    if (!selected || !info?.value) return null;
    const bars = selected.type === 'bars';
    const ids = selected.sensors ?? [];
    const first = live.sensors[indexOf(ids[0], live.sensors)];
    // Per le barre il numero è quello della più alta, come il «picco» sulla card.
    const now = read(ids, bars ? 'max' : selected.agg, live.sensors, live.values);
    const options: string[] = [];
    if (selected.max !== undefined) options.push(`fondo scala ${rawText(selected.max)}${scaleUnit ? ` ${scaleUnit}` : ''}`);
    if (selected.bar) options.push('barra sotto il numero');
    if (selected.colorValue) options.push('numero colorato');
    return {
      name: !ids.length ? 'Nessun sensore' : ids.length > 1 ? `${ids.length} sensori` : (first?.name ?? ids[0]),
      sub: !ids.length
        ? 'Sul widget non si vede nessun valore'
        : ids.length > 1
          ? bars ? 'Una barra ciascuno · a destra il picco' : `Operazione: ${AGG_LABEL[selected.agg ?? DEFAULT_AGG]}`
          : first ? `${first.hw} · ${typeLabel(first.type)}` : 'Non presente su questo PC',
      missingSensor: ids.length === 1 && !first,
      value: ids.length ? fmt(now.value, now.type) : null,
      dim: now.value === null,
      // Sulla card il colore va su arco, barra o linea; sul numero solo con «Colora anche il numero».
      color: selected.colorValue ? colorFor(now.value, selected.thresholds) : null,
      options: options.join(' · '),
    };
  });

  /** Il «Cambio pagina» punta a un altro dispositivo: il nome sul widget lo segue, finché non se ne scrive uno a mano. */
  function aim(device: string) {
    if (!selected || !device) return;
    const before = peers.list.find((p) => p.key === selected.device)?.name;
    const now = peers.list.find((p) => p.key === device)?.name;
    if (now && (!selected.title || selected.title === before)) selected.title = now;
    selected.device = device;
  }

  function addItem() {
    if (!selected) return;
    selected.items = [...(selected.items ?? []), { label: details ? 'Nuovo dettaglio' : lines ? 'Nuova linea' : 'Nuovo valore', sensors: [] }];
    // Una riga nuova è vuota: si apre subito la finestra per darle un nome e un sensore.
    editing = selected.items.length - 1;
  }

  function removeItem(i: number) {
    if (!selected?.items) return;
    selected.items.splice(i, 1);
    editing = null;
  }

  /** I minuti del grafico: vuoto significa quelli di sempre; mai più di quanti il PC ne tiene. */
  function setMinutes(text: string) {
    if (!selected) return;
    const n = text.trim() === '' ? NaN : Math.round(Number(text));
    if (Number.isFinite(n) && n >= 1) selected.minutes = Math.min(n, maxMinutes());
    else delete selected.minutes;
  }
</script>

<aside class="inspector">
  {#if selected && info}
    <div class="head">
      <h2>{info.label}</h2>
      <IconButton icon="x" label="Chiudi" title="Chiudi (Esc)" onclick={() => (selectedId = null)} />
    </div>

    <div class="scroll">
      {#if parked}
        <Section>
          <p class="ui-hint">È nell'appoggio ({selected.w} × {selected.h} blocchi): lì lo ridimensioni con le maniglie. Sulla dashboard non si vede finché non lo piazzi (anche trascinandolo sulla griglia).</p>
          <Button variant="primary" icon="place" wide onclick={() => placeNow(selected.id)}>Piazza nel primo spazio libero</Button>
        </Section>
      {/if}

      {#if !info.untitled}
        <Section title="Titolo, sottotitolo e icona">
          {#key selected.id}
            <IconPicker
              value={selected.icon}
              onpick={(name) => {
                if (name) selected.icon = name;
                else delete selected.icon;
              }}
            >
              <input class="ui-input" type="text" bind:value={selected.title} placeholder="Senza titolo" aria-label="Titolo" />
            </IconPicker>
            <input
              class="ui-input"
              type="text"
              value={selected.subtitle ?? ''}
              oninput={(e) => {
                if (e.currentTarget.value) selected.subtitle = e.currentTarget.value;
                else delete selected.subtitle;
              }}
              placeholder="Sottotitolo (facoltativo)"
              aria-label="Sottotitolo"
            />
          {/key}
        </Section>
      {/if}

      {#if info.note}
        <Section><p class="ui-hint">{info.note}</p></Section>
      {/if}

      {#if info.target}
        {@const peer = peers.list.find((p) => p.key === selected.device)}
        <Section title="Dispositivo da comandare">
          <select class="ui-input" aria-label="Dispositivo da comandare" value={selected.device ?? ''} onchange={(e) => aim(e.currentTarget.value)}>
            {#if !selected.device}<option value="" disabled>Scegli il dispositivo</option>{/if}
            {#if selected.device && !peer}<option value={selected.device} disabled>{selected.device === peers.self ? 'Questo dispositivo' : 'Dispositivo rimosso'}</option>{/if}
            {#each peers.list as p (p.key)}<option value={p.key}>{p.name}</option>{/each}
          </select>
          <input class="ui-input" type="text" bind:value={selected.title} placeholder="Nome sul widget" aria-label="Nome sul widget" />
          <p class="ui-hint">
            I due tasti fanno passare quel dispositivo alla pagina prima o a quella dopo; dopo l'ultima si torna alla prima. Il nome è quello che si legge sul widget: nasce uguale a quello del dispositivo.
          </p>
          {#if !selected.device}
            <p class="ui-hint warn">▲ Finché non scegli un dispositivo i tasti non fanno niente.</p>
          {:else if peer && (peer.pages?.length ?? 0) < 2}
            <p class="ui-hint warn">▲ Quel dispositivo ha una pagina sola: non c'è niente da sfogliare.</p>
          {/if}
        </Section>
      {/if}

      {#if actionRow}
        <Section title="Azione">
          <Rows>
            <Row
              name={actionRow.name}
              sub={actionRow.sub}
              warn={actionRow.warn}
              onmain={() => (actionOpen = true)}
              mainTitle="Modifica"
              action={{ icon: 'pencil', label: "Modifica l'azione", onclick: () => (actionOpen = true) }}
            />
          </Rows>
          {#if selected.action && selected.action.kind !== 'page'}
            <!-- Cambiare pagina a un altro dispositivo lo fa il servizio: il programma di supporto non serve. -->
            {#if !helper && selected.action.kind !== 'show'}
              <p class="ui-hint warn">
                Il programma di SideDeck che esegue sul PC le azioni dei pulsanti non è in esecuzione: toccando il pulsante non succede niente.
                Parte da solo quando accedi a Windows.
              </p>
            {:else if pressNote}
              <p class="ui-hint warn">L'ultima volta che è stato toccato non ha funzionato. {pressNote}</p>
            {/if}
          {/if}
        </Section>
      {/if}

      {#if info.action}
        {#key selected.id}<KeyLook w={selected} {helper} />{/key}
      {/if}

      {#if valueRow}
        <!-- Come per le righe: qui il riassunto, con la matita si apre la finestra con sensori, fondo scala e colori. -->
        <Section title={info.value}>
          <Rows>
            <Row
              name={valueRow.name}
              sub={valueRow.sub}
              mono={valueRow.missingSensor}
              warn={!selected.sensors?.length || valueRow.missingSensor}
              value={valueRow.value}
              color={valueRow.color}
              dim={valueRow.dim}
              bands={sorted(selected.thresholds)}
              onmain={() => (valueOpen = true)}
              mainTitle="Modifica"
              action={{ icon: 'pencil', label: `Modifica: ${info.value}`, onclick: () => (valueOpen = true) }}
            />
          </Rows>
          {#if valueRow.options}<p class="ui-hint">Con {valueRow.options}.</p>{/if}
        </Section>
      {/if}

      {#if selected.type === 'net'}
        <Section title="Download">
          <SensorList
            ids={selected.down ? [selected.down] : []}
            max={1}
            label="download"
            onchange={(ids) => {
              if (ids[0]) selected.down = ids[0];
              else delete selected.down;
            }}
          />
        </Section>
        <Section title="Upload">
          <SensorList
            ids={selected.up ? [selected.up] : []}
            max={1}
            label="upload"
            onchange={(ids) => {
              if (ids[0]) selected.up = ids[0];
              else delete selected.up;
            }}
          />
        </Section>
      {/if}

      {#if selected.type === 'list'}
        <Section title="Disposizione">
          <Check
            checked={!!selected.cells}
            title="Etichetta sopra e numero sotto, due per riga, come i dettagli sotto un indicatore"
            onchange={(on) => {
              if (on) selected.cells = true;
              else delete selected.cells;
            }}
          >
            Affianca i valori in una griglia
          </Check>
        </Section>
      {/if}

      {#if info.items}
        <!-- Di ogni riga qui c'è il riassunto, con tutto quello che il file contiene: etichetta, sensori, operazione,
             totale, colori e valore di adesso. Si modifica con la matita, in una finestra. -->
        <Section title={details ? 'Dettagli sotto il valore' : lines ? 'Linee' : 'Valori'}>
          {#if selected.items?.length}
            <Rows onmove={(from, to) => (selected.items = moved(selected.items!, from, to))}>
              {#each selected.items as item, i (i)}
                {@const r = itemRows[i]}
                <Row
                  name={item.label || 'Senza etichetta'}
                  sub={summary(item)}
                  warn={!item.sensors?.length}
                  value={r ? inline(r.parts) : null}
                  color={lines ? null : r?.color}
                  dim={r?.missing}
                  bands={lines && !sorted(item.thresholds).length ? [{ color: lineColor(item.color, i) }] : sorted(item.thresholds)}
                  bandsTitle={lines && !sorted(item.thresholds).length ? 'Colore della linea' : undefined}
                  onmain={() => (editing = i)}
                  mainTitle="Modifica"
                  onremove={() => removeItem(i)}
                  removeLabel="Togli {item.label}"
                  action={{ icon: 'pencil', label: `Modifica ${item.label}`, onclick: () => (editing = i) }}
                />
              {/each}
            </Rows>
          {/if}
          {#if !lines || (selected.items?.length ?? 0) < MAX_LINES}
            <Button variant="dashed" icon="plus" wide onclick={addItem}>Aggiungi {rowWord}</Button>
          {/if}
          {#if lines}
            <p class="ui-hint">Fino a {MAX_LINES} linee. Ognuna ha la sua striscia, una sotto l'altra, con il suo colore e il suo fondo scala.</p>
          {/if}
        </Section>
      {/if}

      {#if info.span}
        <Section title="Periodo">
          <div class="minutes">
            <input
              class="ui-input"
              type="number"
              min="1"
              max={maxMinutes()}
              value={selected.minutes ?? ''}
              placeholder={String(DEFAULT_MINUTES)}
              aria-label="Minuti nel grafico"
              oninput={(e) => setMinutes(e.currentTarget.value)}
            />
            <span>minuti</span>
          </div>
          <p class="ui-hint">Quanto tempo sta nel grafico, da 1 a {maxMinutes()} minuti: il PC tiene in memoria gli ultimi {maxMinutes()}, e ripartono da zero quando SideDeck si riavvia.</p>
        </Section>
      {/if}
    </div>

    {#if editing !== null && selected.items?.[editing]}
      {@const at = editing}
      <ValueDialog
        target={selected.items[at]}
        kind={details ? 'detail' : lines ? 'line' : 'listrow'}
        title={details ? 'Dettaglio sotto il valore' : lines ? 'Linea del grafico' : "Valore dell'elenco"}
        onclose={() => (editing = null)}
        onremove={() => removeItem(at)}
        place={at}
      />
    {/if}
    {#if actionOpen && actionRow}
      <ActionDialog w={selected} {doc} {pageId} {helper} onclose={() => (actionOpen = false)} />
    {/if}
    {#if valueOpen && valueRow}
      <ValueDialog target={selected} kind="widget" title={info.value ?? ''} onclose={() => (valueOpen = false)} />
    {/if}

    <!-- Le azioni sul widget stanno in fondo, sempre in vista anche quando il pannello scorre. -->
    <div class="foot">
      <Button icon="copy" title="Duplica (Ctrl+D)" onclick={() => duplicateWidget(selected.id)}>Duplica</Button>
      <!-- Un widget eliminato non si recupera (per toglierlo solo dal tablet c'è l'appoggio): chiede conferma. -->
      {#key selected.id}
        <Button variant="danger" icon="trash" confirm="Conferma" onclick={() => removeWidget(selected.id)}>Elimina</Button>
      {/key}
    </div>
  {:else}
    <div class="scroll">
      <Section title="Dashboard">
        <Button icon="gear" wide onclick={onsettings}>Personalizza dashboard</Button>
        <p class="ui-hint">{doc.name ? `«${doc.name}»` : 'Senza nome'} · griglia {doc.grid.cols} × {doc.grid.rows}{doc.pages.length > 1 ? ` · ${doc.pages.length} pagine` : ''}</p>
      </Section>
      <Section title="Aggiungi un widget">
        <div class="gallery">
          {#each gallery as g (g.info.type)}
            <button class="tile" class:widetile={g.info.size[0] >= 6} onpointerdown={(e) => ongrabnew(e, g.w)} title={g.info.hint}>
              <span class="pvbox"><WidgetPreview w={g.w} grid={doc.grid} {device} maxW={g.info.size[0] >= 6 ? 316 : 150} maxH={92} /></span>
              <span class="tname">{g.info.label}</span>
            </button>
          {/each}
        </div>
        <p class="ui-hint">Trascina un widget sulla griglia per piazzarlo subito, oppure fai clic: finisce nell'appoggio, dove lo personalizzi prima di piazzarlo.</p>
      </Section>
    </div>
  {/if}
</aside>

<style>
  .inspector {
    flex: none;
    width: 380px;
    display: flex;
    flex-direction: column;
    background: #161616;
    border-left: 1px solid var(--border);
    -webkit-user-select: text;
    user-select: text;
  }
  @media (max-width: 1100px) {
    .inspector {
      width: 320px;
    }
  }
  .head {
    flex: none;
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 12px 14px;
    border-bottom: 1px solid var(--border);
  }
  h2 {
    flex: 1;
    min-width: 0;
    margin: 0;
    font-size: 16px;
    font-weight: 600;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .scroll {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: 4px 16px 24px;
  }

  .minutes {
    display: flex;
    align-items: center;
    gap: 8px;
  }
  .minutes span {
    flex: none;
    color: var(--ink-2);
    font-size: 12px;
  }

  .foot {
    flex: none;
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 8px;
    padding: 12px 14px;
    border-top: 1px solid var(--border);
    background: #161616;
  }
  .gallery {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 8px;
  }
  .tile {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 7px;
    min-width: 0;
    padding: 9px 6px 8px;
    border-radius: 12px;
    border: 1px solid var(--border);
    background: #1b1b1b;
    cursor: grab;
    touch-action: none;
    -webkit-user-select: none;
    user-select: none;
  }
  .tile.widetile {
    grid-column: 1 / -1;
  }
  .tile:hover {
    background: #242424;
    border-color: rgba(255, 255, 255, 0.18);
  }
  .tile:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
  .pvbox {
    display: grid;
    place-items: center;
    min-height: 92px;
  }
  .tname {
    font-size: 12.5px;
    font-weight: 600;
  }
</style>
