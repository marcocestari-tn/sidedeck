import type { Component } from 'svelte';
import type { WidgetDef } from '../lib/layout';
import Value from './Value.svelte';
import Gauge from './Gauge.svelte';
import Chart from './Chart.svelte';
import Bars from './Bars.svelte';
import Net from './Net.svelte';
import Clock from './Clock.svelte';
import List from './List.svelte';
import Button from './Button.svelte';
import Spotify from './Spotify.svelte';
import Volume from './Volume.svelte';
import Pager from './Pager.svelte';

/** Tipo di widget → componente che lo disegna. Lo usano la dashboard e le anteprime dell'editor. */
export const widgetComponents: Record<string, Component<{ w: WidgetDef }>> = {
  value: Value,
  // Gli FPS sono un «Valore» che nasce già pronto e mostra accanto al titolo il gioco che sta seguendo.
  fps: Value,
  gauge: Gauge,
  chart: Chart,
  bars: Bars,
  net: Net,
  clock: Clock,
  list: List,
  button: Button,
  spotify: Spotify,
  volume: Volume,
  pager: Pager,
};
