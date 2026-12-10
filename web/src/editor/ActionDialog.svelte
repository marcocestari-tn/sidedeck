<script lang="ts">
  import { pageName, type Action, type Layout, type WidgetDef } from '../lib/layout';
  import { KEY_GROUPS, KINDS, MEDIA, MODS, aimOf, canShow, defaultIcon, defaultTitle, follows, fresh, shortcutText, type Kind } from '../lib/actions';
  import { peers } from '../lib/peers.svelte';
  import { appIcon } from '../lib/images';
  import Check from './ui/Check.svelte';
  import Dialog from './ui/Dialog.svelte';
  import Field from './ui/Field.svelte';
  import Section from './ui/Section.svelte';

  // La finestra dell'azione di un pulsante, aperta dalla matita della sua riga: cosa fa, e con che cosa.
  let {
    w,
    doc,
    pageId,
    helper,
    onclose,
  }: {
    w: WidgetDef;
    doc: Layout;
    /** La pagina su cui si sta lavorando: un pulsante «vai a una pagina» nasce puntando a un'altra. */
    pageId: string;
    /** Il programma di supporto è collegato: è lui che sa prendere l'icona di un programma o di un sito. */
    helper: boolean;
    onclose: () => void;
  } = $props();

  const action = $derived(w.action);

  /**
   * Cambia l'azione. Icona e titolo la seguono finché sono quelli che l'azione di prima aveva portato con sé:
   * appena se ne sceglie uno a mano, resta quello.
   */
  function set(next: Action) {
    const old = w.action;
    if (!w.icon || (old && w.icon === defaultIcon(old))) w.icon = defaultIcon(next);
    if (!w.title || (old && w.title === defaultTitle(old, doc))) w.title = defaultTitle(next, doc);
    // L'immagine presa da quello che si apriva non c'entra più con un'azione di un altro tipo.
    if (next.kind !== 'open') drop();
    w.action = next;
  }

  /** L'immagine che questa finestra ha messo da sola sul tasto: segue quello che si apre finché non se ne sceglie un'altra. */
  let taken: string | undefined;

  /** Toglie dal tasto l'immagine messa qui, se è ancora quella. */
  function drop() {
    if (taken && w.image === taken) delete w.image;
    taken = undefined;
  }

  /**
   * Scritto cosa aprire, il tasto prende l'icona di quel programma o di quel sito (come icona e titolo seguono
   * l'azione). Solo se un'immagine non c'è, o è quella messa qui un momento fa: una scelta a mano non si tocca.
   * Si vede e si cambia nel pannello, sotto «Immagine».
   */
  async function takeIcon(target: string) {
    if (!helper || !target.trim() || (w.image && w.image !== taken)) return;
    const got = await appIcon(target);
    // Nel frattempo si è scritto altro, o si è scelta un'immagine a mano: questa risposta non serve più.
    if (w.action?.kind !== 'open' || w.action.target !== target || (w.image && w.image !== taken)) return;
    if ('id' in got) w.image = taken = got.id;
    // Niente icona per questo: quella di ciò che si apriva prima non deve restare.
    else drop();
  }

  /** Punta a un altro dispositivo: si riparte dalla sua prima pagina, perché quella di prima era di un'altra dashboard. */
  function aim(device: string) {
    const first = peers.list.find((p) => p.key === device)?.pages?.[0];
    if (first) set({ kind: 'show', device, page: first.id });
  }

  function toggleMod(a: Extract<Action, { kind: 'keys' }>, mod: string, on: boolean) {
    // Sempre nello stesso ordine, qualunque sia quello in cui si spuntano.
    const mods = MODS.map((m) => m.key).filter((key) => (key === mod ? on : a.mods?.includes(key)));
    set(mods.length ? { kind: 'keys', mods, key: a.key } : { kind: 'keys', key: a.key });
  }
</script>

<Dialog title="Azione del pulsante" {onclose}>
  <Section title="Cosa fa">
    <select class="ui-input" aria-label="Cosa fa il pulsante" value={action?.kind ?? ''} onchange={(e) => set(fresh(e.currentTarget.value as Kind, doc, pageId))}>
      {#if !action}<option value="" disabled>Scegli un'azione</option>{/if}
      {#each KINDS as k (k.kind)}
        <!-- Senza un altro dispositivo con una dashboard non c'è niente a cui cambiare pagina. -->
        <option value={k.kind} disabled={k.kind === 'show' && action?.kind !== 'show' && !canShow()}>{k.label}</option>
      {/each}
    </select>
  </Section>

  {#if action?.kind === 'page'}
    {@const missing = !doc.pages.some((p) => p.id === action.page)}
    <Section title="Pagina">
      <select class="ui-input" aria-label="Pagina da aprire" value={action.page} onchange={(e) => set({ kind: 'page', page: e.currentTarget.value })}>
        {#if missing}<option value={action.page} disabled>Pagina eliminata</option>{/if}
        {#each doc.pages as p, i (p.id)}<option value={p.id}>{pageName(p, i)}</option>{/each}
      </select>
      <p class="ui-hint" class:warn={missing}>
        {missing
          ? 'La pagina a cui portava è stata eliminata: scegline un’altra.'
          : 'Il dispositivo passa a quella pagina, come scorrendo col dito. Funziona anche a PC spento.'}
      </p>
    </Section>
  {:else if action?.kind === 'show'}
    {@const { peer, page } = aimOf(action)}
    {@const self = action.device === peers.self}
    {@const lost = !peer || (!!peer.pages && !page)}
    <Section title="Dove">
      <Field label="Dispositivo">
        <select class="ui-input" value={action.device} onchange={(e) => aim(e.currentTarget.value)}>
          {#if !peer}<option value={action.device} disabled>{self ? 'Questo dispositivo' : 'Dispositivo rimosso'}</option>{/if}
          {#each peers.list as p (p.key)}<option value={p.key} disabled={!p.pages?.length}>{p.name}</option>{/each}
        </select>
      </Field>
      <Field label="Pagina da mostrare">
        <select class="ui-input" value={action.page} onchange={(e) => set({ kind: 'show', device: action.device, page: e.currentTarget.value })}>
          {#if !page}<option value={action.page} disabled>{peer?.pages ? 'Pagina eliminata' : '…'}</option>{/if}
          {#each peer?.pages ?? [] as p (p.id)}<option value={p.id}>{p.name}</option>{/each}
        </select>
      </Field>
      <p class="ui-hint" class:warn={lost}>
        {#if self}
          Questo pulsante cambia pagina al dispositivo su cui sta: per quello c'è «Vai a una pagina», che funziona anche a PC spento. Oppure
          scegli un altro dispositivo.
        {:else if !peer}
          Il dispositivo a cui cambiava pagina non è più abbinato: scegline un altro.
        {:else if lost}
          La pagina che faceva aprire è stata eliminata: scegline un’altra.
        {:else}
          Toccando il pulsante, «{peer.name}» passa a quella pagina. Lo fa il PC: deve essere acceso, e l'altro dispositivo deve avere la
          dashboard aperta. Altrimenti il pulsante dice che non è riuscito.
        {/if}
      </p>
    </Section>
  {:else if action?.kind === 'media'}
    <Section title="Comando">
      <select class="ui-input" aria-label="Comando" value={action.key} onchange={(e) => set({ kind: 'media', key: e.currentTarget.value })}>
        {#each MEDIA as m (m.key)}<option value={m.key}>{m.label}</option>{/each}
      </select>
      {#if action.key === 'micMute'}
        <p class="ui-hint">
          Spegne e riaccende il microfono predefinito di Windows, per tutti i programmi che lo usano. Un programma a cui è stato assegnato un
          altro microfono continua a sentire.
        </p>
      {:else}
        <p class="ui-hint">Sono i tasti multimediali della tastiera: li riceve il programma che sta riproducendo (Spotify, un video nel browser…), e il volume è quello di Windows.</p>
      {/if}
      {#if follows(action)}
        <p class="ui-hint">
          Sulla dashboard il tasto mostra com'è davvero il PC: mentre è muto prende l'icona sbarrata su vetro rosso, al posto della sua
          icona o della sua immagine, e cambia anche quando il muto si mette dal PC. Qui nell'editor resta come lo hai configurato.
        </p>
      {/if}
    </Section>
  {:else if action?.kind === 'keys'}
    <Section title="Scorciatoia">
      <div class="mods">
        {#each MODS as m (m.key)}
          <Check checked={!!action.mods?.includes(m.key)} onchange={(on) => toggleMod(action, m.key, on)}>{m.label}</Check>
        {/each}
      </div>
      <Field label="Tasto">
        <select class="ui-input" value={action.key} onchange={(e) => set({ ...action, key: e.currentTarget.value })}>
          {#each KEY_GROUPS as g (g.label)}
            <optgroup label={g.label}>
              {#each g.keys as k (k.key)}<option value={k.key}>{k.label}</option>{/each}
            </optgroup>
          {/each}
        </select>
      </Field>
      <p class="ui-hint">
        Il pulsante preme <b>{shortcutText(action)}</b>: la riceve la finestra in primo piano, come dalla tastiera. I tasti da F13 a F24 sulle
        tastiere non ci sono: sono i più adatti da assegnare a una funzione in un altro programma (muto di Discord, scene di OBS…).
      </p>
      <p class="ui-hint">Non arriva alle finestre aperte come amministratore, e Ctrl + Alt + Canc non si può simulare.</p>
    </Section>
  {:else if action?.kind === 'open'}
    <Section title="Cosa aprire">
      <Field label="Programma, file, cartella o indirizzo web">
        <input
          class="ui-input"
          type="text"
          maxlength="2000"
          spellcheck="false"
          value={action.target}
          oninput={(e) => set({ ...action, target: e.currentTarget.value })}
          onchange={(e) => takeIcon(e.currentTarget.value)}
          placeholder="https://… oppure C:\…\programma.exe"
        />
      </Field>
      <Field label="Argomenti (facoltativi)">
        <input
          class="ui-input"
          type="text"
          maxlength="2000"
          spellcheck="false"
          value={action.args ?? ''}
          oninput={(e) => set(e.currentTarget.value ? { kind: 'open', target: action.target, args: e.currentTarget.value } : { kind: 'open', target: action.target })}
        />
      </Field>
      <p class="ui-hint">
        Come «Esegui» di Windows: un indirizzo web si apre nel browser, un file nel suo programma. Per un percorso, in Esplora file fai clic
        destro sul file e scegli «Copia come percorso», poi incollalo qui.
      </p>
      <p class="ui-hint">
        Si apre con il tuo utente di Windows, senza permessi di amministratore. Sul tasto vanno da soli il nome e l'icona del programma o del
        sito (quella che il sito stesso mostra nel browser): si cambiano nel pannello, il nome sotto «Titolo, sottotitolo e icona» e l'icona sotto «Immagine».
      </p>
    </Section>
  {/if}
</Dialog>

<style>
  .mods {
    display: grid;
    grid-template-columns: repeat(4, auto);
    justify-content: start;
    gap: 0 22px;
  }
</style>
