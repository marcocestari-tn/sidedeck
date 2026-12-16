# SideDeck — orientamento per chi apre il progetto

## Cos'è

SideDeck trasforma un tablet (o qualunque browser) in un pannello accanto al PC.

- Un **servizio Windows** legge i sensori del PC (temperature, carichi, potenze, rete, FPS) e serve una **dashboard** via HTTP e WebSocket.
- La dashboard si apre dal browser del dispositivo, **senza installare niente**: è la strada che resta sempre valida, su qualsiasi dispositivo.
- Per Android c'è in più un'**app facoltativa** (`android/`, il «guscio»): mostra la stessa pagina e aggiunge quello che un browser non può fare, cioè spegnere e riaccendere lo schermo insieme al PC.
- Il widget **Spotify** mostra il brano che Spotify sta suonando sul PC (copertina, titolo, a che punto è) e lo comanda: pausa, avanti, indietro, casuale, ripeti, spostamento nel brano. È un vetro come i tasti, tinto del colore della copertina.
- Il widget **Volume** mostra il volume del PC su una barra che si trascina, con accanto quattro tasti di vetro: volume giù, muto, volume su, microfono.
- Il widget **Cambio pagina** sfoglia la dashboard di un altro dispositivo: due tasti di vetro, indietro e avanti, con sopra il suo nome.
- Dal PC, e solo dal PC, un **editor WYSIWYG** (`http://localhost:8750/editor`) configura tutto: ogni modifica arriva subito agli schermi collegati.
- Ogni dispositivo abbinato ha **la sua dashboard**; una dashboard ha una o più **pagine** che sul dispositivo si scorrono di lato; ogni pagina è una griglia di **widget**.
- I widget **Pulsante** fanno cose: cambiano pagina, comandano musica e volume, premono una scorciatoia, aprono un programma o un sito. Sono tasti di vetro (lastra traslucida, bordo fatto di luce, angoli morbidi; non il vetro lucido «a mezzaluna»), con un colore a scelta e, volendo, l'icona vera del programma o un'immagine dell'utente. I tasti «Muto» e «Microfono» **mostrano lo stato vero del PC**: mentre è muto hanno l'icona sbarrata su vetro rosso, così si vede se il tocco ha avuto effetto.

## Principi del progetto

- Prodotto **molto curato**: aspetto, testi e dettagli contano quanto il funzionamento.
- Sulla dashboard **niente scorrimento verticale** e **testi grandi**: si legge da lontano.
- **L'editor mostra esattamente quello che c'è nel file di configurazione**: niente impostazioni nascoste, niente regole che scelgono al posto dell'utente (i sensori sono identificativi espliciti). Spostare qualcosa in una finestra va bene solo se nel pannello resta visibile che c'è.
- **Componenti riutilizzabili, niente ripetizioni**: i pezzi comuni dell'editor stanno in `web/src/editor/ui/`. Schema fisso: una **matita** accanto all'elemento apre la sua **finestra** (`Dialog`); l'eliminazione è il pulsante **rosso nel footer a sinistra**; la X rossa a sinistra di una riga la toglie. Niente controlli sparsi, niente funzioni «che tanto non servono».
- **Niente codice legacy**: finché il progetto è giovane i formati dei dati possono cambiare senza conversioni automatiche. Chi cambia un formato lo scrive nelle note della versione, con cosa va sistemato a mano.
- **Niente annulla/ripristina** nell'editor.
- I commenti nel codice sono **in italiano**.
- **Più lingue, da subito**: nessun testo per chi usa SideDeck sta scritto nel codice. Stanno nei file di `locales/`, uno per lingua (italiano e inglese; le altre le aggiunge chi vuole, con un file). Vedi «Lingue».
- **Ogni pubblicazione alza la versione** (patch per le correzioni, minor per le novità): il numero sta nei due `.csproj`, in `tools/installer/SideDeck.iss`, in `web/package.json` e nel manifest Android.

## Mappa del repository

| Percorso | Cosa contiene |
|---|---|
| `src/SideDeck.Service/` | Il servizio (ASP.NET Core, .NET 8, `net8.0-windows`). Serve anche le pagine compilate da `wwwroot/` (generata, fuori da Git). |
| `src/SideDeck.Helper/` | Il programma di supporto: gira nella sessione dell'utente, esegue le azioni dei pulsanti (`Program.cs`), prende le icone dei programmi (`AppIcon.cs`) e dei siti (`SiteIcon.cs`), legge e comanda Spotify (`NowPlaying.cs`, `PlayerWatch.cs`), legge se audio e microfono sono muti e a che volume è l'audio, e lo cambia (`PcAudio.cs`, `StateWatch.cs`) e mostra l'icona di SideDeck accanto all'orologio di Windows (`Tray.cs`). Niente WinForms né WPF: chiamate dirette a Windows, più due librerie: quella di Microsoft per le interfacce di Windows (viene dalla versione di Windows nel `TargetFramework`), usata per il riproduttore, e NAudio (pacchetto `NAudio.Wasapi`, fissato alla 2.4.0: le 3.x vogliono .NET 9), usata per l'audio. |
| `src/SideDeck.Shared/` | Codice compilato in entrambi (`ButtonAction.cs`: le azioni dei pulsanti e i tasti ammessi; `PlayerCommand.cs`: i comandi del widget Spotify; `VolumeCommand.cs`: quelli del widget Volume (quelli del Cambio pagina, che il programma di supporto non vede, stanno nel servizio: `PagerCommand.cs`); `PcState.cs`: gli stati del PC che un tasto può mostrare). |
| `web/` | Le pagine: Svelte 5 (runes) + Vite + TypeScript. Due ingressi: `index.html` (dashboard) e `editor.html`. |
| `locales/` | I testi, un file JSON per lingua (`it.json`, `en.json`): li leggono le pagine, il servizio e il programma di supporto. Vedi «Lingue». |
| `tools/check-locales.mjs` | `node tools/check-locales.mjs`: confronta ogni lingua con l'inglese (testi mancanti, di troppo, segnaposto diversi) e cerca nel codice le chiavi che non esistono. |
| `tools/installer/` | `SideDeck.iss` (Inno Setup 6) e `test-installer.ps1` (prova dell'installer sul programma vero, da amministratore: aggiorna, disinstalla, reinstalla; allineato ai file dati di oggi ma **non più eseguito** da allora). |
| `tools/sensor-probe/` | Programma a parte che elenca i sensori visti dalla libreria; il suo output resta fuori da Git. |
| `android/` | Il guscio Android (Java, senza librerie) e `build.ps1` che lo compila. Vedi «Guscio Android». |
| `assets/` | L'icona e lo script che la disegna (`make-icons.ps1`). |
| `third_party/` | Crediti (`CREDITS.txt`) e licenza del driver PawnIO. Il suo programma di installazione **non è nel repository**: va messo in `third_party/pawnio/` prima di costruire l'installer (vedi `third_party/pawnio/README.md`). Lo stesso per PresentMon, da cui arrivano gli FPS: va messo in `third_party/presentmon/` (vedi il suo `README.md` e «FPS»); senza, tutto il resto si compila e funziona. |
| `docs/media/` | Immagini e video usati dal README. |
| `dist/` | **Fuori da Git.** L'output di pubblicazione e l'installer. |

## Il servizio (`src/SideDeck.Service`)

- **`Program.cs`** — avvio, guardie, API e WebSocket.
  - Ascolta su `localhost:8750`; con l'accesso dalla rete aperto, su tutte le schede.
  - `IsLocal` = richiesta da loopback **e** indirizzo `localhost`/`127.0.0.1`/`[::1]` nella barra. `IsLocalControl` aggiunge il controllo dell'`Origin`.
  - `/editor` e `/api/admin/*` rispondono **solo** a `IsLocalControl` (403 agli altri), anche a rete aperta.
  - Da fuori del PC, `/ws` e `/api/*` (tranne `/api/session` e `/api/pair`) vogliono il cookie di un dispositivo abbinato (401 altrimenti).
  - `OwnerOf(ctx)` dice di chi è la dashboard: `local` (browser del PC) o l'identificativo del dispositivo.
- **`SensorHub.cs`** — legge i sensori (LibreHardwareMonitorLib) su un thread a cadenza fissa, tiene catalogo, ultimo campione e storico, distribuisce i messaggi ai client. Sensori completi solo da amministratore con il driver PawnIO. Lo storico è in memoria, per ogni sensore: gli ultimi `HistoryMinutes` minuti (60; `appsettings.json`), e riparte da zero a ogni avvio del servizio.
- **`DashboardStore.cs`** — le dashboard (`dashboards.json`): lettura, `Validate`, salvataggio differito, `ForDisplay`, `ActionOf`.
- **`LayoutRecipe.cs`** + **`Layouts/default.json`, `Layouts/samples.json`** — le «ricette»: layout predefinito e un widget di esempio per tipo. Indicano i sensori con regole (`"sensor": {hwType, type, name}`) che all'avvio diventano identificativi veri di questo PC.
- **Salvataggio delle dashboard** (`DashboardStore`): va su disco 400 ms dopo l'ultima modifica (durante un trascinamento ne arrivano molte); allo spegnimento del servizio `Flush()` scrive subito quello che aspetta. Una prova che modifica e poi ferma il servizio deve trovare la modifica al riavvio.
- **`Pairing.cs`** (`DeviceStore`) — abbinamento: un invito (codice corto o QR) vale una volta e dura pochi minuti; poi il dispositivo si presenta con il cookie `sidedeck_device`. Su disco resta solo l'impronta del segreto (`devices.json`).
- **`Prefs.cs`** — impostazioni generali (`prefs.json`): l'orologio a PC spento e la lingua (`language`). **`FpsMonitor.cs`** — FPS del gioco in esecuzione, e gli stessi fotogrammi in millisecondi (sensori `/sidedeck/fps/frametime`, la durata media, e `/sidedeck/fps/frametime-max`, il più lento dell'ultima lettura: lo scatto che la media non fa vedere; tipo `FrameTime`). Vedi «FPS». **`LanAccess.cs`** — apre/chiude l'accesso dalla rete: regola del firewall e indirizzo di ascolto insieme. **`JsonFile.cs`** — scrittura sicura dei file dati.
- **`HelperLink.cs`** — il canale verso il programma di supporto (vedi «Pulsanti»).
- **`PlayerHub.cs`** — cosa sta suonando Spotify e le ultime copertine, in memoria (vedi «Widget Spotify»).
- **`StateHub.cs`** — se l'audio e il microfono del PC sono muti e a che volume è l'audio, in memoria (vedi «Tasti che mostrano uno stato» e «Widget Volume»).
- **`ImageStore.cs`** — le immagini dei pulsanti: file PNG in `images\` nella cartella dati, con un identificativo ricavato dal contenuto (16 cifre esadecimali). Nel layout c'è solo l'identificativo (`image` del widget). Entrano solo PNG fino a 512 KB e 1024 px di lato; all'avvio si tolgono quelle che nessuna dashboard usa più.

### Modello dati: `dashboards.json`

Mappa proprietario → dashboard. Chi non ne ha una vede quella predefinita.

```json
{ "name": "…",
  "orientation": "portrait", "haptics": true,
  "grid": { "cols": 24, "rows": 16, "gap": 12, "padding": 14 },
  "pages": [ { "id": "p1", "name": "facoltativo", "widgets": [ { "id": "…", "type": "gauge", "x": 0, "y": 0, "w": 3, "h": 3, … } ] } ],
  "parked": [ … ] }
```

Regole di `Validate`: griglia 1–48 (spazi 0–64); da 1 a 12 pagine con `id` unico; identificativi dei widget unici in tutta la dashboard; al massimo 200 widget; nessun widget fuori griglia o sovrapposto nella stessa pagina; di un pulsante l'`action` deve essere scritta esattamente come previsto, `color` è `#rrggbb` e `image` è un identificativo di immagine; di un cambio pagina `device`, se c'è, è un testo corto. `parked` (l'«appoggio»: widget messi da parte, comuni a tutte le pagine) non viene controllato; lì di un widget conta la misura, non la posizione. La griglia è la stessa per tutte le pagine. Con più di una pagina, in fondo allo schermo c'è una fascia di 20 px per i pallini.

Tipi di widget: `gauge`, `value`, `list`, `clock`, `button`, `fps`, `spotify`, `volume`, `pager`, `chart`, `bars`, `net` (vedi `web/src/lib/widgetTypes.ts` e `layout.ts`).

L'indicatore (`gauge`) può avere un **anello sottile** (`ring`: `sensors`, `agg`, `max`, `color`, `thresholds`): un secondo valore disegnato attorno all'arco, con lo stesso giro, e scritto sotto il numero grande nel colore dell'anello (per esempio la frequenza della memoria della scheda video). Senza fondo scala, né scritto né del tipo di sensore, l'anello resta vuoto e l'editor lo dice. Nell'editor è la sezione «Anello sottile» (flag `ring` del tipo), con la stessa finestra dei valori (`ValueDialog`, `kind="ring"`).
Schermi di forma diversa (tablet in orizzontale, telefono in verticale):
- **Verso dello schermo** (`orientation` nel layout: `landscape`, `portrait`, o assente = segue il dispositivo). Si sceglie in «Personalizza dashboard» (`editor/DashboardDialog.svelte`). Se c'è, lo schermo resta in quel verso, e i modi sono due (`holdOrientation` in `App.svelte`): dentro l'app Android la pagina lo dice all'app, che lo fa sempre; in un browser la pagina lo chiede con `screen.orientation.lock`, che è concesso solo a schermo intero, e i rifiuti si ignorano. L'editor disegna l'anteprima in quel verso (`layoutOps.oriented`).
- **Vibrazione al tocco** (`haptics` nel layout: `true`, o assente = spenta). Si accende in «Personalizza dashboard», quindi dispositivo per dispositivo. La pagina della dashboard chiama `navigator.vibrate` (`lib/live.svelte.ts`: un colpo al tocco di un pulsante, due se il PC non lo esegue); dove il browser non la sa fare non succede niente.
- **Misure dei widget** (`minFor`/`sizeFor` in `widgetTypes.ts`): `min` e `size` sono in blocchi di una griglia 12 × 8 su 1280 × 800, cioè uno spazio in pixel; su un'altra griglia o un altro schermo diventano i blocchi che coprono lo stesso spazio (su schermi più grandi cresce con lo schermo). Servono griglia **e** schermo del dispositivo. Sul tablet (24 × 16 a 1280 × 800) i numeri sono quelli di sempre: chi tocca la regola lo ricontrolla. Un tipo `square` (il pulsante) ha l'altezza ricavata dalla larghezza: nasce quadrato qualunque sia la forma dei blocchi.
- **Griglia adatta allo schermo** (`misfit`/`fitGrid` in `layoutOps.ts`): quando i blocchi vengono più del doppio larghi che alti (o il contrario), «Personalizza dashboard» lo dice e offre un pulsante con i numeri proposti. È sempre un clic dell'utente: mai all'abbinamento o al collegamento, perché lo schermo dichiarato cambia (a finestra, a schermo intero, ruotato).

Backup (`/api/admin/backup`, `/api/admin/restore`): formato 2, `{app, kind:"backup", format:2, created, dashboards, images, prefs, devices}` (`images`: le immagini usate, in base64 per identificativo); i formati precedenti sono rifiutati.

### API principali

- Tutti: `GET /api/status`, `GET /api/session`, `POST /api/pair`.
- Dispositivi abbinati e PC: `GET /api/layout` (la propria dashboard, versione `ForDisplay`), `GET /api/images/{id}`, `GET /api/player/cover/{id}` (la copertina del brano in corso), `/ws`.
- Solo dal PC: `GET|PUT|DELETE /api/admin/dashboards/{owner}`, `POST …/{owner}/page`, `POST /api/admin/images` (PNG nel corpo), `POST /api/admin/images/app` (`{target}`: icona di un programma o di un sito), `GET /api/admin/samples`, `GET /api/admin/state`, `/api/admin/pairing`, `/api/admin/devices/{id}`, `/api/admin/settings`, `/api/admin/backup`, `/api/admin/restore`, `/api/admin/lan`, `/api/admin/fps`, `POST /api/shutdown`.

### WebSocket `/ws`

- Dal servizio: `hello` (stato, catalogo sensori, dashboard, quanto storico c'è e ogni quanto arriva un campione (`historyLength`, `intervalMs`), impronta `build`: se cambia la pagina si ricarica), `sample` (valori, ogni secondo), `layout`, `settings`, `history`, `page` (gli schermi di una dashboard cambiano pagina: con `page` vanno a quella, perché l'ha aperta l'editor o lo chiede un pulsante di un altro dispositivo; con `step`, 1 o -1, a quella dopo o a quella prima, perché lo chiede un widget «Cambio pagina»), `dashboard` (solo agli editor: `{owner, by}`, una dashboard è cambiata e quale editor l'ha cambiata), `pressed` (esito di un pulsante, o di un comando a Spotify non riuscito), `player` (cosa sta suonando Spotify; c'è anche dentro `hello`), `states` (`states`: `{mute, micMute}`, vero, falso o `null` se non si sa; `volume`: da 0 a 100, o `null`; ci sono anche dentro `hello`).
- `settings` porta anche `language`: se non è quella con cui la pagina è partita, la pagina si ricarica.
- Dalla pagina: `device` (ruolo `display`/`editor`, misure dello schermo), `history` (`{idx, n}`: lo storico di quei sensori, gli ultimi `n` campioni; quanti sensori e quanti campioni lo decide il servizio), `press` (`{id}`: è stato toccato un pulsante), `player` (`{id, command, position?}`: il widget Spotify chiede qualcosa al riproduttore), `volume` (`{id, command, level?}`: il widget Volume chiede qualcosa all'audio del PC), `pager` (`{id, command}`: il widget Cambio pagina chiede di sfogliare un altro dispositivo).

## FPS

Gli FPS li misura **PresentMon** (di Intel, licenza MIT), lo strumento da cui li prendono anche i programmi dei produttori di schede video. SideDeck non ascolta gli eventi di Windows a mano: lo ha fatto fino alla 1.0.0, ed era una ruota già inventata.

- **Come**: il servizio avvia `presentmon\PresentMon.exe`, che sta accanto a lui (percorso intero, opzioni fisse, nessuna finestra), e ne legge le righe: una per fotogramma presentato, con il programma, la superficie su cui presenta e i millisecondi passati dal fotogramma precedente (`MsBetweenPresents`) già calcolati. Le colonne si cercano **per nome** nella prima riga; i numeri sono col punto qualunque sia la lingua di Windows.
- **Cosa resta di SideDeck** (`FpsMonitor.cs`): decidere quale programma è «il gioco» (quello, fuori dall'elenco `NotGames`, che presenta più fotogrammi con continuità: il servizio non vede la finestra in primo piano), e fare minimo, medio e massimo degli ultimi minuti. Di un programma con più superfici vale la più svelta.
- **Opzioni**: `--no_track_gpu` e `--no_track_input` spengono misure che qui non si mostrano e costano. Resta acceso il percorso fino allo schermo: è quello che fa vedere anche i giochi Vulkan e OpenGL.
- **Non mostrate, e non provate qui**: la latenza dal clic all'immagine (colonna `MsClickToPhotonLatency`, togliendo `--no_track_input`; nelle prove fatte era sempre «NA», perché vale solo per i fotogrammi che seguono un clic) e il tipo di fotogramma, vero o generato (`--track_frame_type`, che PresentMon dà come opzione in prova e che vuole la collaborazione del gioco o del driver). PresentMon ha le opzioni: se funzionano e come mostrarle è da verificare con un gioco vero.
- **L'ascolto** ha il nome della copia (`SideDeckFps.<porta>`): due copie non se lo chiudono a vicenda e non si tocca quello di chi usa PresentMon per conto suo. Se viene chiuso da fuori PresentMon finisce e il servizio lo riavvia (dopo 2 secondi, poi il doppio, fino a 60). All'arresto del servizio è PresentMon stesso a chiuderlo (`--terminate_existing_session`); dopo un arresto brusco resta aperto, e lo chiude il prossimo avvio (`--stop_existing_session`).
- **PresentMon si chiude col servizio** anche quando il servizio viene chiuso di colpo (l'installer lo fa): è legato alla sua vita con un «job» di Windows. Altrimenti resterebbe acceso da solo, come LocalSystem, tenendo occupato il suo file.
- **Permessi**: amministratore (il servizio lo è) o gruppo «Performance Log Users». Senza, o senza il file, gli FPS restano senza valore e il registro dice perché.
- **Il file** va messo in `third_party/presentmon/` (`PresentMon-<versione>-x64.exe`, non modificato e firmato da Intel; nel repository c'è solo la sua licenza, vedi `third_party/presentmon/README.md`): il progetto del servizio lo copia in `presentmon\` accanto al programma. Per aggiornarlo si sostituisce il file, si controllano firma e impronta, si rifà la prova qui sotto e si aggiornano versione e impronta in `third_party/presentmon/README.md` e nei crediti.
- **Costo misurato** (2.6.1): 14 MB; quasi niente processore a schermo fermo, circa l'1 % di un core quando il desktop e un programma disegnano di continuo.
- **Provarlo**: sull'istanza di prova, con un programma che disegna di continuo e non è in `NotGames` (Blender con un'animazione in corso). `GET /api/admin/fps` dice chi presenta, a quanti fotogrammi e chi è seguito. Da provare anche: `logman stop SideDeckFps.8751 -ets` (deve riaprirsi), l'istanza chiusa di colpo (PresentMon deve sparire con lei) e il riavvio dopo.

## Lingue

Un file per lingua in `locales/`, lo stesso per pagine, servizio e programma di supporto: chi aggiunge una lingua aggiunge **un file** (`de.json`) e la trova nelle Impostazioni.

- **Formato**: un oggetto JSON a più livelli. Un testo si chiama col suo percorso (`editor.page.title`), i segnaposto sono tra graffe (`{name}`). `$language` è il nome della lingua scritto nella lingua stessa. Un testo che cambia col numero è un oggetto con le forme (`one`, `other`…), scelto col parametro `count` (solo nelle pagine). Grassetto e collegamenti dentro una frase si scrivono `<b>…</b>` e `<a1>…</a1>`: gli indirizzi li dà il codice, mai il file.
- **L'inglese è il riferimento**: quello che manca in una lingua si prende da `en.json`. `node tools/check-locales.mjs` dice cosa manca e cosa non torna.
- **Dove sta ogni cosa**: `common` (parole comuni), `editor.*`, `app` (dashboard, abbinamento, PC spento), `widget.*`, `type.*` (i tipi di widget), `action.*` (le azioni dei pulsanti), `lib.*`, `service.*` (i messaggi del servizio), `helper.*` (programma di supporto e menu dell'icona), `sensor.*` (i sensori calcolati dal servizio), `recipe.*` (titoli ed etichette con cui nascono il layout predefinito e i widget di esempio).
- **Nelle pagine** (`web/src/lib/i18n.ts`): `tr(chiave, parametri)`. La lingua si carica **prima** di montare la pagina (`start()` in `main.ts` ed `editor.ts`, che importano l'app solo dopo) e quando cambia la pagina **si ricarica**: `tr()` non è reattiva e si può usare dappertutto, anche nelle tabelle scritte in cima a un modulo. Si chiama `tr` e non `t`, che nel codice è una variabile comune. `lib/Rich.svelte` mostra una frase con grassetto o collegamenti; **mai `{@html}`** con un testo tradotto. Date e numeri usano `language()`; un'ora usa `clockOptions` (la lingua è quella scelta, ma 24 ore o AM/PM restano quelli del dispositivo).
- **Nel servizio e nel programma di supporto** (`src/SideDeck.Shared/Texts.cs`): `Texts.T("chiave", ("nome", valore))`. I file vengono copiati in `locales\` accanto ai programmi. I messaggi di log restano in italiano: non sono per chi usa il programma.
- **Quale lingua**: quella scelta nelle Impostazioni (`language` in `prefs.json`); finché non se ne sceglie una, quella di Windows se c'è il suo file, altrimenti l'inglese (`Texts.Default`). Le Impostazioni mostrano sempre quella in uso. Vale per editor, dashboard di tutti i dispositivi e icona accanto all'orologio.
- **Come arriva**: `/api/session` la dice a tutti, anche a chi non è abbinato (la pagina dell'abbinamento va scritta in quella lingua); sta anche in `settings`. Al programma di supporto il servizio la dice sulla pipe con una riga `{"lang": "it"}`, al collegamento e a ogni cambio.
- **I file arrivano da chiunque**: una lingua vale solo se il suo codice è il nome di un file trovato e ha la forma di un codice (`it`, `pt-BR`); il codice non diventa mai un percorso; i testi finiscono nella pagina come testo.
- **Quello che l'utente ha scritto non cambia con la lingua**: titoli, etichette, nomi di pagine e dispositivi sono dati suoi. Nascono tradotti solo il layout predefinito, i widget di esempio (nelle ricette i testi sono chiavi con la chiocciola: `"@recipe.processor"`) e i nomi dei sensori calcolati dal servizio (`/sidedeck/...`); al cambio di lingua il servizio li rifà (`SensorHub.Relabel`).
- **Mai confrontare un testo**: la logica non dipende dalla lingua. Unica eccezione nota: `HelperLink.NoHelper`, confrontato subito dopo essere stato prodotto.
- **I nomi che «seguono»** (il titolo di un pulsante segue la sua azione, quello di un Cambio pagina il suo dispositivo) si riconoscono confrontandoli col nome che nascerebbe adesso: un nome nato in un'altra lingua («Pagina 2», «Questo PC») dopo il cambio vale come scritto a mano e non segue più. Va bene così: è un dato dell'utente.
- **App Android**: segue la lingua del dispositivo, come ogni app. I suoi pochi testi stanno nel formato di Android, `android/res/values/strings.xml` (inglese) e `values-it/strings.xml`.
- **Installer**: Inno Setup ha le sue lingue (`[Languages]` e `[CustomMessages]` in `SideDeck.iss`).
- **Provare che non resti niente fuori**: una lingua finta con ogni testo tra parentesi quadre (un file in più in `locales/`, da non lasciare nel progetto) fa vedere a colpo d'occhio quello che è rimasto scritto nel codice.

## Pulsanti e programma di supporto

Il servizio gira come LocalSystem: **non preme tasti e non apre programmi**. Le regole sono queste e non vanno allentate.

- Nel layout: widget `button` con `action` = `{kind:"page", page}` | `{kind:"show", device, page}` | `{kind:"media", key}` | `{kind:"keys", mods?, key}` | `{kind:"open", target, args?}`. I nomi ammessi sono elenchi chiusi in `src/SideDeck.Shared/ButtonAction.cs` (lato web: `web/src/lib/actions.ts`; vanno tenuti allineati).
- Le azioni si definiscono **solo nell'editor**, quindi solo da localhost.
- Il dispositivo manda soltanto «premuto il widget X». Il proprietario lo dà il collegamento, l'azione la legge il servizio dal layout salvato (`ActionOf`: solo widget piazzati su una pagina). `page` la esegue il dispositivo da solo.
- `show` cambia pagina **a un altro dispositivo** (`device`: di chi è la dashboard, `local` per questo PC; `page`: una sua pagina). La esegue il servizio, senza programma di supporto: al tocco controlla che quel dispositivo sia ancora abbinato e che la pagina ci sia ancora (`DashboardStore.HasPage`), poi manda `page` ai suoi schermi (`SensorHub.ShowPage`, lo stesso messaggio dell'editor). Se nessuno schermo la riceve il pulsante risponde «non riuscito». Serve il PC acceso; ogni tasto porta a una pagina fissa. Quando si salva si guarda solo com'è scritta: dispositivo e pagina possono sparire dopo.
- Alle dashboard arriva la copia `ForDisplay`: di ogni azione che non sia `page` resta solo il `kind` (niente percorsi, niente scorciatoie, e di `show` niente dispositivo: chi tocca non sa a chi cambia pagina). Unica eccezione, di `media` resta anche `key`: è un nome di un elenco chiuso, non dice niente del PC, e la pagina ne ha bisogno per sapere quale stato il tasto mostra. L'editor usa la copia completa delle API di controllo.
- `media` ha un comando che non è un tasto della tastiera: `micMute` (muto del microfono), che il programma di supporto chiede a Windows. `ButtonAction.MediaCommand` dice quali comandi sono ammessi; `KeyCodes.Media` solo quelli che sono tasti.
- `HelperLink` crea la named pipe `SideDeck.Helper.{porta}` (il servizio è il server, mai il contrario) con permessi espliciti: gli utenti che hanno fatto l'accesso possono solo collegarsi. Sceglie il programma di supporto della sessione davanti al PC.
- `SideDeck.Helper.exe`: uno per sessione, **mai elevato** (esce se avviato come amministratore), controlla che la pipe sia del servizio, ricontrolla l'azione ed esegue: `SendInput` per tasti e multimedia, apertura come «Esegui» di Windows per programmi, file e siti. Va avviato all'accesso a Windows (chiave `Run`), con i permessi normali dell'utente.
- Nell'editor `lib/peers.svelte.ts` tiene gli altri dispositivi con le loro pagine (li aggiorna `Editor.svelte`, anche quando una dashboard cambia da fuori): servono a scegliere dove punta un `show` e a raccontarlo con i nomi veri. Le pagine si cercano sempre nella dashboard del dispositivo scelto (`aimOf` in `lib/actions.ts`): gli identificativi delle pagine si ripetono da una dashboard all'altra. Il tasto nasce con l'icona `screen1`…`screen9` (`widgets/Icon.svelte`: uno schermo in secondo piano, in `soft`, con sopra il numero della pagina a cui porta) e la segue finché non se ne sceglie un'altra; dalla decima pagina in poi resta `page`.
- L'editor vede in `/api/admin/state` se il programma di supporto è collegato (`helper`) e il motivo dell'ultimo pulsante fallito (`pressFailure`).
- Sulla stessa pipe il servizio chiede anche l'icona di quello che un pulsante apre (`{"n", "icon": "<bersaglio>"}` → `{"n", "png": "<base64>"}`): la prende il programma di supporto perché vede il PC come l'utente; il servizio controlla che sia un PNG accettabile prima di metterlo in `ImageStore`. Le icone si cercano a parte dal ciclo che esegue i pulsanti, così un tasto premuto nel frattempo parte subito.
  - Programma, file, cartella, collegamento (`AppIcon.cs`): l'icona che mostra Esplora file. Vale anche per le app dello Store, scritte come `shell:AppsFolder\<AppID>`.
  - Sito (`SiteIcon.cs`, bersaglio `http(s)`): la favicon chiesta **al sito stesso**, dal programma di supporto e mai dal servizio. Si legge la pagina per sapere dove sono le icone, poi `/favicon.ico`; si seguono i rinvii del sito e gli indirizzi che la pagina dichiara, anche quando portano a un altro nome (di solito quello da cui il sito serve le sue immagini), solo `http(s)`. Niente servizi di terzi, niente cookie, tempo e peso limitati; PNG e `.ico`, non le icone vettoriali. I certificati non validi non si accettano (un sito locale con certificato autofirmato resta senza icona).
- Un pulsante «apri» nasce con il nome e l'icona di quello che apre (`defaultTitle` in `lib/actions.ts`, `takeIcon` in `editor/ActionDialog.svelte`): «https://www.amazon.it/» → «Amazon» con la sua favicon. Li seguono finché non se ne sceglie uno a mano.
- Aspetto: `color` (vetro colorato; senza, vetro scuro) e `image` (al posto dell'icona a tratto). Nell'editor: `editor/KeyLook.svelte`; la scelta dei colori è `editor/ui/Swatches.svelte`, la stessa delle soglie.
- Icona accanto all'orologio (`Tray.cs`): doppio clic apre l'editor; il menu ha editor, dashboard, stato del collegamento ed «Esci» (chiude solo il programma di supporto: il servizio resta acceso, i pulsanti che agiscono sul PC si fermano fino al prossimo accesso).
- Limiti noti: i tasti non arrivano alle finestre aperte come amministratore; Ctrl+Alt+Canc non si simula.

### Tasti che mostrano uno stato

Un tasto «Muto» o «Microfono» fa vedere com'è davvero il PC, così chi lo tocca sa se ha funzionato.

- **Elenco chiuso** degli stati in `src/SideDeck.Shared/PcState.cs`: `mute` (l'uscita audio predefinita è muta) e `micMute` (il microfono è muto). Ogni stato ha il nome del comando `media` che lo cambia: il tasto con quel comando è quello che lo mostra (`follows` in `web/src/lib/actions.ts`, dove `MEDIA` dà anche l'icona dello stato attivo).
- **`PcAudio.cs`** (programma di supporto) legge e cambia il muto con NAudio. Cercare i dispositivi predefiniti costa una decina di millisecondi, leggerne il muto quasi niente: si cercano ogni 5 secondi (e prima di ogni comando), nel mezzo si legge soltanto.
- **`StateWatch.cs`** (programma di supporto) guarda due volte al secondo, e subito dopo un comando `media`; scrive sulla pipe una riga senza `n`, `{"states": {"mute": true|false|null, "micMute": …}, "volume": 0–100|null}`, quando cambia qualcosa e comunque ogni 10 secondi. `null` = non si sa (nessun dispositivo audio).
- **Nel servizio** (`StateHub`): come per il brano, la riga vale solo dal programma di supporto di chi è davanti al PC; si tengono solo i nomi dell'elenco e solo vero/falso; alle pagine si rimanda (`states`) solo se è cambiato qualcosa; quando quel programma si scollega tutto torna `null`.
- **Sulla pagina** (`widgets/Button.svelte`): con lo stato vero il tasto prende l'icona sbarrata su vetro rosso, al posto di icona, immagine e colore suoi. **Mai al tocco**: cambia solo quando lo dice il PC, altrimenti non direbbe se ha funzionato. Nell'editor il tasto resta come configurato (chi tiene il microfono muto non vedrebbe mai il colore che sceglie).
- **Microfono**: il comando agisce sui microfoni predefiniti di Windows (quello generale e quello per le comunicazioni) e li porta tutti allo stesso valore; lo stato è «muto» solo se lo sono tutti. Un programma a cui è stato assegnato un altro microfono non ne risente.
- **Provarlo**: la catena servizio → pagina si prova con un programma che si collega alla pipe dell'istanza di prova e racconta stati finti. Il programma di supporto vero, anche quello di un'istanza di prova, muta l'audio e il microfono veri del PC: si fa solo d'accordo con chi lo sta usando.

## Widget Volume

Stesse regole dei pulsanti e del widget Spotify: il dispositivo chiede, il servizio controlla, esegue il programma di supporto con i permessi normali dell'utente.

- **Cosa mostra**: il volume dell'uscita audio predefinita (da 0 a 100, come lo mostra Windows) e gli stati `mute` e `micMute` dei tasti che mostrano uno stato. Il volume viaggia insieme agli stati, ma **non è uno di loro**: è un campo a sé (`volume`) sulla pipe (`{"states": {…}, "volume": 37}`), in `StateHub` e nei messaggi alle pagine. Dal programma di supporto vale solo un numero, arrotondato e tenuto tra 0 e 100; il resto è `null`.
- **Comandi**: elenco chiuso in `src/SideDeck.Shared/VolumeCommand.cs` (`volUp`, `volDown`, `mute`, `micMute`, `set`; lato web `VolumeAsk` in `lib/live.svelte.ts`, da tenere allineati). Dal dispositivo arriva solo `{id del widget, comando}` e, per `set`, il livello. Valgono solo da una dashboard con un widget `volume` **piazzato su una pagina** (`DashboardStore.Has`) e solo dal ruolo `display`.
- I primi quattro sono comandi `media` e fanno la strada di un tasto (`HelperLink.Run`). `set` ha la sua richiesta sulla pipe, `{"n", "volume": livello}`, che il programma di supporto esegue **in fila** con le altre (non a parte), così i livelli arrivano a Windows nell'ordine giusto.
- **Trascinamento**: la pagina manda al più un livello ogni 50 ms. Nel servizio i `set` non passano dal limite dei 60 ms tra un tocco e l'altro (scartare l'ultimo vorrebbe dire fermarsi nel posto sbagliato): `HelperLink.Volume` ne manda **uno alla volta** e, finito quello, passa all'ultimo chiesto nel frattempo saltando quelli in mezzo.
- **`PcAudio.SetLevel`** usa l'uscita già trovata (non la ricerca a ogni livello) e non tocca il muto: da muto il volume cambia e resta muto.
- **Sulla pagina** (`widgets/Volume.svelte`): la barra mostra il dito mentre si trascina e per un attimo dopo, poi il livello del PC; muto e microfono cambiano **solo quando lo dice il PC**. Il trascinamento è **relativo** (conta di quanto si sposta il dito, non dove si appoggia): un tocco per sbaglio in fondo alla barra non porta il volume al massimo. La barra ha `touch-action: none`, così il dito su di lei non sfoglia le pagine. Nell'editor il widget si guarda e basta, e mostra il livello vero.
- Non ha niente nel layout oltre a posizione e misura. Forme secondo lo spazio: larga (barra sopra, tasti sotto), striscia (barra in mezzo ai tasti; se è stretta, solo i tasti e il livello come un filo sul bordo), alta (barra in piedi a sinistra, tasti accanto). Barra e tasti sono a loro volta contenitori CSS: una regola che da dentro di loro guarda la card la chiama per nome (`@container vol`).
- **Provarlo**: come per gli stati, con un programma finto sulla pipe dell'istanza di prova che tiene un volume finto. Il programma di supporto vero cambia il volume vero del PC: si fa solo d'accordo con chi lo sta usando, senza mai salire sopra il livello che c'è e rimettendolo a posto.

## Widget Cambio pagina

Sfoglia la dashboard di **un altro dispositivo**: pagina prima, pagina dopo. È nato al posto dei tasti «Pagina 1», «Pagina 2»… (uno per pagina, azione `show`): con due tasti soli non va rifatto quando le pagine cambiano. I tasti `show` restano, per chi vuole un tasto che porta a una pagina precisa.

- **Nel layout**: widget `pager` con `device` (di chi è la dashboard da sfogliare: `local` per questo PC, o l'identificativo di un dispositivo) e `title`, il nome che si legge sul widget. Si scelgono solo nell'editor (`Inspector.svelte`, sezione «Dispositivo da comandare», flag `target` del tipo): il nome nasce uguale a quello del dispositivo e lo segue finché non se ne scrive uno a mano.
- **Stesse regole dei pulsanti**: dal dispositivo arriva solo `{id del widget, comando}`, con il comando di un elenco chiuso (`next`, `prev`: `PagerCommand.cs` nel servizio, `PagerAsk` in `lib/live.svelte.ts`, da tenere allineati). Vale solo dal ruolo `display` e solo se il widget è **piazzato su una pagina** (`DashboardStore.Has`). Quale dispositivo si comanda il servizio lo legge dal layout salvato (`PagerTarget`), mai dal messaggio.
- **Alla dashboard il dispositivo non arriva**: `ForDisplay` toglie `device`, come fa per i tasti `show`. Chi tocca vede il nome scritto sul widget e nient'altro.
- **Chi sfoglia è lo schermo comandato**: il servizio controlla che quel dispositivo sia ancora abbinato e manda ai suoi schermi `page` con `step` (`SensorHub.TurnPage`); ogni schermo si sposta da dove si trova (`Pages.svelte`, `live.turn`), e dopo l'ultima pagina torna alla prima. Il servizio non sa su che pagina è uno schermo e non gli serve saperlo. Se nessuno schermo lo riceve il widget risponde «Non riuscito», al posto del nome, per qualche secondo.
- **Sulla pagina** (`widgets/Pager.svelte`): tre forme secondo lo spazio. Striscia: indietro, il nome in mezzo, avanti. Alta (da 126 px, o stretta ma con due righe): il nome sopra, i due tasti sotto. Stretta e bassa: solo i due tasti. Il raggio dei tasti è quello della card meno il margine (**angoli concentrici**): nella striscia la card è una pillola e con un raggio fisso gli angoli dei tasti arrivavano a toccarne il bordo. Nella striscia il nome prende lo spazio che gli serve (al massimo metà card, su due righe se è lungo, poi i puntini) e i due tasti si dividono tutto il resto: in mezzo non resta del vuoto, e un nome corto dà tasti più larghi. Nell'editor il widget si guarda e basta.
- **Provarlo**: sull'istanza di prova un widget con `device: "local"` sfoglia la pagina stessa che lo mostra (dall'editor non si può scegliere, ma il servizio lo accetta); un dispositivo finto abbinato all'istanza di prova, senza schermo aperto, fa vedere il rifiuto.

## Widget Spotify

Stesse regole dei pulsanti: il servizio non parla con Spotify, lo fa il programma di supporto nella sessione dell'utente.

- **Da dove viene il brano**: Windows sa cosa suonano i programmi (`Windows.Media.Control`, quello che compare nel riquadro del volume). `NowPlaying.cs` lo legge e comanda con la libreria di Microsoft che descrive quelle interfacce a .NET. Chi tiene l'elenco delle sessioni si chiede a Windows una volta sola: chiederlo a ogni lettura fa crescere la memoria senza restituirla. Nessun account, nessuna API di Spotify, niente rete.
- **Memoria**: ogni lettura porta con sé la copertina (con Spotify circa 150 KB), che resta impegnata finché .NET non fa pulizia; .NET non la vede e aspetterebbe un centinaio di megabyte. `Tidy` (in `Program.cs` del programma di supporto) chiede la pulizia ogni 30 secondi: il programma resta tra 20 e 30 MB. Una prova di tenuta con un riproduttore finto dalla copertina piccola non lo fa vedere: va guardata con Spotify vero.
- **`PlayerWatch.cs`** guarda una volta al secondo e scrive sulla pipe, senza che il servizio lo chieda (righe senza `n`): `{"cover": "<base64>"}` e poi `{"player": {title, artist, album, playing, still, position, duration, shuffle, repeat, can:{…}, cover}}`, oppure `{"player": null}` (Spotify chiuso, o aperto senza un brano). Parla quando cambia qualcosa, quando il punto del brano salta, e comunque ogni 10 secondi. `still`: Spotify si dichiara in riproduzione ma il brano non avanza (capita a fine coda): il tempo non si fa avanzare.
- **Nel servizio** (`PlayerHub`): quelle righe valgono solo dal programma di supporto di chi è davanti al PC, e non ci si fida: testi accorciati, numeri nei limiti, copertina solo se è davvero PNG o JPEG entro 512 KB (ne restano in memoria quattro). Quando quel programma si scollega lo stato si azzera. Il minuto tra un messaggio e l'altro lo fa avanzare la pagina (`positionOf` in `lib/live.svelte.ts`).
- **Chi vede cosa**: il brano in corso arriva a **tutte** le pagine collegate (dispositivi abbinati ed editor), anche a quelle senza il widget. I comandi invece valgono solo da una dashboard che ha un widget `spotify` **piazzato su una pagina** (`DashboardStore.Has`), come per i pulsanti.
- **Comandi**: elenco chiuso in `src/SideDeck.Shared/PlayerCommand.cs` (`toggle`, `next`, `previous`, `shuffle`, `repeat`, `seek`, `open`; lato web `PlayerAsk` in `lib/live.svelte.ts`, da tenere allineati). Dal dispositivo arriva solo `{id del widget, comando}` e, per `seek`, il punto in secondi (numero finito, tenuto nei limiti; senza, il comando si scarta). Sulla pipe: `{"n", "player": {command, position}}`; il programma di supporto ricontrolla il comando. `open` apre `spotify:` come farebbe «Esegui».
- **Sulla pagina** (`widgets/Spotify.svelte`): pausa e spostamento si vedono subito, senza aspettare il PC; se il comando non riesce il servizio risponde `pressed` con `ok: false` e ridice lo stato vero. Nell'editor il widget si guarda e basta. Il colore del vetro è la tinta dominante della copertina, calcolata dalla pagina.
- Non ha niente nel layout oltre a posizione e misura. Tre forme secondo lo spazio: larga, striscia (bassa), alta.
- **I segni dei comandi** hanno tutti lo stesso disegno e lo stesso colore: una forma piena e un filo (`widgets/Icon.svelte`, `solid`; i fili che non vanno riempiti stanno in `lines`). Casuale e ripeti, quando sono accesi, stanno su un disco chiaro col segno scuro.
- **Provarlo senza toccare la musica**: un programma che si collega alla pipe dell'istanza di prova dopo quello vero viene scelto al suo posto, e può raccontare un brano finto e ricevere i comandi. I comandi veri fermano o cambiano la musica di chi sta usando il PC: non si provano di nascosto.

## Il web (`web/src`)

- **Dashboard**: `main.ts` → `App.svelte` (stati: collegamento, abbinamento `Pair.svelte`, PC spento `Idle.svelte`) → `Pages.svelte` (pagine con scorrimento orizzontale a scatto) → `Grid.svelte` (una pagina) → widget. `Dots.svelte`: i pallini delle pagine.
- **Editor**: `editor.ts` → `Editor.svelte` (stato, salvataggio, dispositivo scelto) con `editor/Stage.svelte` (anteprima a misura del dispositivo, trascinamento), `Inspector.svelte` (pannello del widget e galleria), `Shelf.svelte` (appoggio), `Handles.svelte` (le maniglie per ridimensionare, le stesse su griglia e appoggio), `PageTabs.svelte`, e le finestre `PageDialog`, `DashboardDialog`, `SettingsDialog`, `PairDialog`, `ValueDialog`, `ActionDialog`.
- **`editor/ui/`**: `Dialog`, `Button`, `IconButton`, `Row`, `Rows`, `Section`, `Field`, `Check`, `Switch`, `Setting`, `Facts`, `Chips`, `Swatches`, `Glyph`, `Resizer` (il bordo di un pannello laterale che si trascina per allargarlo), `ui.css` (`ui-input`, `ui-hint`, `ui-box`, `ui-alert`, `ui-pick`: il riquadro di un widget che si sceglie, su griglia e appoggio). Si usano questi prima di scrivere markup o CSS nuovi.
- **L'editor non lavora su una copia vecchia**: ogni editor aperto ha un nome a caso e lo manda con le sue modifiche (`X-SideDeck-Editor`). A ogni cambio il servizio avvisa gli editor (`dashboard`); chi non l'ha fatto lui riprende la dashboard dal servizio appena è fermo (non a metà di un trascinamento, non con una finestra aperta), resta sulla pagina e sul widget di prima e lo dice con un avviso. Lo stesso quando il collegamento torna dopo un'interruzione. Se nello stesso istante c'è una modifica sua in viaggio, vale quella.
- **L'appoggio è una piazza** (`editor/Shelf.svelte`): i widget messi da parte ci stanno alla misura vera, rimpiccioliti quanto l'anteprima (`zoom`, che `Stage` dà a `Editor`), così hanno la forma che avranno sul dispositivo. Quello scelto ha le maniglie e si ridimensiona lì, entro gli stessi limiti della griglia (`minFor` … colonne e righe), senza doversi fare spazio su una pagina.
  - **La piazza si sistema da sola**: i widget riempiono le colonne di blocchi che stanno nel pannello; uno più largo del pannello prende una riga e sporge (il pannello scorre). Nel layout **non resta scritto dove stanno**: `x` e `y` di un widget in `parked` non contano.
  - La larghezza del pannello la sceglie chi usa l'editor trascinandone il bordo (doppio clic: torna a quella di partenza); resta in `localStorage` (`sidedeck.editor.shelf`), non nel layout.
- **`lib/`**: `live.svelte.ts` (collegamento, stato reattivo, `act()` per i pulsanti), `layout.ts` (tipi del layout), `layoutOps.ts` (operazioni su pagine, griglia, appoggio), `widgetTypes.ts` (tipi di widget, misure, icone), `actions.ts` (azioni dei pulsanti), `peers.svelte.ts` (gli altri dispositivi e le loro pagine, per l'editor), `images.ts` (immagini dei pulsanti: indirizzo, caricamento, icona di un programma), `format.ts`, `rows.ts` (righe e dettagli pronti da mostrare; con «Elenca» più valori in fila prendono il posto di due celle, tranne due valori corti come due temperature, che restano in mezza card), `thresholds.ts`, `chart.ts`, `blink.svelte.ts`.
- **`widgets/`**: un componente per tipo (`index.ts` fa la mappa tipo → componente), più `Title`, `Icon`, `Cells`, `Reading`. Ogni widget è una `.card` con container query: le misure dei testi seguono la card (`cqw`, `cqh`).
- **Il vetro** è una classe sola, `.glass` in `app.css`, con `.tinted` e `--tint` per il colore: la usano i tasti, il widget Spotify (card e tasto di pausa) e il widget Volume (card e tasti). Quello che si tocca è di vetro; non se ne scrive una copia in un componente.

### Grafici nel tempo

- **Un grafico è un elenco di linee e nient'altro** (`widgets/Chart.svelte`): le sue righe (`items`, al massimo `MAX_LINES`), tutte uguali, di ognuna `label`, `sensors`, `max`, `color` e `thresholds`. Il widget non ha un valore suo (niente `sensors`, `max` o soglie sul widget): anche un grafico con un sensore solo è un elenco di una linea. Una linea con più sensori è il loro massimo, la loro somma o la loro media campione per campione (`agg`, come per i valori degli altri widget; `combine` in `lib/chart.ts`): così «la temperatura della RAM» è il banco più caldo. Nell'editor è la sezione «Linee», con la stessa riga e la stessa finestra dei dettagli (`ValueDialog`, `kind="line"`).
- **Una striscia per linea, mai linee sovrapposte**: con più linee ognuna ha la sua striscia, una sotto l'altra, con il nome a sinistra, il disegno in mezzo e il valore a destra; stesso tempo per tutte, una scala per ciascuna. Si è provato a sovrapporle (ogni linea col suo fondo scala sullo stesso disegno, poi con i riferimenti di tutte a sinistra): era illeggibile, perché l'altezza voleva dire una cosa diversa per ogni colore e gli incroci non volevano dire niente. Non si torna indietro, nemmeno come opzione. Con una linea sola la striscia è il grafico intero e il valore sta in testa accanto al titolo.
- **Ogni linea ha il suo fondo scala**: quello scritto, quello del tipo di sensore (100 per percentuali e gradi), altrimenti uno tondo adatto ai suoi valori (`autoScale` in `lib/chart.ts`; frequenze, FPS: l'editor lo dice).
- **Riferimenti**: a sinistra di ogni disegno, sulle righe della sua griglia, quanto vale il massimo e lo zero, e la metà quando la striscia è alta abbastanza (si misura; allora si disegna anche la riga di mezzo). Si scrivono con `scaleMarks` (`lib/format.ts`), non con `fmt`: la metà deve essere davvero la metà. Nelle card strette non ci sono. Una linea ancora senza dati non ne ha.
- **Il disegno non cambia larghezza mentre si guarda**: le strisce di una card stanno in una griglia sola, così i disegni sono larghi uguali e lo stesso istante è nello stesso punto. Le colonne dei valori e dei riferimenti hanno una larghezza minima che può solo crescere e che parte dal numero più lungo atteso (il fondo scala): un valore che passa da 5 % a 100 % o da MHz a GHz non sposta niente. Riparte quando cambiano le linee.
- **Testi**: quelli delle strisce seguono l'altezza di una striscia (card, tolta la testa, divisa per le linee); restano del colore del testo, il colore lo porta la linea.
- **Colori** (`lineColor` in `lib/thresholds.ts`): quello scelto, altrimenti quello del posto (`--series-1`…`--series-4` in `app.css`). I quattro sono stati controllati a coppie sullo sfondo della card anche per chi confonde rosso e verde: non se ne aggiunge un quinto a occhio. Ogni linea può avere le sue soglie: cambiano il colore della linea (non del numero), e con il lampeggio lampeggia la card, col colore della prima linea che lo chiede.
- **Minuti** (`minutes` del widget, anche per `net`; senza, `DEFAULT_MINUTES`): la pagina li trasforma in campioni con la cadenza detta dal servizio (`samplesFor`), chiede e tiene per ogni sensore solo quelli che servono al grafico più lungo che lo mostra (`track`), e li richiede se un grafico ne vuole di più.
- **Disegno** (`lib/chart.ts`, una tela per striscia): mai più di un punto ogni due pixel (media dei campioni che ci cadono; l'ultimo punto è il valore di adesso). Sui tablet economici il disegno di ogni secondo pesa: un'ora di storico non deve costare più di cinque minuti.
- **Provarli**: l'istanza di prova con `--SideDeck:IntervalMs=250` riempie i grafici lunghi quattro volte più in fretta e fa lavorare la conversione da minuti a campioni.

### Aggiungere un tipo di widget

1. `lib/widgetTypes.ts`: voce in `TYPES` (etichetta, misura minima e iniziale, eventuali `value`/`items`/`bar`/`action`/`span`; `untitled` se non ha titolo e icona suoi, `note` per dire qualcosa nel pannello di un widget senza opzioni, `target` se comanda un altro dispositivo).
2. `widgets/Nome.svelte` e la sua voce in `widgets/index.ts`.
3. `lib/layout.ts`: gli eventuali campi nuovi di `WidgetDef`.
4. `Layouts/samples.json`: il contenuto di esempio con cui nasce nell'editor.
5. `editor/Inspector.svelte`: la sua sezione, guidata dai flag di `TypeInfo` (non da `type === …`), con i componenti di `editor/ui/`.
6. Se il contenuto conta per la sicurezza o per il servizio: controllo in `DashboardStore.Validate`.

## Guscio Android (`android/`)

Un'app sottile, facoltativa: **non ha un'interfaccia sua**. Widget, pagine e abbinamento restano quelli della pagina web servita dal PC, e lì si modificano. Chi non la installa usa il browser e ha la stessa dashboard.

- **Cosa aggiunge**: parte da sola a tutto schermo, senza «Avvia»; tiene acceso lo schermo finché il PC risponde; quando il PC sparisce lascia che Android lo spenga col suo tempo di attesa; quando il PC torna lo riaccende; tiene lo schermo nel verso scelto per la dashboard.
- **Come si parlano pagina e app**: l'app mette nella pagina l'oggetto `SideDeckShell` (`MainActivity.Page`), con il solo metodo `orientation('portrait' | 'landscape' | '')`. La pagina (`App.svelte`) dalla sua presenza capisce di essere dentro l'app: non mostra «Avvia» né il pulsante dello schermo intero, non prova a tenere acceso lo schermo, e il verso lo chiede all'app. Lo vede qualunque pagina caricata nell'app: non ci si aggiunge niente che faccia qualcosa sul dispositivo. Pagina e app vanno aggiornate insieme: una pagina nuova in un'app senza l'oggetto si comporta come in un browser.
- **Solo due modi di usare la dashboard**: browser oppure app. La «web‑app installata» (manifest, «Aggiungi a schermata Home» a schermo intero) è stata tolta.
- **`MainActivity`** — la schermata con la pagina. La prima volta cerca il PC sulla rete di casa (`Pc.find`: tutti gli indirizzi vicini al proprio, sulla porta 8750); se non lo trova chiede l'indirizzo. Poi la pagina chiede il codice di abbinamento come in un browser.
- **`Pc`** — «il PC risponde?»: `GET /api/session` ogni 5 secondi; dopo 6 risposte mancate il PC è dato per spento (un riavvio del servizio non basta). Si usa `/api/session` perché da fuori del PC è l'unica domanda che ha risposta anche senza abbinamento (`/api/status` no).
- **`WatchService`** — servizio in primo piano che continua a controllare a schermo spento e lo riaccende. Parte solo sui dispositivi **senza blocco schermo sicuro** (pannelli fissi, sempre in carica); un telefono col PIN si spegne e basta.
- **Schermo acceso**: lo tiene `MainActivity` con un blocco chiesto direttamente ad Android (`sidedeck:screen`), preso quando il PC risponde e la schermata è davanti, lasciato quando il PC sparisce o la schermata va dietro. **Non** con la proprietà «tieni acceso» della finestra: una volta, dopo una riaccensione, Android l'ha applicata solo a schermo ormai rispento (causa non trovata) e il pannello è rimasto buio a PC acceso. La riaccensione è una sola, quando il PC torna (`WatchService.wake`): se poi lo schermo si spegne a PC acceso non c'è un secondo tentativo, per non riaccendere uno schermo spento a mano.
- **Capire cosa è successo su un dispositivo**: il registro di sistema di Android (`logcat -b system`, `-b events`) tiene circa un giorno e dice quando lo schermo si è acceso e spento e perché; i messaggi dell'app (`-b main`, etichetta `SideDeck`) durano pochi minuti. `dumpsys power` elenca i blocchi presi e da quando.
- **Impostazioni di Android**: lo spegnimento dello schermo va messo a un tempo finito (per esempio 5 minuti) e «Rimani attivo» in carica va spento, altrimenti lo schermo non si spegne mai.
- **Compilare**: `& .\android\build.ps1` dalla radice → `dist\android\SideDeck-shell.apk`. Usa solo l'SDK di Android e un JDK 17 o più recente già installati: niente Gradle, niente download. Firma con la chiave di prova già esistente di Android Studio e **non ne crea**: un pacchetto da distribuire va firmato con una chiave di chi lo pubblica.
- **Niente aiuti di prova nell'app**: l'indirizzo del PC lo decide solo chi ha il dispositivo in mano (la ricerca o la finestra dell'app), mai un'altra app con un avvio «su misura», e la pagina non si ispeziona dal PC. Per ispezionarla in una prova si rimette `WebView.setWebContentsDebuggingEnabled(true)` in un pacchetto che non si distribuisce.
- **Limiti noti**:
  - Non parte da sola all'accensione del dispositivo. Da Android 10 un'app non può aprire una schermata dal nulla: servirebbe farne l'app «Home» del dispositivo, oppure darle il permesso di mostrarsi sopra le altre app. È una scelta ancora da fare.
  - Non ricerca il PC se cambia indirizzo. L'abbinamento è un cookie legato all'indirizzo: per seguirlo l'app dovrebbe consegnare il segreto a un indirizzo trovato cercando, e prima andrebbe dato al PC un modo di farsi riconoscere. Finché non c'è, al PC va dato un indirizzo fisso dal router.

## Compilare, pubblicare, installare

Dalla radice del progetto (`$root`), in PowerShell:

```powershell
cd web; npm run build; cd ..                      # pagine -> src\SideDeck.Service\wwwroot
Remove-Item dist\stage -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish src\SideDeck.Service -c Release -r win-x64 --self-contained true -o dist\stage --nologo -v q
dotnet publish src\SideDeck.Helper  -c Release -r win-x64 --self-contained true -o dist\stage --nologo -v q
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" tools\installer\SideDeck.iss /Q   # -> dist\SideDeck-Setup-1.2.0.exe
```

- `dist\stage` va **tolta prima**: i file del sito cambiano nome a ogni versione e i vecchi resterebbero.
- L'ultimo comando (l'installer) vuole in `third_party\pawnio\` il programma di installazione ufficiale di PawnIO, che non è nel repository: versione e impronta attese sono in `third_party/pawnio/README.md`. Dopo un clone, prima di tutto, in `web` va fatto `npm ci`.
- I due `publish` condividono il runtime nella stessa cartella.
- Controlli veloci: `dotnet build` dei due progetti; in `web`, `npx --no-install tsc --noEmit -p .`.
- **Limiti degli strumenti**: `tsc` non controlla i file `.svelte` e Vite non fa type-check. Dopo un refactoring conviene cercare con grep ogni nome usato, e provare l'editor nel browser.
- L'installer (leggere `SideDeck.iss`): copia `dist\stage` in `{app}`, ferma e ricrea il servizio `SideDeck` (avvio automatico, riavvio se cade), riallinea la regola del firewall, protegge la cartella dati, propone il driver PawnIO se manca.
- Programma di supporto nell'installer: prima di copiare i file lo chiude in tutte le sessioni (`taskkill` prima senza `/F`, così toglie da sé la sua icona accanto all'orologio, poi con `/F`); lo registra in `HKLM\…\CurrentVersion\Run` (parte all'accesso di ogni utente, con i suoi permessi); a fine installazione lo riavvia con `runasoriginaluser`. Se l'installer è stato lanciato già elevato (come in un aggiornamento silenzioso lanciato da una shell di amministratore) non c'è un utente normale a cui tornare: il programma si accorge di essere elevato ed esce, e va avviato a mano da una shell non elevata, oppure parte al prossimo accesso.
- L'installer chiude con forza **ogni** `SideDeck.Service.exe` e `SideDeck.Helper.exe` del PC, anche quelli di un'istanza di prova (vedi sotto): prima di lanciarlo si guarda se ce ne sono.
- Il file `.iss` è letto come ANSI: nei commenti e nei testi niente lettere accentate.

### Istanza di prova

Non si prova sul servizio installato. Si copia `dist\stage` in `dist\dev` e si avvia a parte:

```powershell
Start-Process dist\dev\SideDeck.Service.exe -ArgumentList '--SideDeck:Port=8751','--SideDeck:DataDir=<cartella temporanea>' -WindowStyle Hidden
Start-Process dist\dev\SideDeck.Helper.exe -ArgumentList '--port','8751'        # solo se servono i pulsanti
Invoke-RestMethod -Method Post http://localhost:8751/api/shutdown                # arresto pulito
```

- Non è elevata: sensori limitati, niente cambio del firewall. Gli FPS ci sono solo se chi la avvia è nel gruppo «Performance Log Users» di Windows; ha comunque il suo ascolto, e non tocca quello del servizio installato. Ascolta solo su localhost, quindi ogni richiesta è del proprietario `local`.
- A fine prova la cartella dati temporanea si cancella (soprattutto se contiene una copia di `devices.json`).
- I pulsanti si provano con tasti innocui (F13–F24) e aperture innocue: i tasti simulati finiscono nella finestra in primo piano.

## Dove vive a runtime

- Programma: `C:\Program Files\SideDeck` (servizio Windows `SideDeck`, LocalSystem; regola firewall `SideDeck`).
- Dati: `C:\ProgramData\SideDeck` — `dashboards.json`, `devices.json`, `prefs.json`, `images\`, `config.json` facoltativo. Scrivono solo sistema e amministratori.
- Porta `8750`. Dashboard: `http://<pc>:8750/`; editor: `http://localhost:8750/editor`.

## Regole di sicurezza e di lavoro

- Editor e API di controllo restano **solo da localhost**: non si indeboliscono la guardia locale, l'abbinamento dei dispositivi, la gestione del firewall. Non si apre il firewall vero solo per provare.
- Niente passa per i permessi del servizio: nessuna azione dell'utente eseguita come LocalSystem, nessun programma di supporto elevato, nessuna attività pianificata con privilegi massimi.
- **Passi elevati** (installer, script di amministrazione): li lancia e li approva chi sta davanti al PC. Uno strumento automatico o un assistente li annuncia prima dicendo cosa gira come amministratore, fa **un solo tentativo** e, se la richiesta di Windows scade o viene rifiutata, non riprova da solo; la conferma di Windows non la approva mai lui.
- Prima di installare una versione in sviluppo o di toccare i dati veri: copia di `C:\ProgramData\SideDeck` (o un backup dalle Impostazioni dell'editor). Ripristinare un backup o rimuovere un dispositivo sul servizio installato è distruttivo: non si fa per prova.
- Qualcuno può avere l'editor aperto sul servizio installato: una modifica fatta da fuori parte da una lettura fresca. L'editor aperto se ne accorge e la riprende da solo; solo una modifica fatta lì nello stesso istante la sovrascrive.
- **Dipendenze nuove** (NuGet, npm, strumenti) solo se servono davvero e dichiarate nella richiesta di modifica, con origine e licenza; vanno aggiunte a `THIRD-PARTY-NOTICES.md` e a `third_party/CREDITS.txt`. Niente certificati di firma autoprodotti.
- Cancellazioni definitive solo dopo conferma esplicita su cosa si cancella.
- Nei file del progetto e nelle richieste verso l'esterno non vanno dati personali (indirizzi, identificativi dei dispositivi, percorsi del profilo).
