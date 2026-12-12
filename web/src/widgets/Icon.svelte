<script lang="ts" module>
  // I disegni sono gli stessi per tutte le icone della pagina: si preparano una volta sola.

  // Icone a tratto su griglia 24x24, disegnate per restare leggibili a 14-20 px.
  const monitor = 'M3.5 5h10A1.5 1.5 0 0 1 15 6.5v7a1.5 1.5 0 0 1-1.5 1.5h-10A1.5 1.5 0 0 1 2 13.5v-7A1.5 1.5 0 0 1 3.5 5z';
  const tower = 'M18.5 5H21a1 1 0 0 1 1 1v11.5a1 1 0 0 1-1 1h-2.5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1z';
  const paths: Record<string, string> = {
    cpu: 'M9 3v3M15 3v3M9 18v3M15 18v3M3 9h3M3 15h3M18 9h3M18 15h3M8 6h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2zM10 10h4v4h-4z',
    gpu: 'M2 7h18a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H2zM2 5v14M6 17v2M10 17v2M8.5 9.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM16 9.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5z',
    temp: 'M10 13.5V5a2 2 0 1 1 4 0v8.5a4 4 0 1 1-4 0zM12 9v6.5',
    memory: 'M3 7h18v9H3zM7 16v3M11 16v3M15 16v3M19 16v3M7 10v3M11 10v3M15 10v3',
    network: 'M8 20V5M4 9l4-4 4 4M16 4v15M12 15l4 4 4-4',
    chart: 'M3 12h4l3-8 4 16 3-8h4',
    bars: 'M5 20V11M10 20V4M15 20v-7M20 20v-4',
    bolt: 'M13 2 4 14h7l-1 8 9-12h-7z',
    disk: 'M5 4h14a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1zM12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM7.5 7.5h.01',
    board: 'M4 4h16v16H4zM8 8h5v5H8zM16 8v2M16 13v3M8 16h5',
    fan: 'M12 10.5C12 7 13 4 16 4C17.5 4 18 5.5 17 7C16 8.5 14 9.5 12 10.5M13.5 12C17 12 20 13 20 16C20 17.5 18.5 18 17 17C15.5 16 14.5 14 13.5 12M12 13.5C12 17 11 20 8 20C6.5 20 6 18.5 7 17C8 15.5 10 14.5 12 13.5M10.5 12C7 12 4 11 4 8C4 6.5 5.5 6 7 7C8.5 8 9.5 10 10.5 12',
    clock: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM12 7v5l3 2',
    down: 'M12 4v16M6 14l6 6 6-6',
    // Per il «Cambio pagina»: una pagina indietro, una avanti.
    back: 'M15 5l-7 7 7 7',
    forward: 'M9 5l7 7-7 7',
    up: 'M12 20V4M6 10l6-6 6 6',
    game: 'M7 8h10a4 4 0 0 1 4 4v2.5a2.5 2.5 0 0 1-4.7 1.2L15.5 14.5h-7l-.8 1.2A2.5 2.5 0 0 1 3 14.5V12a4 4 0 0 1 4-4zM8 10.5v3M6.5 12h3M15.5 11h.01M17.5 13h.01',
    // Per i pulsanti.
    playpause: 'M4 5.5v13l9-6.5zM16.5 6v12M20 6v12',
    prev: 'M19 5.5v13L8.5 12zM5 6v12',
    next: 'M5 5.5v13L15.5 12zM19 6v12',
    stop: 'M7 6h10a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H7a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1z',
    volume: 'M3.5 9.5H7l4.5-3.5v12L7 14.5H3.5zM15 9.2a4 4 0 0 1 0 5.6M17.6 6.5a7.6 7.6 0 0 1 0 11',
    volumelow: 'M5.5 9.5H9l4.5-3.5v12L9 14.5H5.5zM17 9.2a4 4 0 0 1 0 5.6',
    volup: 'M3.5 9.5H7l4.5-3.5v12L7 14.5H3.5zM15.5 12h5.5M18.2 9.2v5.6',
    voldown: 'M3.5 9.5H7l4.5-3.5v12L7 14.5H3.5zM15.5 12h5.5',
    mute: 'M3.5 9.5H7l4.5-3.5v12L7 14.5H3.5zM15.5 9.5l5 5M20.5 9.5l-5 5',
    music: 'M9 17.5V6l10-2v11.5M9 17.5a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0zM19 15.5a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0z',
    mic: 'M12 3a3 3 0 0 0-3 3v5a3 3 0 0 0 6 0V6a3 3 0 0 0-3-3zM6 11a6 6 0 0 0 12 0M12 17v4M9 21h6',
    micoff: 'M9 9.2V11a3 3 0 0 0 4.9 2.3M15 10.6V6a3 3 0 0 0-5.7-1.300M6 11a6 6 0 0 0 9.800 4.600M18 11a6 6 0 0 1-.4 2.200M12 17v4M9 21h6M4 4l16 16',
    page: 'M4 5h16a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1zM8.5 12h7M12.5 9l3 3-3 3',
    keyboard: 'M3 6.5h18a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1v-9a1 1 0 0 1 1-1zM6 10.2h.01M10 10.2h.01M14 10.2h.01M18 10.2h.01M6 13.8h.01M18 13.8h.01M9.5 13.8h5',
    launch: 'M14 4h6v6M20 4l-9 9M18 13.5V19a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5.5',
    globe: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.500 5.600 12 3z',
    folder: 'M3 7a1 1 0 0 1 1-1h5l2 2.5h9a1 1 0 0 1 1 1V18a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z',
    chat: 'M4 5h16a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1h-8l-5 4v-4H4a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1z',
    camera: 'M4 8h3l1.5-2.500h7L17 8h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1zM12 10.500a3 3 0 1 0 0 6 3 3 0 0 0 0-6z',
    home: 'M4 11l8-7 8 7M6 9.500V20h12V9.500M10 20v-6h4v6',
    star: 'M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.900L12 16.900l-5.200 2.800 1-5.900L3.500 9.700l5.900-.8z',
    power: 'M12 3v9M7 6.300a8 8 0 1 0 10 0',
    // Un computer da scrivania (schermo sul suo piede, con la torre accanto) e un grafico sui suoi assi.
    desktop: `${monitor}M8.5 15v3.5M5.5 18.5h6${tower}M19.7 8.2h.1M19.2 13.8h1.1`,
    graph: 'M4 4v15a1 1 0 0 0 1 1h15M7.5 15l3.5-4.5 3 2.5 5-6.5',
    // La scritta «HDR» nel suo riquadro, come la mostrano schermi e fotocamere (il riquadro è in «soft»).
    hdr: 'M4.6 9v6M7.8 9v6M4.6 12h3.2M10.4 9h.8a2.3 3 0 0 1 0 6h-.8zM16.2 15V9h1.5a1.65 1.65 0 0 1 0 3.3h-1.5M17.8 12.3l1.6 2.7',
    // Per il widget del riproduttore.
    play: 'M7.5 4.5v15l12-7.5z',
    pause: 'M7 5h3v14H7zM14 5h3v14h-3z',
    // Casuale e ripeti hanno lo stesso disegno di avanti e indietro: una punta piena e un filo (il filo è in «lines»).
    shuffle: 'M17.5 4v6l4-3zM17.5 14v6l4-3z',
    repeat: 'M16.5 3v6l4-3zM7.5 15v6l-4-3z',
    repeatone: 'M16.5 3v6l4-3zM7.5 15v6l-4-3z',
  };

  // Uno schermo con dentro il numero di una sua pagina (`screen1`…`screen9`): per i pulsanti che fanno cambiare
  // pagina a un altro dispositivo, così ogni tasto dice dove porta anche senza titolo. Lo schermo resta in secondo
  // piano (in «soft», con il contorno) e il numero ci sta sopra a tratto pieno.
  const screen = 'M5.5 5h13A2.5 2.5 0 0 1 21 7.5v9a2.5 2.5 0 0 1-2.5 2.5h-13A2.5 2.5 0 0 1 3 16.5v-9A2.5 2.5 0 0 1 5.5 5z';
  const digits = [
    'M10.4 10.3l2.1-1.8v7',
    'M9.7 10.7A2.3 2.3 0 1 1 13.7 12.3L9.7 15.5h4.7',
    'M9.9 8.5h4.2l-2.5 2.84A2.1 2.1 0 1 1 10.1 14.3',
    'M13.3 15.5v-7l-4 4.9h5.4',
    'M14.1 8.5h-3.6l-.4 3.4A2.3 2.3 0 1 1 10 14.3',
    'M9.8 13.3a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0-4.4 0C9.8 11 11.3 9.2 13.6 8.5',
    'M9.7 8.5h4.6l-3 7',
    'M10.2 10.3a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0-3.6 0M9.9 13.8a2.1 1.8 0 1 0 4.2 0a2.1 1.8 0 1 0-4.2 0',
    'M14.2 10.7a2.2 2.2 0 1 0-4.4 0a2.2 2.2 0 1 0 4.4 0C14.2 13 12.7 14.8 10.4 15.5',
  ];
  // La parte di un'icona che resta in secondo piano, come un vetro appena acceso: riempita leggera, e con
  // «outline» anche contornata più tenue del resto.
  const soft: Record<string, { d: string; outline?: boolean }> = {
    desktop: { d: monitor + tower },
    graph: { d: 'M7.5 15l3.5-4.5 3 2.5 5-6.5V17H7.5z' },
    hdr: { d: 'M3.5 4.5h17a2.5 2.5 0 0 1 2.5 2.5v10a2.5 2.5 0 0 1-2.5 2.5h-17A2.5 2.5 0 0 1 1 17V7a2.5 2.5 0 0 1 2.5-2.5z', outline: true },
  };
  digits.forEach((d, i) => {
    paths[`screen${i + 1}`] = d;
    soft[`screen${i + 1}`] = { d: screen, outline: true };
  });

  // I tratti che restano fili anche in un'icona piena: riempiti, i fili aperti diventerebbero macchie.
  const loop = 'M3.5 11.5V10a4 4 0 0 1 4-4h9M20.5 12.5V14a4 4 0 0 1-4 4h-9';
  const lines: Record<string, string> = {
    shuffle: 'M3 7h3.2c1.7 0 3 .8 4 2.3l3.6 5.4c1 1.5 2.300 2.300 4 2.300M3 17h3.200c1.200 0 2.200-.4 3-1.200M14.800 8.200c.8-.8 1.800-1.200 3-1.200',
    repeat: loop,
    repeatone: `${loop}M11 10.6l1.4-.9v4.8`,
  };
</script>

<script lang="ts">
  // «solid» riempie le forme chiuse: per i comandi del riproduttore, che si leggono meglio pieni.
  let { name, solid = false }: { name: string; solid?: boolean } = $props();
</script>

{#if paths[name]}
  <svg class="icon" viewBox="0 0 24 24" fill={solid ? 'currentColor' : 'none'} stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    {#if soft[name]}<path d={soft[name].d} fill="currentColor" fill-opacity="0.16" stroke-opacity={soft[name].outline ? 0.55 : 0} />{/if}
    <path d={paths[name]} />
    {#if lines[name]}<path d={lines[name]} fill="none" />{/if}
  </svg>
{/if}

<style>
  .icon {
    flex: none;
    width: 1.15em;
    height: 1.15em;
  }
</style>
