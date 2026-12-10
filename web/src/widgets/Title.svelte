<script lang="ts">
  import type { WidgetDef } from '../lib/layout';
  import Icon from './Icon.svelte';

  /** extra: una coda del titolo (per esempio il nome della scheda di rete) che le card strette possono nascondere. */
  let { w, text, extra }: { w: WidgetDef; text?: string; extra?: string } = $props();
  const label = $derived(text ?? w.title ?? '');
</script>

{#if label || w.subtitle}
  <div class="title" class:two={!!w.subtitle}>
    {#if w.icon}<Icon name={w.icon} />{/if}
    <span class="lines">
      <span class="t">{label}{#if extra}<span class="extra">{` · ${extra}`}</span>{/if}</span>
      {#if w.subtitle}<span class="sub">{w.subtitle}</span>{/if}
    </span>
  </div>
{/if}
