<script lang="ts">
  // Un elenco di dati «nome → valore», una riga ciascuno.

  let {
    items,
    plain = false,
  }: {
    items: { label: string; value: string | number; dim?: boolean }[];
    /** Senza riquadro: sta già dentro un altro riquadro. */
    plain?: boolean;
  } = $props();
</script>

<dl class:ui-box={!plain} class:plain>
  {#each items as it (it.label)}
    <div><dt>{it.label}</dt><dd class:dim={it.dim}>{it.value}</dd></div>
  {/each}
</dl>

<style>
  dl {
    margin: 0;
    padding: 2px 16px;
  }
  dl.plain {
    padding: 0;
    border-top: 1px solid var(--border);
  }
  div {
    display: flex;
    justify-content: space-between;
    gap: 16px;
    padding: 11px 0;
    border-top: 1px solid var(--border);
    font-size: 14px;
  }
  div:first-child {
    border-top: none;
  }
  dt {
    color: var(--ink-2);
  }
  dd {
    margin: 0;
    font-weight: 600;
    font-variant-numeric: tabular-nums;
    text-align: right;
    overflow-wrap: anywhere;
  }
  dd.dim {
    color: var(--ink-2);
    font-weight: 400;
  }
</style>
