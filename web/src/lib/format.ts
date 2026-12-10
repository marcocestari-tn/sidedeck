import { tr } from './i18n';

export type Formatted = { text: string; unit: string };

const NA: Formatted = { text: '–', unit: '' };

/** Valore e unità pronti da mostrare, in base al tipo di sensore della libreria. */
export function fmt(v: number | null | undefined, type: string | undefined): Formatted {
  if (v === null || v === undefined || Number.isNaN(v)) return NA;
  switch (type) {
    case 'Load':
    case 'Control':
    case 'Level':
      return { text: v.toFixed(0), unit: '%' };
    case 'Temperature':
      return { text: v.toFixed(0), unit: '°C' };
    case 'Fan':
      return { text: v.toFixed(0), unit: 'RPM' };
    case 'Power':
      return { text: v >= 100 ? v.toFixed(0) : v.toFixed(1), unit: 'W' };
    case 'Voltage':
      return { text: v.toFixed(2), unit: 'V' };
    case 'Clock':
      return v >= 1000 ? { text: (v / 1000).toFixed(2), unit: 'GHz' } : { text: v.toFixed(0), unit: 'MHz' };
    case 'SmallData':
      return v >= 1024 ? { text: (v / 1024).toFixed(1), unit: 'GB' } : { text: v.toFixed(0), unit: 'MB' };
    case 'Data':
      return { text: v.toFixed(1), unit: 'GB' };
    case 'Throughput':
      return rate(v);
    case 'Fps':
      return { text: v.toFixed(0), unit: 'FPS' };
    case 'FrameTime':
      // 17 ms a 60 FPS, 6.9 a 144: il decimale conta solo sotto i dieci, e così il numero resta corto come gli FPS.
      return { text: v >= 10 ? v.toFixed(0) : v.toFixed(1), unit: 'ms' };
    default:
      return { text: v.toFixed(1), unit: '' };
  }
}

const TYPE_LABELS: Record<string, string> = {
  Load: tr('lib.format.sensor.load'),
  Temperature: tr('lib.format.sensor.temperature'),
  Fan: tr('lib.format.sensor.fan'),
  Power: tr('lib.format.sensor.power'),
  Clock: tr('lib.format.sensor.clock'),
  Voltage: tr('lib.format.sensor.voltage'),
  Current: tr('lib.format.sensor.current'),
  Data: tr('lib.format.sensor.data'),
  SmallData: tr('lib.format.sensor.smallData'),
  Throughput: tr('lib.format.sensor.throughput'),
  Fps: tr('lib.format.sensor.fps'),
  FrameTime: tr('lib.format.sensor.frameTime'),
  Control: tr('lib.format.sensor.control'),
  Level: tr('lib.format.sensor.level'),
  Factor: tr('lib.format.sensor.factor'),
  Flow: tr('lib.format.sensor.flow'),
  Energy: tr('lib.format.sensor.energy'),
  Noise: tr('lib.format.sensor.noise'),
  Humidity: tr('lib.format.sensor.humidity'),
};

/** Nome in italiano del tipo di sensore. */
export function typeLabel(type: string): string {
  return TYPE_LABELS[type] ?? type;
}

/** Byte al secondo in forma leggibile. */
export function rate(bytesPerSec: number): Formatted {
  const kb = bytesPerSec / 1024;
  if (kb < 1000) return { text: kb < 10 ? kb.toFixed(1) : kb.toFixed(0), unit: 'KB/s' };
  const mb = kb / 1024;
  if (mb < 1000) return { text: mb < 10 ? mb.toFixed(2) : mb.toFixed(1), unit: 'MB/s' };
  return { text: (mb / 1024).toFixed(2), unit: 'GB/s' };
}

/**
 * L'unità in cui il sensore dà il valore, prima che fmt lo renda leggibile: è quella in cui si scrivono
 * le soglie di colore. Cambia rispetto a quella mostrata per frequenze (MHz anche quando si legge GHz),
 * memoria della scheda video (MB) e velocità di rete (byte al secondo).
 */
export function rawUnit(type: string | undefined): string {
  switch (type) {
    case 'Clock':
      return 'MHz';
    case 'SmallData':
      return 'MB';
    case 'Throughput':
      return 'B/s';
    default:
      return type ? fmt(0, type).unit : '';
  }
}

/** Un valore grezzo scritto in modo leggibile, senza conversioni: per dire "adesso vale…" accanto alle soglie. */
export function rawText(v: number): string {
  return Math.abs(v) >= 100 ? v.toFixed(0) : String(Math.round(v * 10) / 10);
}

/** Fondo scala naturale per i tipi che ne hanno uno. */
/** Quante unità del sensore ne fanno una di quelle scritte: 1000 MHz in un GHz, 1024 KB in un MB. */
const PER: Record<string, number> = { GHz: 1000, 'KB/s': 1024, 'MB/s': 1024 ** 2, 'GB/s': 1024 ** 3 };

/**
 * I riferimenti di un grafico: il fondo scala e la sua metà, nella stessa unità. Non passano dall'arrotondamento
 * dei valori sulla card: lì 12,5 FPS si legge 13, ma come metà di 25 sarebbe sbagliato.
 */
export function scaleMarks(max: number, type: string | undefined): { top: string; half: string; unit: string } {
  const unit = fmt(max, type).unit;
  const per = type === 'SmallData' && unit === 'GB' ? 1024 : (PER[unit] ?? 1);
  const text = (v: number) => String(v / per >= 100 ? Math.round(v / per) : Number((v / per).toPrecision(3)));
  return { top: text(max), half: text(max / 2), unit };
}

export function naturalMax(type: string | undefined): number | null {
  return type === 'Load' || type === 'Control' || type === 'Level' || type === 'Temperature' ? 100 : null;
}
