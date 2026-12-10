// Le immagini dei pulsanti: stanno sul PC, ognuna con un identificativo ricavato dal suo contenuto, e nel layout
// c'è solo quell'identificativo ("image" del widget). Qui si chiedono e si caricano.

/** L'indirizzo da cui una pagina (dashboard o editor) prende un'immagine. */
export const imageUrl = (id: string) => `/api/images/${id}`;

type Result = { id: string } | { error: string };

async function send(path: string, init: RequestInit): Promise<Result> {
  try {
    const res = await fetch(path, { method: 'POST', ...init });
    const body = await res.json().catch(() => ({}));
    return res.ok && typeof body.id === 'string' ? { id: body.id } : { error: body.error ?? 'Il servizio non ha accettato l’immagine.' };
  } catch {
    return { error: 'Il servizio non risponde.' };
  }
}

/**
 * L'icona di quello che un pulsante apre: quella che Windows mostra per un programma, un file o una cartella, oppure
 * quella di un sito (chiesta al sito stesso). La prende sul PC il programma di supporto.
 */
export function appIcon(target: string): Promise<Result> {
  return send('/api/admin/images/app', { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ target }) });
}

/** Lato più lungo, in pixel, di un'immagine caricata: sul tablet un tasto non è mai più grande di così. */
const SIDE = 256;

/** Un'immagine scelta dal PC: rimpicciolita a misura di tasto e salvata come PNG, qualunque cosa fosse. */
export async function uploadImage(file: File): Promise<Result> {
  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file);
  } catch {
    return { error: 'Questo file non è un’immagine che il browser sa leggere.' };
  }
  const scale = Math.min(1, SIDE / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  const ctx = canvas.getContext('2d')!;
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  bitmap.close();
  const png = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'));
  if (!png) return { error: 'Non sono riuscito a preparare l’immagine.' };
  return send('/api/admin/images', { headers: { 'Content-Type': 'image/png' }, body: png });
}

