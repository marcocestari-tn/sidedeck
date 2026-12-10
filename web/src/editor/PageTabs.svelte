<script lang="ts">
  import { tr } from '../lib/i18n';
  import { MAX_PAGES, pageName, type Layout } from '../lib/layout';
  import Glyph from './ui/Glyph.svelte';
  import IconButton from './ui/IconButton.svelte';

  // Le pagine della dashboard aperta: una scheda per pagina, ognuna con la matita che apre la sua finestra
  // (nome, eliminazione). Sul dispositivo si scorrono di lato, nell'ordine delle schede.
  let {
    doc,
    index,
    onshow,
    onedit,
    onadd,
  }: {
    doc: Layout;
    /** Il posto della pagina aperta. */
    index: number;
    onshow: (id: string) => void;
    onedit: (id: string) => void;
    onadd: () => void;
  } = $props();
</script>

<div class="pagebar" role="tablist" aria-label={tr('editor.tabs.label')}>
  {#each doc.pages as p, i (p.id)}
    {@const name = pageName(p, i)}
    <div class="tab" class:on={i === index}>
      <button class="open" role="tab" aria-selected={i === index} onclick={() => onshow(p.id)}>{name}</button>
      <button class="edit" aria-label={tr('editor.tabs.editLabel', { name })} title={tr('editor.tabs.editHint')} onclick={() => onedit(p.id)}><Glyph name="pencil" size={13} /></button>
    </div>
  {/each}
  <IconButton
    icon="plus"
    small
    label={tr('editor.tabs.add')}
    title={doc.pages.length >= MAX_PAGES ? tr('editor.tabs.maxPages', { max: MAX_PAGES }) : tr('editor.tabs.addHint')}
    disabled={doc.pages.length >= MAX_PAGES}
    onclick={onadd}
  />
</div>

<style>
  .pagebar {
    flex: none;
    display: flex;
    align-items: center;
    gap: 4px;
    padding: 8px 12px;
    background: #131313;
    border-bottom: 1px solid var(--border);
    overflow-x: auto;
    scrollbar-width: none;
  }
  /* La scheda: il nome apre la pagina, la matita la sua finestra. */
  .tab {
    flex: none;
    display: flex;
    align-items: center;
    height: 30px;
    border-radius: 8px;
    border: 1px solid transparent;
    color: var(--ink-2);
  }
  .tab.on {
    background: #262626;
    border-color: var(--border);
    color: var(--ink);
  }
  .tab button {
    height: 100%;
    border: 0;
    background: none;
    color: inherit;
    cursor: pointer;
  }
  .open {
    max-width: 180px;
    padding: 0 4px 0 12px;
    border-radius: 7px 0 0 7px;
    font-size: 13px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .edit {
    display: grid;
    place-items: center;
    width: 28px;
    padding: 0;
    border-radius: 0 7px 7px 0;
    opacity: 0.55;
  }
  .tab:hover,
  .edit:hover {
    color: var(--ink);
    opacity: 1;
  }
  .tab button:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: -2px;
  }
</style>
