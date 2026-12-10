<script lang="ts">
  import type { Layout } from '../lib/layout';
  import { applyGrid, canDouble, canHalve, doubleGrid, fitGrid, GRID_MAX, halveGrid, misfit } from '../lib/layoutOps';
  import Button from './ui/Button.svelte';
  import Dialog from './ui/Dialog.svelte';
  import Field from './ui/Field.svelte';
  import Section from './ui/Section.svelte';
  import Setting from './ui/Setting.svelte';
  import Switch from './ui/Switch.svelte';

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
      say(`Per la griglia vanno bene da 1 a ${GRID_MAX} blocchi.`);
      return;
    }
    if (n === doc.grid[key]) return;
    const moved = applyGrid(doc, key === 'cols' ? n : doc.grid.cols, key === 'rows' ? n : doc.grid.rows);
    if (moved > 0) say(moved === 1 ? `1 widget non ci sta più: lo trovi nell'appoggio.` : `${moved} widget non ci stanno più: li trovi nell'appoggio.`);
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
    const grid = `Griglia a ${g.cols} × ${g.rows} blocchi.`;
    say(moved === 0 ? grid : moved === 1 ? `${grid} 1 widget non ci sta più: lo trovi nell'appoggio.` : `${grid} ${moved} widget non ci stanno più: li trovi nell'appoggio.`);
  }

  /** Griglia più fitta o meno fitta senza spostare niente: i widget restano identici sullo schermo. */
  function rescaleGrid(finer: boolean) {
    if (finer ? !canDouble(doc) : !canHalve(doc)) return;
    if (finer) doubleGrid(doc);
    else halveGrid(doc);
    say(`Griglia a ${doc.grid.cols} × ${doc.grid.rows} blocchi: i widget sono rimasti dov'erano.`);
  }

  function setSpacing(key: 'gap' | 'padding', el: HTMLInputElement) {
    const n = Math.round(Number(el.value));
    if (!Number.isFinite(n) || n < 0 || n > 64) {
      el.value = String(doc.grid[key]);
      say('Vanno bene da 0 a 64 pixel.');
      return;
    }
    if (n === doc.grid[key]) return;
    doc.grid[key] = n;
  }
</script>

<Dialog title={`Dashboard di «${owner.name}»`} {onclose}>
<Section>
  <div class="cols">
    <Field label="Nome">
      <input class="ui-input" type="text" bind:value={doc.name} placeholder="Senza nome" />
    </Field>
    <Field label="Verso dello schermo">
      <select class="ui-input" value={doc.orientation ?? ''} onchange={(e) => setOrientation(e.currentTarget.value)}>
        <option value="">Segue il dispositivo</option>
        <option value="landscape">Orizzontale</option>
        <option value="portrait">Verticale</option>
      </select>
    </Field>
  </div>
  {#if doc.orientation}
    <p class="ui-hint">
      Resta in {doc.orientation === 'portrait' ? 'verticale' : 'orizzontale'} anche ruotando il dispositivo, dove il dispositivo lo permette; l'anteprima qui è in quel verso.
    </p>
  {/if}
</Section>

<Section title="Pulsanti">
  <Setting title="Vibrazione al tocco">
    {#snippet control()}
      <Switch checked={!!doc.haptics} label="Vibrazione al tocco dei pulsanti" onchange={setHaptics} />
    {/snippet}
    Quando tocchi un pulsante il dispositivo fa una piccola vibrazione; ne fa due se il PC non riesce a eseguirlo. La fanno i telefoni e i
    tablet Android che hanno la vibrazione accesa: sugli altri dispositivi non cambia niente.
  </Setting>
</Section>

<Section title="Griglia">
  {#if misfit(doc.grid, screen)}
    {@const g = fitGrid(doc.grid, screen)}
    <p class="ui-hint warn">
      Su questo schermo ({screen.w} × {screen.h}) i blocchi di questa griglia vengono molto {screen.h > screen.w ? 'stretti e alti' : 'larghi e bassi'}: è
      fatta per uno schermo nell'altro verso.
    </p>
    <Button variant="primary" wide onclick={fit}>Adatta la griglia allo schermo: {g.cols} × {g.rows}</Button>
  {/if}
  <div class="cols">
    <Field label="Colonne">
      <input class="ui-input" type="number" min="1" max={GRID_MAX} value={doc.grid.cols} onchange={(e) => setGrid('cols', e.currentTarget)} />
    </Field>
    <Field label="Righe">
      <input class="ui-input" type="number" min="1" max={GRID_MAX} value={doc.grid.rows} onchange={(e) => setGrid('rows', e.currentTarget)} />
    </Field>
  </div>
  <div class="cols">
    <Button disabled={!canDouble(doc)} onclick={() => rescaleGrid(true)} title="Il doppio dei blocchi: ogni widget resta identico, ma si sposta e si ridimensiona a mezzi passi">Griglia più fitta</Button>
    <Button disabled={!canHalve(doc)} onclick={() => rescaleGrid(false)} title="La metà dei blocchi: si può solo se nessun widget è su un mezzo passo">Griglia meno fitta</Button>
  </div>
  <p class="ui-hint">La griglia e gli spazi sono gli stessi per tutte le pagine. Con più blocchi i widget si spostano e si ridimensionano a passi più piccoli. «Più fitta» e «meno fitta» lasciano tutto com'è sullo schermo; cambiando i numeri a mano i widget restano negli stessi blocchi e quindi cambiano misura.</p>
</Section>

<Section title="Spazi">
  <div class="cols">
    <Field label="Spazio tra i widget (px)">
      <input class="ui-input" type="number" min="0" max="64" value={doc.grid.gap} onchange={(e) => setSpacing('gap', e.currentTarget)} />
    </Field>
    <Field label="Margine dal bordo (px)">
      <input class="ui-input" type="number" min="0" max="64" value={doc.grid.padding} onchange={(e) => setSpacing('padding', e.currentTarget)} />
    </Field>
  </div>
</Section>

<Section title="Dashboard predefinita">
  {#if confirmReset}
    <p class="ui-hint">La dashboard attuale viene sostituita da quella predefinita e non si recupera: per tenerla, salva prima un backup (Impostazioni, scheda «Backup»).</p>
    <div class="cols">
      <Button variant="danger" onclick={() => { confirmReset = false; onreset(); }}>Sì, ripristina</Button>
      <Button onclick={() => (confirmReset = false)}>No</Button>
    </div>
  {:else}
    <Button icon="reset" wide onclick={() => (confirmReset = true)}>Ripristina la dashboard predefinita</Button>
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
