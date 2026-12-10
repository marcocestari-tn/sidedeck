<script lang="ts">
  import type { Layout } from '../lib/layout';
  import Dialog from './ui/Dialog.svelte';
  import Section from './ui/Section.svelte';

  // La finestra di una pagina, aperta dalla matita della sua scheda: il nome e, in fondo, l'eliminazione.
  let {
    doc,
    index,
    onremove,
    onclose,
  }: {
    doc: Layout;
    /** Il posto della pagina da modificare. */
    index: number;
    onremove: () => void;
    onclose: () => void;
  } = $props();

  const page = $derived(doc.pages[index]);
  /** L'ultima pagina rimasta non si elimina: una dashboard ne ha sempre almeno una. */
  const only = $derived(doc.pages.length <= 1);

  /** Il nome è facoltativo: vuoto, nel file non c'è e la pagina si chiama col suo posto. */
  function rename(text: string) {
    if (text.trim()) page.name = text;
    else delete page.name;
  }
</script>

<Dialog title="Pagina {index + 1} di {doc.pages.length}" {onclose} onremove={only ? undefined : onremove} removeText="Elimina pagina" removeConfirm="Conferma">
  <Section title="Nome">
    <input class="ui-input" type="text" maxlength="40" value={page.name ?? ''} oninput={(e) => rename(e.currentTarget.value)} placeholder="Pagina {index + 1}" aria-label="Nome della pagina" />
    <p class="ui-hint">
      Facoltativo: serve a riconoscerla tra le schede.
      {only ? "È l'unica pagina della dashboard, quindi non si può eliminare." : "Eliminando la pagina i suoi widget non si perdono: finiscono nell'appoggio."}
    </p>
  </Section>
</Dialog>
