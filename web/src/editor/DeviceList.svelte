<script lang="ts" module>
  export type Device = { id: string; name: string; created: string; lastSeen: string; online: boolean; motion: 'auto' | 'on' | 'off' };
</script>

<script lang="ts">
  import { tick } from 'svelte';
  import Button from './ui/Button.svelte';
  import Glyph from './ui/Glyph.svelte';
  import Rows from './ui/Rows.svelte';
  import { language, tr } from '../lib/i18n';

  // L'elenco dei dispositivi abbinati, uguale ovunque compaia: nome, animazioni, rimozione.
  let {
    devices,
    onstate,
    say,
  }: {
    devices: Device[];
    /** Il servizio risponde a ogni modifica con lo stato aggiornato: chi ospita l'elenco lo riceve qui. */
    onstate: (state: any) => void;
    say: (text: string) => void;
  } = $props();

  let editing = $state<string | null>(null);
  let draft = $state('');
  let field = $state<HTMLInputElement>();

  async function send(method: 'PUT' | 'DELETE', id: string, body?: object): Promise<boolean> {
    try {
      const res = await fetch(`/api/admin/devices/${encodeURIComponent(id)}`, {
        method,
        cache: 'no-store',
        headers: body ? { 'Content-Type': 'application/json' } : undefined,
        body: body ? JSON.stringify(body) : undefined,
      });
      if (!res.ok) throw new Error();
      onstate(await res.json());
      return true;
    } catch {
      say(tr('editor.devices.changeFailed'));
      return false;
    }
  }

  async function rename(d: Device) {
    editing = d.id;
    draft = d.name;
    await tick();
    field?.focus();
    field?.select();
  }

  async function saveName(d: Device) {
    if (editing !== d.id) return;
    editing = null;
    const name = draft.trim();
    if (name && name !== d.name) await send('PUT', d.id, { name });
  }

  function nameKey(e: KeyboardEvent, d: Device) {
    if (e.key === 'Enter') {
      e.preventDefault();
      saveName(d);
    } else if (e.key === 'Escape') {
      // Esc qui annulla solo la rinomina, non chiude la finestra.
      e.preventDefault();
      e.stopPropagation();
      editing = null;
    }
  }

  async function remove(d: Device) {

    if (await send('DELETE', d.id)) say(tr('editor.devices.removed', { name: d.name }));
  }

  /** Il giorno scritto corto; niente se è oggi. */
  function when(iso: string): string | null {
    const d = new Date(iso);
    return d.toDateString() === new Date().toDateString() ? null : d.toLocaleDateString(language(), { day: 'numeric', month: 'short' });
  }

  /** Da quando è abbinato e quando si è visto l'ultima volta: una frase intera per ogni caso. */
  function meta(d: Device): string {
    const paired = when(d.created);
    const seen = when(d.lastSeen);
    if (paired && seen) return tr('editor.devices.pairedOnSeenOn', { paired, seen });
    if (paired) return tr('editor.devices.pairedOnSeenToday', { paired });
    if (seen) return tr('editor.devices.pairedTodaySeenOn', { seen });
    return tr('editor.devices.pairedTodaySeenToday');
  }
</script>

{#if devices.length}
  <Rows>
    {#each devices as d (d.id)}
      <li class="ui-box">
        <span class="dot" class:on={d.online} title={d.online ? tr('editor.devices.online') : tr('editor.devices.offline')}></span>
        <div class="who">
          {#if editing === d.id}
            <input
              bind:this={field}
              class="rename"
              type="text"
              maxlength="40"
              aria-label={tr('editor.devices.nameLabel')}
              bind:value={draft}
              onkeydown={(e) => nameKey(e, d)}
              onblur={() => saveName(d)}
            />
          {:else}
            <button class="name" onclick={() => rename(d)} title={tr('editor.devices.rename')}>
              <span>{d.name}</span>
              <Glyph name="pencil" size={13} />
            </button>
          {/if}
          <span class="meta">{d.online ? tr('editor.devices.online') : meta(d)}</span>
        </div>
        <label class="motion" title={tr('editor.devices.motionTitle')}>
          <span>{tr('editor.devices.motion')}</span>
          <select class="ui-input small" value={d.motion} onchange={(e) => send('PUT', d.id, { motion: e.currentTarget.value })}>
            <option value="auto">{tr('editor.devices.motionAuto')}</option>
            <option value="on">{tr('editor.devices.motionOn')}</option>
            <option value="off">{tr('editor.devices.motionOff')}</option>
          </select>
        </label>
        <!-- Un dispositivo tolto perde la sua dashboard e deve abbinarsi di nuovo: per questo il pulsante ha un nome scritto e chiede conferma. -->
        <Button small variant="danger" icon="trash" confirm={tr('common.confirm')} title={tr('editor.devices.removeTitle')} onclick={() => remove(d)}>{tr('common.remove')}</Button>
      </li>
    {/each}
  </Rows>
{:else}
  <p class="ui-hint">{tr('editor.devices.empty')}</p>
{/if}

<style>
  li {
    display: flex;
    align-items: center;
    gap: 12px;
    min-height: 52px;
    padding: 6px 10px 6px 14px;
  }
  .dot {
    flex: none;
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: #4a4a4a;
  }
  .dot.on {
    background: #3fb950;
  }
  .who {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: 1px;
  }
  .name {
    max-width: 100%;
    display: inline-flex;
    align-items: center;
    gap: 7px;
    padding: 1px 4px;
    margin-left: -4px;
    border: none;
    border-radius: 6px;
    background: none;
    font-weight: 600;
    cursor: text;
  }
  .name span {
    min-width: 0;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .name :global(svg) {
    flex: none;
    color: var(--ink-2);
    opacity: 0;
  }
  .name:hover,
  .name:focus-visible {
    background: #2a2a2a;
  }
  .name:hover :global(svg),
  .name:focus-visible :global(svg) {
    opacity: 1;
  }
  .rename {
    box-sizing: border-box;
    width: 100%;
    height: 26px;
    margin-left: -5px;
    padding: 0 4px;
    border-radius: 6px;
    border: 1px solid var(--series-1);
    background: #111;
    color: var(--ink);
    font: inherit;
    font-weight: 600;
    outline: none;
    user-select: text;
  }
  .meta {
    max-width: 100%;
    color: var(--ink-2);
    font-size: 12.5px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .motion {
    flex: none;
    display: flex;
    align-items: center;
    gap: 7px;
    color: var(--ink-2);
    font-size: 12.5px;
  }
  .name:focus-visible {
    outline: 2px solid var(--series-1);
    outline-offset: 2px;
  }
  @media (max-width: 640px) {
    .motion span {
      display: none;
    }
  }
</style>
