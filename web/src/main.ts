import { mount } from 'svelte';
import './app.css';
import { start } from './lib/i18n';

// Prima la lingua, poi la pagina: i testi si leggono già mentre i moduli si caricano.
start().then(async () => {
  const { default: App } = await import('./App.svelte');
  mount(App, { target: document.getElementById('app')! });
});
