// Lampeggio dei widget in allarme: un solo orologio per tutti, così lampeggiano insieme.
// Niente animazioni CSS: su tablet economici un'animazione continua costa più di un core intero.
// Qui cambia solo una classe, circa una volta al secondo, e solo mentre c'è almeno un allarme.

class Blink {
  /** true = fase "accesa" (contorno colorato). A riposo resta accesa. */
  on = $state(true);
}

export const blink = new Blink();

// Chi ha chiesto meno animazioni al proprio sistema vede l'allarme fisso, senza lampeggio.
const still = typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
const PERIOD_MS = 700;

let users = 0;
let timer: ReturnType<typeof setInterval> | undefined;

/** Conta un widget in allarme; restituisce la funzione che lo toglie dal conteggio. */
function useBlink(): () => void {
  users++;
  if (!timer && !still) timer = setInterval(() => (blink.on = !blink.on), PERIOD_MS);
  return () => {
    if (--users > 0 || !timer) return;
    clearInterval(timer);
    timer = undefined;
    blink.on = true;
  };
}

/** Il lampeggio resta acceso finché la condizione è vera. Da chiamare una volta, nello script del widget. */
export function blinkWhile(alarm: () => unknown) {
  $effect(() => {
    if (alarm()) return useBlink();
  });
}
