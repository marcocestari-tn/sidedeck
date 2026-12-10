import { mount } from 'svelte';
import './app.css';
import './editor/ui/ui.css';
import { start } from './lib/i18n';

// Prima la lingua, poi la pagina: i testi si leggono già mentre i moduli si caricano.
start().then(async () => {
  const { default: Editor } = await import('./Editor.svelte');
  mount(Editor, { target: document.getElementById('app')! });
});
