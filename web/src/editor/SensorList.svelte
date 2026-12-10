<script lang="ts">
  import { tr } from '../lib/i18n';
  import { live } from '../lib/live.svelte';
  import { indexOf, type Agg } from '../lib/layout';
  import { each, inline, read } from '../lib/rows';
  import { fmt, typeLabel } from '../lib/format';
  import Button from './ui/Button.svelte';
  import Row from './ui/Row.svelte';
  import Rows, { moved } from './ui/Rows.svelte';

  // I sensori di un collegamento, uno per riga, esattamente come sono scritti nel layout:
  // si vedono tutti, con il valore dal vivo, e si aggiungono o tolgono da qui.

  let {
    ids,
    max = Infinity,
    agg,
    withAgg = false,
    withEach = false,
    onchange,
    empty = tr('editor.sensors.choose'),
    label = tr('editor.sensors.defaultLabel'),
  }: {
    /** Identificativi scelti, nell'ordine in cui stanno nel layout. */
    ids: string[];
    /** Quanti se ne possono scegliere: 1 per un collegamento singolo, senza limite per un gruppo. */
    max?: number;
    /** Operazione in uso quando i sensori sono più di uno. */
    agg?: Agg;
    /** Il collegamento riduce più sensori a un numero solo: con più di uno si sceglie l'operazione. */
    withAgg?: boolean;
    /** Tra le operazioni c'è anche «Elenca»: i sensori non si riducono, si vedono tutti, in fila. */
    withEach?: boolean;
    onchange: (ids: string[], agg: Agg | undefined) => void;
    empty?: string;
    /** Nome dell'elenco per chi usa uno screen reader. */
    label?: string;
  } = $props();

  const AGGS = $derived<{ key: Agg; label: string }[]>([
    { key: 'sum', label: tr('editor.sensors.agg.sum') },
    { key: 'avg', label: tr('editor.sensors.agg.avg') },
    { key: 'max', label: tr('editor.sensors.agg.max') },
    ...(withEach ? [{ key: 'each' as const, label: tr('editor.sensors.agg.each') }] : []),
  ]);

  /** Operazione proposta quando i sensori diventano più di uno: dipende da cosa misurano. */
  function suggested(type: string | undefined): Agg {
    if (type === 'Load') return 'avg';
    if (type === 'Power' || type === 'Data' || type === 'SmallData' || type === 'Throughput') return 'sum';
    return 'max';
  }

  /** Posizione che si sta sostituendo, -1 = si aggiunge in fondo, null = elenco di ricerca chiuso. */
  let target = $state<number | null>(null);
  let query = $state('');
  let searchEl = $state<HTMLInputElement>();

  const chosen = $derived(
    ids.map((id) => {
      const i = indexOf(id, live.sensors);
      const s = i >= 0 ? live.sensors[i] : null;
      return { id, s, shown: s ? fmt(live.values[i] ?? null, s.type) : null };
    }),
  );
  /** Tipo di misura del primo sensore: quelli che si aggiungono devono misurare la stessa cosa. */
  const kind = $derived(chosen.find((c) => c.s)?.s?.type);
  const result = $derived.by(() => {
    if (!withAgg || ids.length < 2) return null;
    if (agg === 'each') return inline(each(ids, live.sensors, live.values));
    const r = read(ids, agg, live.sensors, live.values);
    return fmt(r.value, r.type);
  });

  // Sensori tra cui scegliere, raggruppati per componente e filtrati da quello che si scrive.
  const groups = $derived.by(() => {
    if (target === null) return [];
    const words = query.trim().toLowerCase().split(/\s+/).filter(Boolean);
    const sameKind = target === -1 && ids.length > 0 ? kind : undefined;
    const map = new Map<string, { i: number; id: string; name: string; type: string }[]>();
    live.sensors.forEach((s, i) => {
      if (sameKind && s.type !== sameKind) return;
      if (ids.includes(s.id) && ids[target!] !== s.id) return;
      const hay = `${s.hw} ${s.name} ${s.type} ${typeLabel(s.type)}`.toLowerCase();
      if (!words.every((w) => hay.includes(w))) return;
      const list = map.get(s.hw) ?? [];
      list.push({ i, id: s.id, name: s.name, type: s.type });
      map.set(s.hw, list);
    });
    return [...map];
  });

  function openAt(i: number) {
    if (target === i) {
      target = null;
      return;
    }
    target = i;
    query = '';
    queueMicrotask(() => searchEl?.focus());
  }

  function emit(next: string[]) {
    const first = live.sensors[indexOf(next[0], live.sensors)]?.type;
    onchange(next, withAgg && next.length > 1 ? (agg ?? suggested(first)) : undefined);
  }

  function pick(id: string) {
    if (target === null) return;
    if (target === -1) {
      emit([...ids, id]);
      // In un gruppo se ne aggiungono spesso diversi di fila: l'elenco resta aperto finché c'è posto.
      if (ids.length + 1 >= max) target = null;
    } else {
      emit(ids.map((x, i) => (i === target ? id : x)));
      target = null;
    }
  }

  function remove(i: number) {
    emit(ids.filter((_, k) => k !== i));
    target = null;
  }

</script>

<div class="slist">
  {#if chosen.length}
    <Rows
      label={tr('editor.sensors.chosen', { label })}
      onmove={(from, to) => {
        target = null;
        emit(moved(ids, from, to));
      }}
    >
      {#each chosen as c, i (i)}
        <Row
          name={c.s ? c.s.name : c.id}
          sub={c.s ? `${c.s.hw} · ${typeLabel(c.s.type)}` : tr('editor.sensors.missing')}
          mono={!c.s}
          warn={!c.s}
          value={c.shown}
          active={target === i}
          onmain={() => openAt(i)}
          mainTitle={tr('editor.sensors.change')}
          onremove={() => remove(i)}
          removeLabel={tr('editor.sensors.remove', { name: c.s ? c.s.name : c.id })}
          action={{ icon: 'swap', label: tr('editor.sensors.change'), onclick: () => openAt(i) }}
        />
      {/each}
    </Rows>
  {/if}

  {#if chosen.length < max}
    <Button variant="dashed" icon="plus" wide expanded={target === -1} onclick={() => openAt(-1)}>{chosen.length ? tr('editor.sensors.add') : empty}</Button>
  {/if}

  {#if target !== null}
    <div class="panel">
      <div class="phead">
        <input bind:this={searchEl} bind:value={query} class="search" type="search" placeholder={tr('editor.sensors.searchPlaceholder')} aria-label={tr('editor.sensors.searchLabel')} />
        <button class="done" onclick={() => (target = null)}>{tr('common.close')}</button>
      </div>
      {#if target === -1 && ids.length > 0 && kind}
        <div class="rule">{tr('editor.sensors.sameKind', { type: typeLabel(kind) })}</div>
      {/if}
      <div class="list">
        {#each groups as [hw, items] (hw)}
          <div class="hw">{hw}</div>
          {#each items as it (it.id)}
            {@const v = fmt(live.values[it.i] ?? null, it.type)}
            <button class="item" class:cur={target >= 0 && ids[target] === it.id} onclick={() => pick(it.id)}>
              <span class="n">{it.name}</span>
              <span class="t">{typeLabel(it.type)}</span>
              <span class="v">{v.text}<small>{v.unit}</small></span>
            </button>
          {/each}
        {:else}
          <div class="none">{tr('editor.sensors.none')}</div>
        {/each}
      </div>
    </div>
  {/if}

  {#if withAgg && ids.length > 1}
    <div class="op">
      <label>
        <span>{tr('editor.sensors.operation')}</span>
        <select class="ui-input small" value={agg ?? 'sum'} onchange={(e) => onchange(ids, e.currentTarget.value as Agg)}>
          {#each AGGS as a (a.key)}
            <option value={a.key}>{a.label}</option>
          {/each}
        </select>
      </label>
      {#if result}
        <span class="res">= <b>{result.text}</b><small>{result.unit}</small></span>
      {/if}
    </div>
  {/if}
</div>

<style>
  .slist {
    display: flex;
    flex-direction: column;
    gap: 6px;
  }
  .v {
    flex: none;
    font-weight: 600;
    font-variant-numeric: tabular-nums;
  }
  small {
    margin-left: 3px;
    color: var(--ink-2);
    font-size: 0.8em;
    font-weight: 400;
  }
  .panel {
    border-radius: 10px;
    border: 1px solid var(--border);
    background: #1a1a1a;
    overflow: hidden;
  }
  .phead {
    display: flex;
    border-bottom: 1px solid var(--border);
    background: #222;
  }
  .search {
    flex: 1;
    min-width: 0;
    box-sizing: border-box;
    height: 38px;
    padding: 0 12px;
    border: none;
    background: none;
    color: var(--ink);
    font: inherit;
  }
  .done {
    flex: none;
    padding: 0 12px;
    border: none;
    border-left: 1px solid var(--border);
    background: none;
    color: var(--ink-2);
    font-size: 12.5px;
    cursor: pointer;
  }
  .done:hover {
    color: var(--ink);
  }
  .rule {
    padding: 6px 12px;
    border-bottom: 1px solid var(--border);
    color: var(--ink-2);
    font-size: 12px;
  }
  .list {
    max-height: 260px;
    overflow-y: auto;
  }
  .hw {
    position: sticky;
    top: 0;
    padding: 7px 12px 5px;
    background: #1a1a1a;
    color: var(--ink-2);
    font-size: 12px;
    font-weight: 600;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .item {
    display: flex;
    align-items: baseline;
    gap: 8px;
    width: 100%;
    padding: 7px 12px;
    border: none;
    background: none;
    text-align: left;
    cursor: pointer;
  }
  .item:hover {
    background: #262626;
  }
  .item.cur {
    background: rgba(51, 140, 237, 0.18);
  }
  .n {
    flex: 1;
    min-width: 0;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .t {
    flex: none;
    color: var(--ink-2);
    font-size: 12px;
  }
  .none {
    padding: 14px 12px;
    color: var(--ink-2);
  }
  .op {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 10px;
    padding: 2px 0 0;
  }
  .op label {
    display: flex;
    align-items: center;
    gap: 8px;
    color: var(--ink-2);
    font-size: 12px;
  }
  .res {
    font-variant-numeric: tabular-nums;
  }
  .res b {
    font-weight: 600;
  }
  button:focus-visible,
  select:focus-visible,
  .search:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: -2px;
  }
</style>
