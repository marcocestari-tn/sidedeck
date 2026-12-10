// Gli altri dispositivi con la loro dashboard, visti dall'editor: servono ai pulsanti che fanno cambiare pagina a
// un altro dispositivo, per scegliere dove e per raccontare l'azione con i nomi veri. Li tiene aggiornati l'editor
// (Editor.svelte); su una dashboard l'elenco resta vuoto, perché lì di quell'azione arriva solo il tipo.

export type PeerPage = { id: string; name: string };
export type Peer = {
  /** Di chi è la dashboard: 'local' (questo PC) oppure l'identificativo di un dispositivo abbinato. */
  key: string;
  name: string;
  /** Le sue pagine, nell'ordine in cui si sfogliano; null finché non sono arrivate dal servizio. */
  pages: PeerPage[] | null;
};

class Peers {
  /** Tutti tranne quello di cui si sta modificando la dashboard. */
  list = $state.raw<Peer[]>([]);
  /** Di chi è la dashboard aperta nell'editor. */
  self = $state<string | null>(null);
}

export const peers = new Peers();
