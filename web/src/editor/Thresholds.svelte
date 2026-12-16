<script lang="ts">
  import { tr } from '../lib/i18n';
  import Rich from '../lib/Rich.svelte';
  import type { Threshold } from '../lib/layout';
  import { rawText } from '../lib/format';
  import { PALETTE, validColor } from '../lib/thresholds';
  import Button from './ui/Button.svelte';
  import Swatches from './ui/Swatches.svelte';
  import Check from './ui/Check.svelte';
  import IconButton from './ui/IconButton.svelte';

  /** Chi porta le soglie: un widget, oppure una sua riga (dettaglio sotto l'indicatore, riga di un elenco). */
  type Target = { thresholds?: Threshold[]; colorValue?: boolean };

  let {
    w,
    scaleMax,
    unit = '',
    row = false,
    rest,
    now,
    hint,
  }: {
    w: Target;
    /** Fondo scala del valore: serve solo a proporre un numero sensato per le soglie nuove. */
    scaleMax: number;
    /** Unità in cui si scrivono i limiti: quella del sensore, non quella mostrata sulla card. */
    unit?: string;
    /** Le soglie sono di una riga: il colore va sempre sul suo numero, quindi niente «Colora anche il numero». */
    row?: boolean;
    /** Il colore proposto per la fascia senza limite, quando non è quello di sempre: quello di una linea di un grafico. */
    rest?: string;
    /** Quanto vale adesso, nella stessa unità dei limiti: aiuta a scegliere i numeri. */
    now?: number | null;
    /** Il suggerimento da mostrare finché non ci sono soglie, quando quello di sempre non dice la cosa giusta. */
    hint?: string;
  } = $props();

  // Nel layout le soglie stanno in ordine: prima quelle "fino a", in fondo quella senza limite ("oltre").
  const list = $derived(w.thresholds ?? []);
  const limited = $derived(list.filter((t) => t.to !== undefined));
  let openRow = $state<number | null>(null);

  // Il colore "di sempre", proposto per la fascia senza limite: il blu di archi e barre per un widget,
  // il bianco del testo per il numero di una riga.
  const DEFAULT = $derived(rest ?? (row ? PALETTE[7].color : PALETTE[4].color));

  function nextColor(): string {
    const used = new Set(list.map((t) => t.color.toLowerCase()));
    return (PALETTE.find((p) => !used.has(p.color)) ?? PALETTE[0]).color;
  }

  function add() {
    const max = Number.isFinite(scaleMax) && scaleMax > 0 ? scaleMax : 100;
    if (!list.length) {
      // Prima soglia: "fino a 60% del fondo scala → verde", tutto il resto col colore di sempre.
      w.thresholds = [{ to: Math.round(max * 0.6), color: PALETTE[0].color }, { color: DEFAULT }];
      return;
    }
    const last = limited.length ? limited[limited.length - 1].to! : 0;
    const to = last < max ? Math.round((last + max) / 2) : last + 10;
    const open = list.find((t) => t.to === undefined);
    w.thresholds = [...limited, { to, color: nextColor() }, ...(open ? [open] : [])];
  }

  function remove(i: number) {
    const rest = list.filter((_, k) => k !== i);
    // Senza più nessun "fino a" le soglie non hanno senso: si torna al colore normale.
    if (rest.some((t) => t.to !== undefined)) w.thresholds = rest;
    else {
      delete w.thresholds;
      delete w.colorValue;
    }
    openRow = null;
  }

  function setTo(t: Threshold, el: HTMLInputElement) {
    const n = Number(el.value);
    if (el.value.trim() === '' || !Number.isFinite(n)) {
      el.value = String(t.to ?? '');
      return;
    }
    t.to = n;
  }

  /** A fine modifica le soglie tornano in ordine crescente (non mentre si scrive: le righe salterebbero). */
  function reorder() {
    const open = list.find((t) => t.to === undefined);
    const ordered = [...limited].sort((a, b) => a.to! - b.to!);
    if (ordered.some((t, i) => t !== limited[i])) w.thresholds = [...ordered, ...(open ? [open] : [])];
  }

  function toggleBlink(t: Threshold) {
    if (t.blink) delete t.blink;
    else t.blink = true;
  }

  function setColorValue(on: boolean) {
    if (on) w.colorValue = true;
    else delete w.colorValue;
  }

  function setColor(t: Threshold, color: string) {
    if (validColor(color)) t.color = color.toLowerCase();
  }
</script>

<div class="thresholds">
  {#each list as t, i (i)}
    <div class="band">
      <!-- Come nelle altre righe dell'editor: la X rossa che toglie sta a sinistra. La fascia "oltre" non si toglie. -->
      {#if t.to !== undefined}
        <IconButton icon="x" tone="remove" small label={tr('editor.thresholds.remove')} onclick={() => remove(i)} />
        <span class="lead">{tr('editor.thresholds.upTo')}</span>
        <input class="ui-input" type="number" value={t.to} aria-label={tr('editor.thresholds.limit')} oninput={(e) => setTo(t, e.currentTarget)} onchange={reorder} />
        {#if unit}<span class="unit">{unit}</span>{/if}
      {:else}
        <span class="ghost"></span>
        <span class="lead grow">{tr('editor.thresholds.above')}</span>
      {/if}
      <span class="arrow" aria-hidden="true">→</span>
      <button class="chip" style:background={t.color} aria-label={tr('editor.thresholds.pickColour')} aria-expanded={openRow === i} onclick={() => (openRow = openRow === i ? null : i)}></button>
      <IconButton
        icon="bell"
        tone="warn"
        small
        pressed={!!t.blink}
        label={tr('editor.thresholds.blink')}
        title={t.blink ? tr('editor.thresholds.blinkOn') : tr('editor.thresholds.blinkOff')}
        onclick={() => toggleBlink(t)}
      />
    </div>
    {#if openRow === i}
      <Swatches value={t.color} onpick={(color) => setColor(t, color)} ondone={() => (openRow = null)} />
    {/if}
  {/each}

  <Button variant="dashed" icon="plus" wide onclick={add}>{list.length ? tr('editor.thresholds.add') : tr('editor.thresholds.addFirst')}</Button>
  {#if list.length}
    {#if !row}
      <Check checked={!!w.colorValue} onchange={setColorValue}>{tr('editor.thresholds.colourValue')}</Check>
    {/if}
    {#if now !== null && now !== undefined}
      <p class="ui-hint"><Rich key="editor.thresholds.now" params={{ value: `${rawText(now)}${unit ? ` ${unit}` : ''}` }} /></p>
    {/if}
    <p class="ui-hint">{tr('editor.thresholds.bellHint')}</p>
  {:else}
    <p class="ui-hint">{hint ? hint : row && !rest ? tr('editor.thresholds.hintNumber') : rest ? tr('editor.thresholds.hintLine') : tr('editor.thresholds.hintColour')}</p>
  {/if}
</div>

<style>
  .thresholds {
    display: flex;
    flex-direction: column;
    gap: 8px;
  }
  .band {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 36px;
  }
  .ghost {
    flex: none;
    width: 30px;
  }
  .lead {
    flex: none;
    width: 44px;
    color: var(--ink-2);
    font-size: 13px;
  }
  .lead.grow {
    flex: 1;
    width: auto;
  }
  .band .ui-input {
    flex: 1;
    width: auto;
  }
  .unit {
    flex: none;
    color: var(--ink-2);
    font-size: 12px;
  }
  .arrow {
    flex: none;
    color: var(--ink-2);
  }
  .chip {
    flex: none;
    width: 44px;
    height: 30px;
    border-radius: 8px;
    border: 2px solid rgba(255, 255, 255, 0.16);
    cursor: pointer;
  }
  .chip:hover,
  .chip[aria-expanded='true'] {
    border-color: rgba(255, 255, 255, 0.55);
  }
  .chip:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
