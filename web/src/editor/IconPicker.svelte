<script lang="ts">
  import type { Snippet } from 'svelte';
  import Icon from '../widgets/Icon.svelte';
  import { tr } from '../lib/i18n';
  import { ICONS } from '../lib/widgetTypes';
  import IconButton from './ui/IconButton.svelte';

  // L'icona si sceglie da un pulsante accanto al titolo (di un widget) o all'etichetta (di una riga): l'elenco delle
  // icone si apre solo quando serve.

  let {
    value,
    onpick,
    children,
  }: {
    /** Nome dell'icona scelta; vuoto o assente = nessuna. */
    value: string | undefined;
    onpick: (name: string) => void;
    /** Quello che sta sulla stessa riga del pulsante (il campo del titolo o dell'etichetta). */
    children?: Snippet;
  } = $props();

  let open = $state(false);
  const current = $derived(ICONS.find((i) => i.name === (value ?? '')) ?? ICONS[0]);

  /** Frecce per passare da un'icona all'altra, come in un gruppo di scelte. */
  function onKey(e: KeyboardEvent) {
    if (e.key === 'Escape') {
      // Chiude solo l'elenco, non il pannello.
      e.stopPropagation();
      open = false;
      return;
    }
    const step = e.key === 'ArrowRight' || e.key === 'ArrowDown' ? 1 : e.key === 'ArrowLeft' || e.key === 'ArrowUp' ? -1 : 0;
    if (!step) return;
    e.preventDefault();
    const i = ICONS.indexOf(current);
    const next = ICONS[(i + step + ICONS.length) % ICONS.length];
    onpick(next.name);
    (e.currentTarget as HTMLElement).querySelector<HTMLElement>(`[data-icon="${next.name}"]`)?.focus();
  }
</script>

{#snippet glyph(name: string)}
  {#if name}
    <Icon {name} />
  {:else}
    <!-- Nessuna icona: cerchio barrato. -->
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><circle cx="12" cy="12" r="8" /><path d="m6.5 17.5 11-11" /></svg>
  {/if}
{/snippet}

<div class="picker">
  <div class="line">
    <IconButton label={tr('editor.icons.current', { name: current.label })} expanded={open} onclick={() => (open = !open)}>
      <span class="ico">{@render glyph(current.name)}</span>
    </IconButton>
    {@render children?.()}
  </div>
  {#if open}
    <!-- Il fuoco sta sui singoli pulsanti (uno solo raggiungibile col Tab), non sul gruppo. -->
    <!-- svelte-ignore a11y_no_noninteractive_element_interactions, a11y_interactive_supports_focus -->
    <div class="choices" role="radiogroup" aria-label={tr('editor.icons.label')} onkeydown={onKey}>
      {#each ICONS as ic (ic.name)}
        <button
          class="choice"
          class:on={ic === current}
          role="radio"
          aria-checked={ic === current}
          aria-label={ic.label}
          title={ic.label}
          data-icon={ic.name}
          tabindex={ic === current ? 0 : -1}
          onclick={() => {
            onpick(ic.name);
            open = false;
          }}
        >
          {@render glyph(ic.name)}
        </button>
      {/each}
    </div>
  {/if}
</div>

<style>
  .picker {
    display: flex;
    flex-direction: column;
    gap: 8px;
  }
  .line {
    display: flex;
    gap: 8px;
    min-width: 0;
  }
  /* Il campo sta sulla riga del pulsante e prende lo spazio che resta. */
  .line > :global(.ui-input) {
    flex: 1;
    width: auto;
  }
  .ico {
    display: grid;
    font-size: 17px;
  }
  .choices {
    display: grid;
    grid-template-columns: repeat(6, minmax(0, 1fr));
    gap: 6px;
  }
  .choice {
    display: grid;
    place-items: center;
    height: 38px;
    padding: 0;
    border-radius: 9px;
    border: 1px solid var(--border);
    background: #222;
    color: var(--ink-2);
    font-size: 17px;
    cursor: pointer;
  }
  .ico :global(svg),
  .choice :global(svg) {
    width: 1.15em;
    height: 1.15em;
  }
  .choice:hover {
    background: #2b2b2b;
    color: var(--ink);
  }
  .choice.on {
    border-color: var(--series-1);
    background: rgba(51, 140, 237, 0.16);
    color: var(--ink);
    box-shadow: inset 0 0 0 1px var(--series-1);
  }
  .choice:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
