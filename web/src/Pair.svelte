<script lang="ts">
  import { tick } from 'svelte';
  import { pair } from './lib/live.svelte';

  // Chiamata quando il PC ha accettato il codice: il tocco su "Abbina" vale anche come "Avvia".
  let { onpaired }: { onpaired: () => void } = $props();

  let code = $state('');
  let busy = $state(false);
  let error = $state<string | null>(null);
  let field = $state<HTMLInputElement>();

  const ready = $derived(code.length === 6);

  function typed(e: Event) {
    const el = e.currentTarget as HTMLInputElement;
    code = el.value.replace(/\D/g, '').slice(0, 6);
    el.value = code;
    error = null;
  }

  async function submit(e?: Event) {
    e?.preventDefault();
    if (!ready || busy) return;
    busy = true;
    const failed = await pair(code);
    busy = false;
    if (failed) {
      error = failed;
      code = '';
      // Il campo era bloccato durante il controllo: si torna a scriverci senza doverlo toccare.
      await tick();
      field?.focus();
    } else onpaired();
  }
</script>

<div class="pair">
  <form class="box" onsubmit={submit}>
    <div class="brand">SideDeck</div>
    <h1>Abbina questo dispositivo</h1>
    <p>
      Sul PC apri l'editor di SideDeck, poi <b>Impostazioni</b> e <b>Abbina un dispositivo</b>: comparirà un codice
      di 6 cifre. Scrivilo qui sotto.
    </p>

    <!-- svelte-ignore a11y_autofocus -->
    <input
      bind:this={field}
      class="code"
      class:bad={error !== null}
      type="text"
      inputmode="numeric"
      pattern="[0-9]*"
      autocomplete="one-time-code"
      enterkeyhint="done"
      placeholder="······"
      aria-label="Codice di abbinamento"
      aria-invalid={error !== null}
      value={code}
      oninput={typed}
      disabled={busy}
      autofocus
    />

    <button class="go" type="submit" disabled={!ready || busy}>{busy ? 'Controllo…' : 'Abbina'}</button>

    <div class="msg" role="alert">{error ?? ''}</div>

    <p class="foot">Va fatto una volta sola: poi questo dispositivo entra da solo.</p>
  </form>
</div>

<style>
  .pair {
    position: absolute;
    inset: 0;
    display: grid;
    place-items: center;
    padding: 16px;
    background: var(--page);
    overflow: auto;
    /* Qui si scrive: i gesti normali del browser servono. */
    touch-action: manipulation;
  }
  .box {
    box-sizing: border-box;
    width: min(440px, 100%);
    display: flex;
    flex-direction: column;
    align-items: stretch;
    gap: 14px;
    padding: 28px 28px 22px;
    border-radius: 20px;
    background: var(--surface);
    border: 1px solid var(--border);
    box-shadow: 0 18px 60px rgba(0, 0, 0, 0.55);
    text-align: center;
  }
  .brand {
    color: var(--ink-2);
    font-size: 13px;
    font-weight: 650;
    letter-spacing: 0.08em;
    text-transform: uppercase;
  }
  h1 {
    margin: 0;
    font-size: 24px;
    font-weight: 650;
    letter-spacing: -0.01em;
  }
  p {
    margin: 0;
    color: var(--ink-2);
    font-size: 15px;
    line-height: 1.5;
  }
  p b {
    color: var(--ink);
    font-weight: 600;
  }
  .code {
    box-sizing: border-box;
    width: 100%;
    height: 72px;
    margin-top: 6px;
    /* Lo spazio dopo l'ultima cifra sbilancerebbe il testo: lo si compensa a sinistra. */
    padding: 0 0 0 0.42em;
    border-radius: 14px;
    border: 2px solid var(--axis);
    background: #111;
    color: var(--ink);
    font: inherit;
    font-size: 38px;
    font-weight: 600;
    font-variant-numeric: tabular-nums;
    letter-spacing: 0.42em;
    text-align: center;
    outline: none;
    /* La pagina vieta la selezione del testo; in un campo da scrivere va rimessa (Safari altrimenti non scrive). */
    -webkit-user-select: text;
    user-select: text;
  }
  .code::placeholder {
    color: #4a4a4a;
  }
  .code:focus {
    border-color: var(--series-1);
  }
  .code.bad {
    border-color: var(--critical);
  }
  .go {
    height: 56px;
    border: none;
    border-radius: 14px;
    background: var(--series-1);
    color: #fff;
    font: inherit;
    font-size: 19px;
    font-weight: 600;
    cursor: pointer;
  }
  .go:disabled {
    opacity: 0.4;
    cursor: default;
  }
  .go:focus-visible {
    outline: 2px solid #fff;
    outline-offset: 2px;
  }
  .msg {
    min-height: 21px;
    color: #ff8a8a;
    font-size: 14px;
    line-height: 1.5;
  }
  .foot {
    font-size: 13px;
  }
  @media (max-height: 520px) {
    .box {
      gap: 10px;
      padding: 18px 24px 14px;
    }
    h1 {
      font-size: 20px;
    }
    .code {
      height: 58px;
      font-size: 30px;
    }
    .go {
      height: 48px;
    }
    .foot {
      display: none;
    }
  }
</style>
