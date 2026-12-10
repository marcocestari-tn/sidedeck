<script lang="ts">
  import type { Snippet } from 'svelte';
  import Glyph, { type GlyphName } from './Glyph.svelte';

  // Pulsante quadrato con una sola icona. "remove" è la X rossa di «togli»: uguale ovunque.

  let {
    icon,
    label,
    title,
    tone = 'plain',
    small = false,
    pressed,
    expanded,
    disabled = false,
    onclick,
    children,
  }: {
    /** Icona a tratto dell'editor. In alternativa, il contenuto (per esempio l'icona di un widget). */
    icon?: GlyphName;
    /** Nome per chi usa uno screen reader; è anche il suggerimento, se non ce n'è uno più lungo. */
    label: string;
    title?: string;
    /** plain: pulsante normale; remove: X rossa senza bordo; warn: acceso in giallo quando è premuto. */
    tone?: 'plain' | 'remove' | 'warn';
    small?: boolean;
    pressed?: boolean;
    expanded?: boolean;
    disabled?: boolean;
    onclick: (e: MouseEvent) => void;
    children?: Snippet;
  } = $props();
</script>

<button class="iconbtn {tone}" class:small class:on={pressed || expanded} aria-label={label} title={title ?? label} aria-pressed={pressed} aria-expanded={expanded} {disabled} {onclick}>
  {#if children}{@render children()}{:else if icon}<Glyph name={icon} size={small ? 15 : 16} />{/if}
</button>

<style>
  .iconbtn {
    flex: none;
    display: grid;
    place-items: center;
    width: 36px;
    height: 36px;
    padding: 0;
    border-radius: 9px;
    border: 1px solid var(--border);
    background: #222;
    color: var(--ink);
    cursor: pointer;
  }
  .iconbtn.small {
    width: 30px;
    height: 30px;
    border-radius: 8px;
  }
  .iconbtn:hover:not(:disabled) {
    background: #2b2b2b;
  }
  .iconbtn:disabled {
    opacity: 0.4;
    cursor: default;
  }
  .plain.on {
    border-color: rgba(255, 255, 255, 0.4);
  }
  /* Togli: rosso tenue a riposo (in un elenco lungo non deve gridare), pieno quando ci si passa sopra. */
  .remove {
    border-color: transparent;
    background: none;
    color: color-mix(in srgb, var(--critical) 78%, var(--ink-2));
  }
  .remove:hover {
    background: color-mix(in srgb, var(--critical) 22%, transparent);
    color: #ff8f8f;
  }
  .warn {
    color: var(--ink-2);
  }
  .warn:hover {
    color: var(--ink);
  }
  .warn.on {
    border-color: var(--warning);
    background: rgba(251, 179, 21, 0.14);
    color: var(--warning);
  }
  .iconbtn:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 1px;
  }
</style>
