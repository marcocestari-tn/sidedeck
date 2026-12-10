import { defineConfig } from 'vite';
import { svelte } from '@sveltejs/vite-plugin-svelte';

// La pagina compilata finisce nel wwwroot del servizio, che la serve a tablet ed editor.
export default defineConfig({
  plugins: [svelte()],
  build: {
    outDir: '../src/SideDeck.Service/wwwroot',
    emptyOutDir: true,
    target: 'es2020',
    // Due pagine: la dashboard (tablet) e l'editor con le impostazioni (solo dal PC).
    rollupOptions: { input: { main: 'index.html', editor: 'editor.html' } },
  },
  server: {
    proxy: {
      '/ws': { target: 'ws://localhost:8750', ws: true },
      '/api': 'http://localhost:8750',
    },
  },
});
