<script lang="ts">
  import type { WidgetDef } from '../lib/layout';
  import { isWeb } from '../lib/actions';
  import { appIcon, imageUrl, uploadImage } from '../lib/images';
  import { validColor } from '../lib/thresholds';
  import Button from './ui/Button.svelte';
  import Section from './ui/Section.svelte';
  import Swatches from './ui/Swatches.svelte';

  // L'aspetto di un pulsante: il colore del vetro e l'immagine che sta al posto dell'icona a tratto.
  let {
    w,
    helper,
  }: {
    w: WidgetDef;
    /** Il programma di supporto è collegato: è lui che sa prendere l'icona di un programma o di un sito. */
    helper: boolean;
  } = $props();

  let busy = $state(false);
  let error = $state<string | null>(null);
  let picker: HTMLInputElement;

  /** Quello che il pulsante apre (programma, file, cartella o sito): da lì si può prendere l'icona. */
  const target = $derived(w.action?.kind === 'open' && w.action.target.trim() ? w.action.target : null);
  const site = $derived(!!target && isWeb(target));

  async function take(job: Promise<{ id: string } | { error: string }>) {
    busy = true;
    error = null;
    const got = await job;
    busy = false;
    if ('id' in got) w.image = got.id;
    else error = got.error;
  }

  function chosen(input: HTMLInputElement) {
    const file = input.files?.[0];
    // Lo stesso file si deve poter scegliere di nuovo.
    input.value = '';
    if (file) take(uploadImage(file));
  }
</script>

<Section title="Colore del tasto">
  <Swatches
    value={w.color}
    onpick={(color) => validColor(color) && (w.color = color.toLowerCase())}
    onclear={() => delete w.color}
    clearLabel="Vetro scuro, senza colore"
  />
</Section>

<Section title="Immagine">
  {#if w.image}
    <div class="art ui-box">
      <img src={imageUrl(w.image)} alt="" />
      <span class="what">Sul tasto si vede questa, al posto dell'icona.</span>
      <Button variant="danger" icon="trash" onclick={() => delete w.image}>Togli</Button>
    </div>
  {/if}
  {#if target}
    <Button icon="download" wide disabled={busy || !helper} title={helper ? undefined : 'Serve il programma di SideDeck che gira nella tua sessione di Windows'} onclick={() => take(appIcon(target))}>
      {site ? "Usa l'icona del sito" : "Usa l'icona del programma"}
    </Button>
  {/if}
  <Button icon="upload" wide disabled={busy} onclick={() => picker.click()}>{w.image ? "Scegli un'altra immagine…" : "Scegli un'immagine…"}</Button>
  <input bind:this={picker} type="file" accept="image/*" hidden onchange={(e) => chosen(e.currentTarget)} />
  {#if error}
    <p class="ui-hint warn">{error}</p>
  {:else if !w.image}
    <p class="ui-hint">
      {site
        ? 'L’icona è quella che il sito mostra nel browser.'
        : target
          ? 'L’icona è quella che Windows mostra per quel programma.'
          : 'Per un pulsante che apre un programma o un sito si può usare la sua icona.'} Un'immagine tua
      viene rimpicciolita a misura di tasto; meglio se quadrata e con lo sfondo trasparente.
    </p>
  {/if}
</Section>

<style>
  .art {
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 8px 10px;
  }
  .art img {
    flex: none;
    width: 44px;
    height: 44px;
    object-fit: contain;
  }
  .what {
    flex: 1;
    min-width: 0;
    color: var(--ink-2);
    font-size: 12px;
    line-height: 1.4;
  }
</style>
