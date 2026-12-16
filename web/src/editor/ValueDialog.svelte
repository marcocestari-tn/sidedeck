<script lang="ts">
  import { tr } from '../lib/i18n';
  import { live } from '../lib/live.svelte';
  import { RING_PLACE, type ListItem, type Ring, type WidgetDef } from '../lib/layout';
  import { colorFor, lineColor, validColor } from '../lib/thresholds';
  import { setSensors } from '../lib/layoutOps';
  import { fmt, naturalMax, rawUnit } from '../lib/format';
  import { read, rowsFor } from '../lib/rows';
  import { typeInfo } from '../lib/widgetTypes';
  import Icon from '../widgets/Icon.svelte';
  import Reading from '../widgets/Reading.svelte';
  import GroupFill from './GroupFill.svelte';
  import IconPicker from './IconPicker.svelte';
  import SensorList from './SensorList.svelte';
  import Thresholds from './Thresholds.svelte';
  import Check from './ui/Check.svelte';
  import Dialog from './ui/Dialog.svelte';
  import Field from './ui/Field.svelte';
  import Section from './ui/Section.svelte';
  import Swatches from './ui/Swatches.svelte';

  // La finestra in cui si modifica "un valore", sempre la stessa:
  //  - il valore del widget (al centro dell'indicatore, del widget Valore, del grafico, delle barre):
  //    sensori, fondo scala e colori;
  //  - una riga (dettaglio sotto l'indicatore, riga di un elenco): etichetta, sensori, totale e colori;
  //  - una linea di un grafico: etichetta, sensori, fondo scala e colori;
  //  - l'anello sottile dell'indicatore: sensori, fondo scala e colori.
  // Nel pannello resta il riassunto. Ogni modifica vale subito, come nel resto dell'editor.

  let {
    target,
    kind,
    title,
    onclose,
    onremove,
    place = 0,
  }: {
    target: WidgetDef | ListItem | Ring;
    /** widget: il valore del widget; detail: dettaglio sotto l'indicatore; listrow: riga di un elenco; line: una linea di un grafico; ring: l'anello dell'indicatore. */
    kind: 'widget' | 'detail' | 'listrow' | 'line' | 'ring';
    title: string;
    onclose: () => void;
    /** Per le righe e per l'anello: lo toglie. */
    onremove?: () => void;
    /** Solo per le linee: il posto tra le linee del grafico, che decide il colore di chi non ne ha uno suo. */
    place?: number;
  } = $props();

  const widget = $derived(kind === 'widget' ? (target as WidgetDef) : null);
  const item = $derived(kind === 'widget' || kind === 'ring' ? null : (target as ListItem));
  /** L'anello sottile dell'indicatore: come una linea ha fondo scala e colore, ma niente etichetta (si legge sotto il numero). */
  const ring = $derived(kind === 'ring' ? (target as Ring) : null);
  const bars = $derived(widget?.type === 'bars');
  /** Una linea di grafico: ha un fondo scala e un colore; con più sensori è il loro massimo, la loro somma o la loro media. */
  const line = $derived(kind === 'line');
  /** Chi porta il fondo scala: il widget, una linea o l'anello. */
  const scaled = $derived(widget ?? (line ? item : ring));
  /** Il colore che la linea ha quando le soglie non ne danno un altro, scritto per esteso (#rrggbb). */
  const ownColor = $derived.by(() => {
    const paint = ring ? lineColor(ring.color, RING_PLACE) : lineColor(item?.color, place);
    return paint.startsWith('var(') ? getComputedStyle(document.documentElement).getPropertyValue(paint.slice(4, -1)).trim() : paint;
  });
  /** Il tipo di widget può avere la barra di riempimento sotto il numero. */
  const withBar = $derived(!!widget && !!typeInfo(widget.type).bar);
  /** Più sensori danno un numero solo (somma, media, massimo): non nelle barre, che ne hanno una ciascuno. */
  const withAgg = $derived(!bars);
  const count = $derived(target.sensors?.length ?? 0);
  /** Riga con i valori uno per uno («Elenca»): niente totale, e per i colori conta il più alto. */
  const listed = $derived(target.agg === 'each' && count > 1);

  // Il valore di adesso nell'unità del sensore (quella delle soglie). Per le barre conta la più alta.
  const raw = $derived(read(target.sensors, bars ? 'max' : target.agg, live.sensors, live.values));
  const unit = $derived(rawUnit(raw.type));

  // Quello che si vede sulla card, dal vivo, con il colore che gli spetta.
  const preview = $derived.by(() => {
    if (item) {
      const r = rowsFor([item], live.sensors, live.values)[0];
      // Di una linea il numero resta del colore del testo: il colore lo porta il suo segno, come sulla card.
      if (line) return { label: r.label || tr('editor.value.noLabel'), parts: r.parts, missing: r.missing, color: null, swatch: r.color ?? ownColor };
      return { label: r.label || tr('editor.value.noLabel'), parts: r.parts, missing: r.missing, color: r.color, swatch: null as string | null };
    }
    const shown = fmt(raw.value, raw.type);
    // Dell'anello il numero ha il colore dell'anello: è così che sulla card si capisce di chi è.
    if (ring) return { label: title, parts: [shown], missing: raw.value === null, color: colorFor(raw.value, ring.thresholds) ?? ownColor, swatch: null as string | null };
    const color = colorFor(raw.value, widget!.thresholds);
    return {
      label: bars ? tr('editor.value.highestBar') : widget!.title || title,
      parts: [shown],
      missing: raw.value === null,
      // Sulla card il colore va su arco, barra o linea; sul numero solo con «Colora anche il numero».
      color: widget!.colorValue ? color : null,
      swatch: color,
    };
  });

  /** Per proporre le prime soglie: il fondo scala scelto, quello naturale, oppure una volta e mezza il valore di adesso. */
  const autoMax = $derived(naturalMax(raw.type));
  const scaleMax = $derived.by(() => {
    if (scaled?.max !== undefined) return scaled.max;
    if (autoMax !== null) return autoMax;
    if (raw.value === null || raw.value <= 0) return 100;
    const step = 10 ** Math.floor(Math.log10(raw.value * 1.5));
    return Math.ceil((raw.value * 1.5) / step) * step;
  });

  const total = $derived(item?.of !== undefined ? 'of' : item?.free !== undefined ? 'free' : '');

  /** "Usato / totale": nessuno, da un sensore che dà il totale, oppure valore + parte libera. */
  function setTotal(mode: string) {
    if (!item) return;
    delete item.of;
    delete item.free;
    if (mode === 'of' || mode === 'free') item[mode] = '';
  }

  /** Fondo scala: vuoto significa "automatico". */
  function setMax(text: string) {
    if (!scaled) return;
    const n = text.trim() === '' ? NaN : Number(text);
    if (Number.isFinite(n)) scaled.max = n;
    else delete scaled.max;
  }

  function setBar(on: boolean) {
    if (!widget) return;
    if (on) widget.bar = true;
    else delete widget.bar;
  }
</script>

<Dialog {title} {onclose} {onremove}>
  {#snippet top()}
    <!-- Come si vede sulla card, con il valore di adesso e il colore che gli spetta. -->
    <div class="preview" class:inline={kind === 'listrow'} aria-label={tr('editor.value.preview')}>
      <span class="plabel">{#if item?.icon}<Icon name={item.icon} />{/if}{preview.label}</span>
      <span class="pval" class:missing={preview.missing} style:color={preview.color}>
        {#if preview.swatch}<i class="swatch" style:background={preview.swatch} title={tr('editor.value.colourNow')}></i>{/if}<Reading parts={preview.parts} />
      </span>
    </div>
  {/snippet}

  {#if kind === 'line' && item}
    <Section title={tr('editor.value.label.section')}>
      <input class="ui-input" type="text" bind:value={item.label} placeholder={tr('editor.value.label.field')} aria-label={tr('editor.value.label.field')} />
      <p class="ui-hint">{tr('editor.value.label.lineHint')}</p>
    </Section>
  {:else if item}
    <Section title={tr('editor.value.label.sectionIcon')}>
      <IconPicker
        value={item.icon}
        onpick={(name) => {
          if (name) item.icon = name;
          else delete item.icon;
        }}
      >
        <input class="ui-input" type="text" bind:value={item.label} placeholder={tr('editor.value.label.field')} aria-label={tr('editor.value.label.field')} />
      </IconPicker>
    </Section>
  {/if}


  <Section title={bars ? tr('editor.value.sensors.bars', { count }) : tr('editor.value.sensors.section')}>
    <SensorList
      ids={target.sensors ?? []}
      {withAgg}
      withEach={!!item && !line}
      agg={target.agg}
      label={item ? item.label : ring ? tr('editor.value.sensors.ringLabel') : tr('editor.value.sensors.widgetLabel')}
      empty={bars ? tr('editor.value.sensors.add') : tr('editor.value.sensors.choose')}
      onchange={(ids, agg) => setSensors(target, ids, agg)}
    />
    {#if bars && widget}<GroupFill w={widget} />{/if}
    {#if !target.sensors?.length}
      <p class="ui-hint warn">{tr('editor.value.sensors.warnNone')}</p>
    {:else if withAgg && target.sensors.length === 1}
      <p class="ui-hint">{item && !line ? tr('editor.value.sensors.hintManyEach') : tr('editor.value.sensors.hintMany')}</p>
    {/if}
  </Section>

  {#if item && kind !== 'line'}
    {#if kind === 'listrow' || total}
      <Section title={tr('editor.value.total.section')}>
        <Field label={tr('editor.value.total.show')}>
          <select class="ui-input" value={total} onchange={(e) => setTotal(e.currentTarget.value)}>
            <option value="">{tr('editor.value.total.no')}</option>
            <option value="of">{tr('editor.value.total.of')}</option>
            <option value="free">{tr('editor.value.total.free')}</option>
          </select>
        </Field>
        {#if total && listed}
          <p class="ui-hint warn">{tr('editor.value.total.warnEach')}</p>
        {/if}
        {#if total}
          <SensorList
            ids={item[total] ? [item[total]!] : []}
            max={1}
            label={total === 'of' ? tr('editor.value.total.ofLabel') : tr('editor.value.total.freeLabel')}
            empty={total === 'of' ? tr('editor.value.total.ofEmpty') : tr('editor.value.total.freeEmpty')}
            onchange={(ids) => (item[total] = ids[0] ?? '')}
          />
        {/if}
      </Section>
    {/if}
  {/if}

  {#if scaled}
    <Section title={tr('editor.value.scale.section')}>
      <div class="scale">
        <input
          class="ui-input"
          type="number"
          value={scaled.max ?? ''}
          placeholder={autoMax !== null ? tr('editor.value.scale.autoWith', { max: autoMax }) : tr('editor.value.scale.auto')}
          aria-label={tr('editor.value.scale.section')}
          oninput={(e) => setMax(e.currentTarget.value)}
        />
        {#if unit}<span class="unit">{unit}</span>{/if}
      </div>
      <p class="ui-hint">
        {#if line}
          {tr('editor.value.scale.hintLine')}
        {:else if ring}
          {tr('editor.value.scale.hintRing')}
        {:else}
          {widget?.type === 'gauge' ? tr('editor.value.scale.hintGauge') : withBar ? tr('editor.value.scale.hintBar') : tr('editor.value.scale.hintBars')}
        {/if}
      </p>
      {#if (line || ring) && scaled.max === undefined && autoMax === null && raw.type}
        <p class="ui-hint warn">{ring ? tr('editor.value.scale.warnRing') : tr('editor.value.scale.warnNone')}</p>
      {/if}
      {#if withBar}
        <Check checked={widget?.bar === true} onchange={setBar}>{tr('editor.value.scale.bar')}</Check>
      {/if}
    </Section>
  {/if}

  {#if (line && item) || ring}
    {@const own = (item ?? ring)!}
    <Section title={ring ? tr('editor.value.ringColour.section') : tr('editor.value.lineColour.section')}>
      <Swatches
        value={own.color}
        onpick={(color) => validColor(color) && (own.color = color.toLowerCase())}
        onclear={() => delete own.color}
        clearLabel={ring ? tr('editor.value.ringColour.clear') : tr('editor.value.lineColour.clear')}
      />
    </Section>
  {/if}

  <Section title={tr('editor.value.colour.section')}>
    <Thresholds w={target} {scaleMax} {unit} row={!!item || !!ring} rest={line || ring ? ownColor : undefined} now={raw.value} hint={ring ? tr('editor.thresholds.hintRing') : undefined} />
    {#if listed}
      <p class="ui-hint">{tr('editor.value.colour.hintEach')}</p>
    {/if}
    {#if withBar && widget?.thresholds?.length && !widget.bar && !widget.colorValue}
      <p class="ui-hint warn">{tr('editor.value.colour.warnHidden')}</p>
    {/if}
  </Section>
</Dialog>

<style>
  /* L'anteprima ha l'aspetto della card: etichetta sopra e valore sotto, oppure affiancati (riga di elenco). */
  .preview {
    display: flex;
    flex-direction: column;
    gap: 2px;
    padding: 14px 18px;
    border-radius: 14px;
    border: 1px solid var(--border);
    background: var(--surface, #1c1c1c);
    white-space: nowrap;
  }
  .preview.inline {
    flex-direction: row;
    align-items: baseline;
    justify-content: space-between;
    gap: 16px;
  }
  .plabel {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    color: var(--ink-2);
    font-size: 15px;
  }
  .plabel :global(.icon) {
    margin-right: 0.35em;
    vertical-align: -0.2em;
  }
  .pval {
    font-size: 28px;
    font-weight: 600;
    line-height: 1.15;
    font-variant-numeric: tabular-nums;
  }
  .pval.missing {
    color: var(--ink-2);
  }
  .swatch {
    display: inline-block;
    width: 0.42em;
    height: 0.42em;
    margin-right: 0.35em;
    border-radius: 50%;
    vertical-align: 0.12em;
  }
  .scale {
    display: flex;
    align-items: center;
    gap: 8px;
  }
  .unit {
    flex: none;
    color: var(--ink-2);
    font-size: 12px;
  }
</style>
