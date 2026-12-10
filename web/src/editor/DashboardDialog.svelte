<script lang="ts">
  import type { Layout } from '../lib/layout';
  import { applyGrid, canDouble, canHalve, doubleGrid, fitGrid, GRID_MAX, halveGrid, misfit } from '../lib/layoutOps';
  import Button from './ui/Button.svelte';
  import Dialog from './ui/Dialog.svelte';
  import Field from './ui/Field.svelte';
  import Section from './ui/Section.svelte';
  import Setting from './ui/Setting.svelte';
  import Switch from './ui/Switch.svelte';
  import { tr } from '../lib/i18n';

  // «Personalizza dashboard»: la dashboard di un dispositivo per intero. Nome, verso dello schermo, vibrazione al
  // tocco, griglia, spazi e ritorno a quella predefinita.
  // Si apre dal pannello di destra, sopra la galleria. Ogni modifica vale subito, come nel resto dell'editor.

  let {
    doc,
    screen,
    owner,
    onreset,
    onclose,
    say,
  }: {
    doc: Layout;
    /** Lo spazio dei widget sullo schermo del dispositivo, nel verso della dashboard. */
    screen: { w: number; h: number };
    /** Di chi è questa dashboard: questo PC oppure un dispositivo abbinato. */
    owner: { key: string; name: string };
    /** Rimette la dashboard predefinita. */
    onreset: () => void;
    onclose: () => void;
    say: (text: string) => void;
  } = $props();

  let confirmReset = $state(false);

  function setGrid(key: 'cols' | 'rows', el: HTMLInputElement) {
    const n = Math.round(Number(el.value));
    if (!Number.isFinite(n) || n < 1 || n > GRID_MAX) {
      el.value = String(doc.grid[key]);
      say(tr('editor.dashboard.gridRange', { max: GRID_MAX }));
      return;
    }
    if (n === doc.grid[key]) return;
    const moved = applyGrid(doc, key === 'cols' ? n : doc.grid.cols, key === 'rows' ? n : doc.grid.rows);
    if (moved > 0) say(tr('editor.dashboard.moved', { count: moved }));
  }

  function setOrientation(value: string) {
    if (value === 'landscape' || value === 'portrait') doc.orientation = value;
    else delete doc.orientation;
  }

  function setHaptics(on: boolean) {
    if (on) doc.haptics = true;
    else delete doc.haptics;
  }

  /** Colonne, righe e spazi adatti allo schermo del dispositivo: i widget che non ci stanno più vanno nell'appoggio. */
  function fit() {
    const g = fitGrid(doc.grid, screen);
    doc.grid.gap = g.gap;
    doc.grid.padding = g.padding;
    const moved = applyGrid(doc, g.cols, g.rows);
    say(moved === 0 ? tr('editor.dashboard.fitted', { cols: g.cols, rows: g.rows }) : tr('editor.dashboard.fittedMoved', { cols: g.cols, rows: g.rows, count: moved }));
  }

  /** Griglia più fitta o meno fitta senza spostare niente: i widget restano identici sullo schermo. */
  function rescaleGrid(finer: boolean) {
    if (finer ? !canDouble(doc) : !canHalve(doc)) return;
    if (finer) doubleGrid(doc);
    else halveGrid(doc);
    say(tr('editor.dashboard.rescaled', { cols: doc.grid.cols, rows: doc.grid.rows }));
  }

  function setSpacing(key: 'gap' | 'padding', el: HTMLInputElement) {
    const n = Math.round(Number(el.value));
    if (!Number.isFinite(n) || n < 0 || n > 64) {
      el.value = String(doc.grid[key]);
      say(tr('editor.dashboard.spacingRange'));
      return;
    }
    if (n === doc.grid[key]) return;
    doc.grid[key] = n;
  }
</script>

<Dialog title={tr('editor.dashboard.title', { name: owner.name })} {onclose}>
<Section>
  <div class="cols">
    <Field label={tr('editor.dashboard.name')}>
      <input class="ui-input" type="text" bind:value={doc.name} placeholder={tr('editor.dashboard.namePlaceholder')} />
    </Field>
    <Field label={tr('editor.dashboard.orientation')}>
      <select class="ui-input" value={doc.orientation ?? ''} onchange={(e) => setOrientation(e.currentTarget.value)}>
        <option value="">{tr('editor.dashboard.orientationAuto')}</option>
        <option value="landscape">{tr('editor.dashboard.orientationLandscape')}</option>
        <option value="portrait">{tr('editor.dashboard.orientationPortrait')}</option>
      </select>
    </Field>
  </div>
  {#if doc.orientation}
    <p class="ui-hint">
      {doc.orientation === 'portrait' ? tr('editor.dashboard.orientationHintPortrait') : tr('editor.dashboard.orientationHintLandscape')}
    </p>
  {/if}
</Section>

<Section title={tr('editor.dashboard.buttons')}>
  <Setting title={tr('editor.dashboard.haptics')}>
    {#snippet control()}
      <Switch checked={!!doc.haptics} label={tr('editor.dashboard.hapticsLabel')} onchange={setHaptics} />
    {/snippet}
    {tr('editor.dashboard.hapticsHint')}
  </Setting>
</Section>

<Section title={tr('editor.dashboard.grid')}>
  {#if misfit(doc.grid, screen)}
    {@const g = fitGrid(doc.grid, screen)}
    <p class="ui-hint warn">
      {screen.h > screen.w ? tr('editor.dashboard.misfitTall', { w: screen.w, h: screen.h }) : tr('editor.dashboard.misfitWide', { w: screen.w, h: screen.h })}
    </p>
    <Button variant="primary" wide onclick={fit}>{tr('editor.dashboard.fit', { cols: g.cols, rows: g.rows })}</Button>
  {/if}
  <div class="cols">
    <Field label={tr('editor.dashboard.cols')}>
      <input class="ui-input" type="number" min="1" max={GRID_MAX} value={doc.grid.cols} onchange={(e) => setGrid('cols', e.currentTarget)} />
    </Field>
    <Field label={tr('editor.dashboard.rows')}>
      <input class="ui-input" type="number" min="1" max={GRID_MAX} value={doc.grid.rows} onchange={(e) => setGrid('rows', e.currentTarget)} />
    </Field>
  </div>
  <div class="cols">
    <Button disabled={!canDouble(doc)} onclick={() => rescaleGrid(true)} title={tr('editor.dashboard.finerTitle')}>{tr('editor.dashboard.finer')}</Button>
    <Button disabled={!canHalve(doc)} onclick={() => rescaleGrid(false)} title={tr('editor.dashboard.coarserTitle')}>{tr('editor.dashboard.coarser')}</Button>
  </div>
  <p class="ui-hint">{tr('editor.dashboard.gridHint')}</p>
</Section>

<Section title={tr('editor.dashboard.spacing')}>
  <div class="cols">
    <Field label={tr('editor.dashboard.gap')}>
      <input class="ui-input" type="number" min="0" max="64" value={doc.grid.gap} onchange={(e) => setSpacing('gap', e.currentTarget)} />
    </Field>
    <Field label={tr('editor.dashboard.padding')}>
      <input class="ui-input" type="number" min="0" max="64" value={doc.grid.padding} onchange={(e) => setSpacing('padding', e.currentTarget)} />
    </Field>
  </div>
</Section>

<Section title={tr('editor.dashboard.defaultSection')}>
  {#if confirmReset}
    <p class="ui-hint">{tr('editor.dashboard.resetHint')}</p>
    <div class="cols">
      <Button variant="danger" onclick={() => { confirmReset = false; onreset(); }}>{tr('editor.dashboard.resetYes')}</Button>
      <Button onclick={() => (confirmReset = false)}>{tr('editor.dashboard.resetNo')}</Button>
    </div>
  {:else}
    <Button icon="reset" wide onclick={() => (confirmReset = true)}>{tr('editor.dashboard.reset')}</Button>
  {/if}
</Section>
</Dialog>

<style>
  .cols {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 10px;
    align-items: end;
  }
</style>
