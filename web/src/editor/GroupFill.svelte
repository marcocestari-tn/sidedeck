<script lang="ts">
  import { live } from '../lib/live.svelte';
  import { tr } from '../lib/i18n';
  import { indexOf, type WidgetDef } from '../lib/layout';
  import { typeLabel } from '../lib/format';
  import Button from './ui/Button.svelte';
  import Field from './ui/Field.svelte';

  // Per le barre: una scorciatoia, sotto l'elenco dei sensori, per aggiungerne tanti in un colpo: tutti quelli
  // di un componente e di un tipo (per esempio i 20 thread del processore). Non è un'impostazione del widget:
  // nel layout finiscono i sensori, uno per uno, esattamente come aggiungendoli a mano.

  let { w }: { w: WidgetDef } = $props();

  let open = $state(false);
  let pickedHw = $state('');
  let pickedType = $state('');
  const hwNames = $derived([...new Set(live.sensors.map((s) => s.hw))]);
  const typesOf = (hw: string) => [...new Set(live.sensors.filter((s) => s.hw === hw).map((s) => s.type))];
  // Si parte dal gruppo a cui appartiene la prima barra.
  const first = $derived(live.sensors[indexOf(w.sensors?.[0], live.sensors)]);
  const hw = $derived(pickedHw || first?.hw || '');
  const type = $derived.by(() => {
    const types = typesOf(hw);
    if (types.includes(pickedType)) return pickedType;
    return first && first.hw === hw ? first.type : (types[0] ?? '');
  });
  const ids = $derived(hw ? live.sensors.filter((s) => s.hw === hw && s.type === type).map((s) => s.id) : []);
  /** Quelli del gruppo che nell'elenco non ci sono ancora. */
  const missing = $derived(ids.filter((id) => !(w.sensors ?? []).includes(id)));

  function add() {
    if (!missing.length) return;
    w.sensors = [...(w.sensors ?? []), ...missing];
    open = false;
  }
</script>

{#if !open}
  <Button variant="dashed" icon="plus" wide onclick={() => (open = true)}>{tr('editor.fill.open')}</Button>
{:else}
  <div class="group ui-box">
    <p class="ui-hint">
      {tr('editor.fill.hint')}
    </p>
    <Field label={tr('editor.fill.component')}>
      <select class="ui-input" value={hw} onchange={(e) => (pickedHw = e.currentTarget.value)}>
        {#if !hw}<option value="">{tr('editor.fill.choose')}</option>{/if}
        {#each hwNames as name (name)}
          <option value={name}>{name}</option>
        {/each}
      </select>
    </Field>
    <Field label={tr('editor.fill.valueType')}>
      <select class="ui-input" value={type} disabled={!hw} onchange={(e) => (pickedType = e.currentTarget.value)}>
        {#each typesOf(hw) as t (t)}
          <option value={t}>{typeLabel(t)}</option>
        {/each}
      </select>
    </Field>
    <div class="actions">
      <Button onclick={() => (open = false)}>{tr('common.cancel')}</Button>
      <Button variant="primary" disabled={!missing.length} onclick={add}>
        {!ids.length ? tr('editor.fill.none') : !missing.length ? tr('editor.fill.allThere') : tr('editor.fill.add', { count: missing.length })}
      </Button>
    </div>
  </div>
{/if}

<style>
  .group {
    display: flex;
    flex-direction: column;
    gap: 10px;
    padding: 12px;
  }
  .actions {
    display: flex;
    justify-content: flex-end;
    gap: 8px;
  }
</style>
