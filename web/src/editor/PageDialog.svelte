<script lang="ts">
  import { tr } from '../lib/i18n';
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

<Dialog title={tr('editor.page.title', { n: index + 1, total: doc.pages.length })} {onclose} onremove={only ? undefined : onremove} removeText={tr('editor.page.remove')} removeConfirm={tr('common.confirm')}>
  <Section title={tr('editor.page.name')}>
    <input class="ui-input" type="text" maxlength="40" value={page.name ?? ''} oninput={(e) => rename(e.currentTarget.value)} placeholder={tr('editor.page.placeholder', { n: index + 1 })} aria-label={tr('editor.page.nameLabel')} />
    <p class="ui-hint">
      {tr('editor.page.hint')}
      {only ? tr('editor.page.hintOnly') : tr('editor.page.hintRemove')}
    </p>
  </Section>
</Dialog>
