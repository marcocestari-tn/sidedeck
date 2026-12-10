<script lang="ts">
  import type { Snippet } from 'svelte';
  import Glyph, { type GlyphName } from './Glyph.svelte';

  // Pulsante con testo (e icona facoltativa) dell'editor.

  let {
    variant = 'plain',
    icon,
    wide = false,
    small = false,
    confirm,
    title,
    label,
    disabled = false,
    expanded,
    onclick,
    children,
  }: {
    /** primary: l'azione principale; danger: cancella qualcosa; dashed: «aggiungi» in fondo a un elenco. */
    variant?: 'plain' | 'primary' | 'danger' | 'dashed';
    icon?: GlyphName;
    /** Largo quanto il contenitore. */
    wide?: boolean;
    /** Più basso, per stare dentro una riga. */
    small?: boolean;
    /** Per quello che poi non si recupera: il primo clic chiede conferma (rosso pieno, con questo testo), il secondo esegue. */
    confirm?: string;
    title?: string;
    /** Nome per chi usa uno screen reader, quando il testo può sparire (finestre strette). */
    label?: string;
    disabled?: boolean;
    expanded?: boolean;
    onclick: (e: MouseEvent) => void;
    children: Snippet;
  } = $props();

  let armed = $state(false);
  let timer: ReturnType<typeof setTimeout> | undefined;

  function click(e: MouseEvent) {
    clearTimeout(timer);
    if (confirm && !armed) {
      armed = true;
      // Senza il secondo clic, dopo qualche secondo torna com'era.
      timer = setTimeout(() => (armed = false), 4000);
      return;
    }
    armed = false;
    onclick(e);
  }
</script>

<button class="btn {variant}" class:wide class:small class:armed {title} aria-label={armed ? undefined : label} {disabled} aria-expanded={expanded} onclick={click}>
  {#if icon}<Glyph name={icon} size={small ? 14 : 16} />{/if}
  {#if armed}{confirm}{:else}{@render children()}{/if}
</button>

<style>
  .btn {
    flex: none;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 7px;
    min-width: 0;
    height: 36px;
    padding: 0 12px;
    border-radius: 9px;
    border: 1px solid var(--border);
    background: #222;
    color: var(--ink);
    font-size: 13px;
    white-space: nowrap;
    cursor: pointer;
  }
  .btn.small {
    height: 30px;
    padding: 0 10px;
    border-radius: 8px;
    font-size: 12.5px;
  }
  .btn:hover {
    background: #2b2b2b;
  }
  .btn.wide {
    width: 100%;
  }
  .btn:disabled {
    opacity: 0.45;
    cursor: default;
  }
  .btn:disabled:hover {
    background: #222;
  }
  .primary {
    border-color: transparent;
    background: var(--series-1);
    color: #fff;
    font-weight: 600;
  }
  .primary:hover,
  .primary:disabled:hover {
    background: #4a9bf0;
  }
  /* Le azioni che cancellano si riconoscono dal rosso, prima ancora di leggere. */
  .danger {
    border-color: color-mix(in srgb, var(--critical) 55%, transparent);
    background: color-mix(in srgb, var(--critical) 16%, #222);
    color: #ff9c9c;
  }
  .danger:hover {
    border-color: var(--critical);
    background: color-mix(in srgb, var(--critical) 30%, #222);
    color: #ffc2c2;
  }
  .danger.armed,
  .danger.armed:hover {
    border-color: var(--critical);
    background: color-mix(in srgb, var(--critical) 45%, #222);
    color: #fff;
  }
  .dashed {
    border: 1px dashed rgba(255, 255, 255, 0.2);
    background: none;
    color: var(--ink-2);
  }
  .dashed:hover {
    background: #222;
    color: var(--ink);
  }
  .btn:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
