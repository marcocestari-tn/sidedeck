<script lang="ts" module>
  // Le icone a tratto dell'editor, in un posto solo: ogni pulsante le prende da qui per nome.
  const PATHS = {
    x: 'M6 6l12 12M18 6 6 18',
    plus: 'M12 5v14M5 12h14',
    pencil: 'M12 20h9M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z',
    trash: 'M4 7h16M10 11v6M14 11v6M6 7l1 12a1 1 0 0 0 1 1h8a1 1 0 0 0 1-1l1-12M9 7V4h6v3',
    bell: 'M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9M10.3 21a1.94 1.94 0 0 0 3.4 0',
    copy: 'M9 9h10a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1V10a1 1 0 0 1 1-1zM5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1',
    place: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM16.5 14v6M13.5 17h6',
    reset: 'M4 5v5h5M4.6 14a8 8 0 1 0 1.7-7.6L4 10',
    swap: 'M7 4 3 8l4 4M3 8h14M17 20l4-4-4-4M21 16H7',
    grip: 'M9 6h.01M15 6h.01M9 12h.01M15 12h.01M9 18h.01M15 18h.01',
    gear: 'M12 9a3 3 0 1 0 0 6a3 3 0 0 0 0-6ZM19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.9 2.9l-.1-.1a1.7 1.7 0 0 0-2.800 1.200V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-2.800-1.200l-.1.1a2 2 0 1 1-2.9-2.9l.1-.1a1.7 1.7 0 0 0-1.200-2.800H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.200-2.800l-.1-.1a2 2 0 1 1 2.900-2.900l.1.1a1.7 1.7 0 0 0 2.800-1.200V3a2 2 0 1 1 4 0v.1a1.700 1.700 0 0 0 2.800 1.200l.1-.1a2 2 0 1 1 2.900 2.900l-.1.1a1.700 1.700 0 0 0 1.200 2.800H21a2 2 0 1 1 0 4h-.1a1.700 1.700 0 0 0-1.500 1Z',
    qr: 'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h2v2M20 14v2M16 20h4M18 17v3',
    download: 'M12 3v12M7.5 10.5 12 15l4.5-4.5M4 17v3h16v-3',
    upload: 'M12 15V3M7.5 7.5 12 3l4.5 4.500M4 17v3h16v-3',
    drop: 'M12 4v11M7 11l5 5 5-5M5 20h14',
    wifi: 'M2 8.8a15 15 0 0 1 20 0M5 12.5a10.5 10.5 0 0 1 14 0M8.5 16.2a6 6 0 0 1 7 0M12 20h.01',
    screen: 'M3 5h18v11H3zM8 20h8M12 16v4',
    pulse: 'M3 12h4l3-8 4 16 3-8h4',
    done: 'M12 2a10 10 0 1 0 0 20a10 10 0 0 0 0-20ZM7.5 12.5l3 3 6-6.5',
  } as const;
  export type GlyphName = keyof typeof PATHS;
</script>

<script lang="ts">
  let { name, size = 16, stroke = 2 }: { name: GlyphName; size?: number; stroke?: number } = $props();
</script>

<svg viewBox="0 0 24 24" width={size} height={size} fill="none" stroke="currentColor" stroke-width={stroke} stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d={PATHS[name]} /></svg>
