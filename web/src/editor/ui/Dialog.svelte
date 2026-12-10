<script lang="ts">
  import { onMount, type Snippet } from 'svelte';
  import { tr } from '../../lib/i18n';
  import Button from './Button.svelte';
  import IconButton from './IconButton.svelte';

  // La finestra dell'editor: titolo e chiusura in alto, contenuto che scorre, e (dove si modifica qualcosa)
  // «Fatto» in fondo. Ogni modifica vale subito, come nel resto dell'editor: «Fatto» chiude soltanto.

  let {
    title,
    onclose,
    width = 480,
    footer = true,
    flush = false,
    onremove,
    removeText = tr('editor.ui.remove'),
    removeConfirm,
    top,
    children,
  }: {
    title: string;
    onclose: () => void;
    /** Larghezza massima, in pixel. */
    width?: number;
    /** Con la riga in fondo («Fatto», ed eventualmente il pulsante che toglie). */
    footer?: boolean;
    /** Il contenuto si dispone da sé (schede di lato): niente margini né scorrimento della finestra. */
    flush?: boolean;
    /** Se c'è, in fondo a sinistra compare il pulsante rosso che toglie quello che si sta modificando. */
    onremove?: () => void;
    /** Cosa dice quel pulsante, e (per ciò che è meglio non togliere per sbaglio) il testo del secondo clic di conferma. */
    removeText?: string;
    removeConfirm?: string;
    /** Sta fermo sopra il contenuto che scorre (un'anteprima). */
    top?: Snippet;
    children: Snippet;
  } = $props();

  const id = `finestra-${Math.random().toString(36).slice(2, 8)}`;
  let dialog: HTMLDialogElement;
  onMount(() => dialog.showModal());
</script>

<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
<dialog bind:this={dialog} style:--w="{width}px" {onclose} onclick={(e) => e.target === dialog && dialog.close()} aria-labelledby={id}>
  <div class="sheet">
    <header class:flush>
      <h2 {id}>{title}</h2>
      <IconButton icon="x" label={tr('common.close')} onclick={() => dialog.close()} />
    </header>
    {#if top}<div class="top">{@render top()}</div>{/if}
    <div class={flush ? 'fill' : 'scroll'} class:last={!footer}>{@render children()}</div>
    {#if footer}
      <footer>
        {#if onremove}
          <Button variant="danger" icon="trash" confirm={removeConfirm} onclick={onremove}>{removeText}</Button>
        {:else}
          <span></span>
        {/if}
        <Button variant="primary" onclick={() => dialog.close()}>{tr('common.done')}</Button>
      </footer>
    {/if}
  </div>
</dialog>

<style>
  dialog {
    width: min(var(--w), calc(100vw - 32px));
    max-height: calc(100vh - 32px);
    /* Dove la barra del browser accorcia la finestra (tablet), 100vh è più alto di quello che si vede. */
    max-height: calc(100dvh - 32px);
    padding: 0;
    border: 1px solid var(--border);
    border-radius: 18px;
    background: #171717;
    color: var(--ink);
    box-shadow: 0 30px 90px rgba(0, 0, 0, 0.7);
    overflow: hidden;
    user-select: text;
  }
  dialog[open] {
    display: flex;
  }
  dialog::backdrop {
    background: rgba(0, 0, 0, 0.62);
  }
  .sheet {
    flex: 1;
    min-width: 0;
    min-height: 0;
    display: flex;
    flex-direction: column;
  }
  header {
    flex: none;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
    padding: 18px 20px 14px;
  }
  header.flush {
    padding-bottom: 16px;
    border-bottom: 1px solid var(--border);
  }
  h2 {
    min-width: 0;
    margin: 0;
    font-size: 18px;
    font-weight: 650;
    letter-spacing: -0.01em;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .top {
    flex: none;
    padding: 0 20px;
  }
  .scroll {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: 4px 20px 8px;
  }
  .scroll.last {
    padding-bottom: 20px;
  }
  .fill {
    flex: 1;
    min-height: 0;
    display: flex;
    flex-direction: column;
  }
  footer {
    flex: none;
    display: flex;
    justify-content: space-between;
    gap: 10px;
    padding: 14px 20px 18px;
    border-top: 1px solid var(--border);
  }
  footer :global(.primary) {
    min-width: 110px;
  }
</style>
