<script lang="ts">
  import { getContext } from 'svelte';
  import { tr } from '../../lib/i18n';
  import type { Threshold } from '../../lib/layout';
  import Glyph, { type GlyphName } from './Glyph.svelte';
  import Chips from './Chips.svelte';
  import IconButton from './IconButton.svelte';
  import { ROWS, type RowsContext } from './Rows.svelte';

  // La riga dell'editor, uguale ovunque: un sensore scelto, un dettaglio dell'indicatore, una riga di elenco.
  // A sinistra la X rossa che la toglie; al centro nome, descrizione e valore di adesso; a destra la sua azione
  // (la matita che apre la modifica, oppure lo scambio di sensore). In un elenco che si può riordinare (Rows con
  // onmove) davanti a tutto c'è la maniglia per trascinarla: il trascinamento lo gestisce l'elenco.

  let {
    name,
    sub,
    mono = false,
    warn = false,
    value,
    color,
    dim = false,
    bands,
    bandsTitle,
    active,
    onmain,
    mainTitle,
    onremove,
    removeLabel = tr('editor.ui.remove'),
    action,
  }: {
    name: string;
    /** Seconda riga, in piccolo: da dove viene il valore. */
    sub?: string;
    /** Il nome è un identificativo tecnico (sensore che su questo PC non c'è). */
    mono?: boolean;
    /** La descrizione segnala un problema (nessun sensore, sensore assente). */
    warn?: boolean;
    value?: { text: string; unit?: string } | null;
    /** Colore che il valore ha sulla card, se le soglie ne danno uno. */
    color?: string | null;
    /** Il valore non c'è: trattino in grigio. */
    dim?: boolean;
    /** Le fasce di colore della riga, mostrate come pallini. */
    bands?: Threshold[];
    /** Cosa dicono i pallini, quando non sono fasce di valori (il colore di una linea). */
    bandsTitle?: string;
    /** La riga è quella su cui si sta lavorando: il suo elenco di scelta è aperto (true) o chiuso (false). */
    active?: boolean;
    /** Clic sulla riga: di solito la stessa cosa dell'azione a destra. */
    onmain?: () => void;
    mainTitle?: string;
    onremove?: () => void;
    removeLabel?: string;
    action?: { icon: GlyphName; label: string; onclick: () => void };
  } = $props();

  const list = getContext<RowsContext | undefined>(ROWS);
</script>

<li class="row ui-box" class:active class:warn>
  {#if list?.movable}
    <button class="grip" aria-label={tr('editor.ui.moveLabel', { name })} title={tr('editor.ui.moveHint')}>
      <Glyph name="grip" size={14} stroke={2.6} />
    </button>
  {/if}
  {#if onremove}
    <IconButton icon="x" tone="remove" label={removeLabel} onclick={onremove} />
  {/if}
  <button class="main" class:lead={!onremove} onclick={onmain} title={mainTitle} aria-expanded={active} disabled={!onmain}>
    <span class="text">
      <span class="name" class:mono>{name}</span>
      {#if sub}<span class="sub">{sub}</span>{/if}
    </span>
    {#if bands?.length}<Chips {bands} title={bandsTitle} />{/if}
    {#if value}
      <span class="value" class:dim style:color={color ?? null}>{value.text}{#if value.unit}<small>{value.unit}</small>{/if}</span>
    {/if}
  </button>
  {#if action}
    <IconButton icon={action.icon} label={action.label} onclick={action.onclick} />
  {/if}
</li>

<style>
  .row {
    display: flex;
    align-items: center;
    gap: 4px;
    padding: 5px 6px 5px 4px;
    list-style: none;
  }
  .row:hover {
    background: #202020;
    border-color: rgba(255, 255, 255, 0.18);
  }
  .row.active {
    border-color: var(--series-1);
  }
  /* La maniglia per riordinare: discreta finché non ci si passa sopra. Da sola in elenco non serve. */
  .grip {
    flex: none;
    display: grid;
    place-items: center;
    width: 18px;
    height: 32px;
    margin-right: -2px;
    padding: 0;
    border: none;
    border-radius: 6px;
    background: none;
    color: var(--ink-2);
    opacity: 0.55;
    cursor: grab;
    touch-action: none;
  }
  .row:hover .grip,
  .grip:focus-visible {
    opacity: 1;
  }
  .grip:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
  .row:only-child .grip {
    display: none;
  }
  .main {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 10px;
    min-height: 40px;
    padding: 0 6px 0 4px;
    border: none;
    border-radius: 8px;
    background: none;
    color: inherit;
    text-align: left;
    cursor: pointer;
  }
  .main.lead {
    padding-left: 10px;
  }
  .main:disabled {
    cursor: default;
  }
  .text {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
    gap: 1px;
  }
  .name,
  .sub {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .name {
    font-size: 13.5px;
    font-weight: 600;
  }
  .name.mono {
    font-family: ui-monospace, 'Cascadia Mono', Consolas, monospace;
    font-size: 12.5px;
    font-weight: 500;
  }
  .sub {
    color: var(--ink-2);
    font-size: 12px;
  }
  /* Una riga senza sensore sul tablet mostra un trattino: qui si nota subito. */
  .row.warn .sub {
    color: var(--warning);
  }
  .value {
    flex: none;
    font-size: 14px;
    font-weight: 600;
    font-variant-numeric: tabular-nums;
  }
  .value small {
    margin-left: 0.25em;
    color: var(--ink-2);
    font-size: 0.78em;
    font-weight: 400;
  }
  .value.dim {
    color: var(--ink-2);
  }
  .main:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
