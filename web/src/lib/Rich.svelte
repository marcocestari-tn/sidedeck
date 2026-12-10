<script lang="ts">
  import { fill, tr, type Params } from './i18n';

  // Un testo tradotto con dentro parti in evidenza. Nel file di lingua il grassetto è scritto <b>così</b> e i
  // collegamenti <a1>così</a1>, <a2>così</a2>: gli indirizzi li dà il codice (`links`), mai il file di lingua, e
  // il testo finisce nella pagina come testo, non come HTML.
  let { key, params, links = [] }: { key: string; params?: Params; links?: string[] } = $props();

  type Part = { text: string; bold?: boolean; href?: string };
  const parts = $derived.by(() => {
    const out: Part[] = [];
    const text = tr(key);
    const marks = /<(b|a(\d))>(.*?)<\/\1>/g;
    let from = 0;
    for (let m = marks.exec(text); m; m = marks.exec(text)) {
      if (m.index > from) out.push({ text: fill(text.slice(from, m.index), params) });
      const href = m[2] ? links[Number(m[2]) - 1] : undefined;
      out.push(m[1] === 'b' ? { text: fill(m[3], params), bold: true } : { text: fill(m[3], params), href });
      from = m.index + m[0].length;
    }
    if (from < text.length) out.push({ text: fill(text.slice(from), params) });
    return out;
  });
</script>

{#each parts as p, k (k)}{#if p.bold}<b>{p.text}</b>{:else if p.href}<a href={p.href} target="_blank" rel="noopener">{p.text}</a>{:else}{p.text}{/if}{/each}
