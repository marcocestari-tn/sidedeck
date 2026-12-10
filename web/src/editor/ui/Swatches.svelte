<script lang="ts">
  import { tr } from '../../lib/i18n';
  import { PALETTE } from '../../lib/thresholds';

  // La scelta di un colore, uguale ovunque: i colori proposti e, in fondo, «Altro…» per uno qualsiasi.
  // Dove il colore è facoltativo (il vetro di un pulsante) il primo tondo è «nessuno».

  let {
    value,
    onpick,
    ondone,
    onclear,
    clearLabel = tr('editor.ui.noColour'),
  }: {
    /** Il colore scelto (#rrggbb), se c'è. */
    value: string | undefined;
    onpick: (color: string) => void;
    /** Chiamato dopo la scelta di uno dei colori proposti: chi apre l'elenco a richiesta lo richiude da qui. */
    ondone?: () => void;
    /** Se c'è, il colore si può anche togliere. */
    onclear?: () => void;
    clearLabel?: string;
  } = $props();

  const current = $derived(value?.toLowerCase());
</script>

<div class="swatches">
  {#if onclear}
    <button class="sw none" class:on={!current} title={clearLabel} aria-label={clearLabel} onclick={onclear}></button>
  {/if}
  {#each PALETTE as p (p.color)}
    <button
      class="sw"
      class:on={current === p.color}
      style:background={p.color}
      title={p.name}
      aria-label={p.name}
      onclick={() => {
        onpick(p.color);
        ondone?.();
      }}
    ></button>
  {/each}
  <label class="custom" title={tr('editor.ui.customColourHint')}>
    <input type="color" value={value ?? '#338ced'} oninput={(e) => onpick(e.currentTarget.value)} />
    <span>{tr('editor.ui.customColour')}</span>
  </label>
</div>

<style>
  .swatches {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    padding: 10px;
    border-radius: 10px;
    background: #1c1c1c;
    border: 1px solid var(--border);
  }
  .sw {
    width: 28px;
    height: 28px;
    padding: 0;
    border-radius: 50%;
    border: 2px solid transparent;
    cursor: pointer;
  }
  /* Nessun colore: un tondo vuoto, barrato. */
  .sw.none {
    background:
      linear-gradient(135deg, transparent 46%, var(--ink-2) 46%, var(--ink-2) 54%, transparent 54%),
      #2a2a2a;
  }
  .sw:hover {
    border-color: rgba(255, 255, 255, 0.5);
  }
  .sw.on {
    border-color: #fff;
  }
  .custom {
    display: flex;
    align-items: center;
    gap: 6px;
    margin-left: auto;
    color: var(--ink-2);
    font-size: 12px;
    cursor: pointer;
  }
  .custom input {
    width: 28px;
    height: 28px;
    padding: 0;
    border: none;
    border-radius: 6px;
    background: none;
    cursor: pointer;
  }
  .sw:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
