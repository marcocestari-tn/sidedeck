# SideDeck

**Il tablet o il telefono che hai già diventano un pannello vivo accanto al PC.**

SideDeck è un piccolo servizio per Windows che legge i sensori del PC e serve dashboard curate, fatte per il
tocco, a qualunque dispositivo con un browser: temperature, carichi, frequenze, memoria, rete, FPS, grafici
nel tempo e tasti di vetro che comandano il PC. Ogni schermata la disegni dal PC con un editor dal vivo:
quello che trascini è quello che il dispositivo mostra, nel momento in cui lo lasci.

Gratuito, open source, senza account e senza cloud. Tutto resta sulla rete di casa.

*[Read it in English](README.md)*

![Una scrivania in 3D: un tablet accanto al computer mostra la dashboard, e un telefono vicino alla tastiera ne sfoglia le pagine](docs/media/sidedeck-desk-it.gif)

![Un tablet con la dashboard di SideDeck: indicatori di processore, scheda video e memoria, orologio, rete e carico per thread](docs/media/tablet.png)

▶ [Guarda il video](docs/media/sidedeck-promo-it.mp4) · [l'editor in un minuto](docs/media/sidedeck-editor-it.mp4) · [la scena della scrivania come video](docs/media/sidedeck-desk-it.mp4)

## Cosa fa

**Sensori che si leggono da lontano**

- Indicatori, valori, elenchi e barre per processore, scheda video, memoria, dischi, ventole e rete: ogni
  widget mostra esattamente i sensori che scegli tu. Un indicatore può avere un secondo valore su un anello
  sottile attorno all'arco, come la frequenza della memoria della scheda video sotto il suo carico.
- **Grafici nel tempo**, una striscia per linea, ognuna con la sua scala e i suoi riferimenti: uso,
  temperatura e frequenza dello stesso componente, uno sotto l'altro, sullo stesso tempo. Fino a un'ora di
  storico.
- **FPS** del gioco in corso, con minimi, medi e massimi, e il tempo dei fotogrammi in millisecondi (la media
  e il più lento), senza sovrimpressioni e senza toccare il gioco.
- Colori e lampeggio per soglia, valore per valore: decidi tu quando un numero diventa arancione o rosso.

![La pagina dei grafici sul tablet: uso, temperatura e clock del processore, una striscia ciascuno, e sotto la memoria](docs/media/tablet-charts.png)

**Tasti che fanno cose**

- **Tasti di vetro** da disporre come vuoi: musica e volume, scorciatoie da tastiera, aprire un programma, un
  file o un sito, cambiare pagina. Ogni tasto può avere un colore e l'icona vera di quello che apre.
- I tasti Muto e Microfono **mostrano lo stato vero del PC**: vedi se il tocco ha avuto effetto.
- Un widget **Volume** con la barra del livello da trascinare, e un widget per il brano che **Spotify** sta
  suonando: copertina, a che punto è, pausa, avanti, indietro, casuale e ripeti.
- Un **Cambio pagina**: due tasti su un dispositivo che sfogliano le pagine di un altro, così il telefono che
  hai in mano comanda il tablet sulla scrivania.

![Un telefono usato come tastiera di tasti di vetro, con i widget della musica e del volume](docs/media/phone.png)

**Un editor che mostra la verità**

- Gira nel browser **solo sul PC** (`http://localhost:8750/editor`). Trascini, ridimensioni, scegli sensori e
  colori: ogni schermo collegato segue dal vivo.
- Una dashboard per dispositivo, ognuna con le sue pagine, la sua griglia e il suo verso. Un appoggio a lato
  tiene i widget che non stai usando.
- Backup e ripristino di tutto in un solo file.
- **Italiano e inglese** già pronti, da scegliere nelle impostazioni; una lingua nuova è un file JSON (vedi
  [Lingue](#lingue)).

![L'editor di SideDeck: anteprima del dispositivo, appoggio dei widget e pannello del widget scelto](docs/media/editor-it.png)

L'editor vero al lavoro: ci si guarda intorno, si costruisce una dashboard da zero, si aggiungono un sensore e
una pagina, si cambia lingua ([come video](docs/media/sidedeck-editor-it.mp4)).

![Una ripresa dell'editor: un indicatore viene trascinato su una griglia vuota, gli si aggiunge un sensore, seguono altri widget e una seconda pagina, poi cambia la lingua](docs/media/sidedeck-editor-it.gif)

**Qualunque dispositivo, niente da installare**

- Una dashboard è una pagina web: un vecchio tablet, un telefono, un secondo monitor, il browser di un altro
  PC.
- I dispositivi si **abbinano** una volta, con un codice corto o un codice QR mostrato dall'editor.
- **App Android** facoltativa (`android/`): un guscio sottile che parte a tutto schermo, tiene acceso lo
  schermo finché il PC è acceso, lo lascia spegnere quando il PC si spegne e lo riaccende quando torna.

## Requisiti

- Windows 10 o 11, a 64 bit.
- Per i sensori completi (temperature e frequenze del processore, ventole): il driver
  [PawnIO](https://pawnio.eu). L'installer propone di installarlo; senza, SideDeck funziona con i sensori che
  Windows mette a disposizione.
- Sul dispositivo: un browser recente, sulla stessa rete del PC.

**Non c'è ancora una versione pronta da scaricare**: per ora SideDeck si compila dai sorgenti. L'installer
**non è firmato**, quindi Windows avvisa che l'editore è sconosciuto.

## Compilare e installare

Servono l'[SDK di .NET 8](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org) 20 o più
recente e, per l'installer, [Inno Setup 6](https://jrsoftware.org/isinfo.php). Dalla radice del repository,
in PowerShell:

```powershell
cd web; npm ci; npm run build; cd ..          # pagine -> src\SideDeck.Service\wwwroot
Remove-Item dist\stage -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish src\SideDeck.Service -c Release -r win-x64 --self-contained true -o dist\stage --nologo
dotnet publish src\SideDeck.Helper  -c Release -r win-x64 --self-contained true -o dist\stage --nologo
```

Per gli FPS, prima di pubblicare metti PresentMon in `third_party\presentmon\` (vedi
[third_party/presentmon/README.md](third_party/presentmon/README.md)): senza, tutto il resto funziona e gli FPS
restano semplicemente senza valore.

Per costruire l'installer, prima metti in `third_party\pawnio\` il programma di installazione ufficiale di
PawnIO (vedi [third_party/pawnio/README.md](third_party/pawnio/README.md): non fa parte di questo
repository), poi:

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" tools\installer\SideDeck.iss   # -> dist\SideDeck-Setup-1.2.0.exe
```

L'installer va eseguito come amministratore. Installa il servizio Windows `SideDeck`, registra il programma
di supporto che parte con la tua sessione di Windows e aggiunge due collegamenti: l'editor e la dashboard.

Poi:

1. Apri l'editor sul PC: `http://localhost:8750/editor`.
2. In **Impostazioni** accendi *Accesso dalla rete locale*: apre la porta 8750 solo per le reti private e
   solo per la rete di casa.
3. Scegli *Abbina un dispositivo* e inquadra il codice QR con il tablet o il telefono, oppure scrivi indirizzo
   e codice nel suo browser.
4. Disegna la sua dashboard. Il dispositivo segue mentre lavori.

### Provarlo senza installare

Il servizio pubblicato gira anche come programma normale, su un'altra porta e con una sua cartella dati:

```powershell
dist\stage\SideDeck.Service.exe --SideDeck:Port=8751 --SideDeck:DataDir=$env:TEMP\sidedeck-try
```

Ascolta solo su `http://localhost:8751`. Senza permessi di amministratore i sensori sono limitati.

### Il guscio Android

`android\build.ps1` costruisce `dist\android\SideDeck-shell.apk` usando solo l'SDK di Android e un JDK 17 o
più recente: niente Gradle, niente download. Firma con la chiave di prova di Android Studio: per darla ad
altri va firmata con una chiave tua.

## Com'è fatto

| | |
|---|---|
| `src/SideDeck.Service` | Il servizio Windows (ASP.NET Core, .NET 8): sensori, storico, dashboard, abbinamento, HTTP e WebSocket. |
| `src/SideDeck.Helper` | Un piccolo programma nella sessione dell'utente: preme i tasti, apre i programmi, legge e comanda musica e audio. Mai elevato. |
| `web` | Dashboard ed editor: Svelte 5, Vite, TypeScript. |
| `locales` | Tutti i testi dell'interfaccia, un file JSON per lingua. |
| `android` | Il guscio Android facoltativo (Java, senza librerie). |
| `tools/installer` | Lo script di Inno Setup. |

[AGENTS.md](AGENTS.md) è la mappa completa del codice e delle regole che il progetto segue.

## Lingue

SideDeck parla **italiano e inglese**. La lingua si sceglie nell'editor (**Impostazioni → Schermo → Lingua**)
e vale per l'editor, per le dashboard di tutti i dispositivi e per l'icona accanto all'orologio di Windows;
finché non la scegli segue la lingua di Windows. I titoli e i nomi che hai scritto tu non cambiano mai.

Ogni testo sta in un file per lingua, [`locales/it.json`](locales/it.json) e
[`locales/en.json`](locales/en.json): JSON a più livelli, con i `{segnaposto}` tra graffe, letto allo stesso
modo dalle pagine, dal servizio e dal programma di supporto. **Per aggiungere una lingua:**

1. Copia `locales/en.json` in `locales/<codice>.json` (`de.json`, `ja.json`, `pt-BR.json`…) e traduci i
   valori. In `"$language"` metti il nome della lingua scritto nella lingua stessa. Lascia come sono le
   chiavi, i `{segnaposto}` e i segni `<b>`/`<a1>`. Un testo con le forme `one`/`other` è un plurale: usa le
   forme che servono alla tua lingua (`zero`, `one`, `two`, `few`, `many`, `other`).
2. Lancia `node tools/check-locales.mjs`: elenca quello che manca o non coincide con il file inglese. Quello
   che lasci fuori si vede in inglese.
3. Compila (vedi sopra), avvia un'istanza di prova e scegli la tua lingua nelle impostazioni.
4. Apri una pull request con quel solo file.

In più, se vuoi: l'app Android segue la lingua del dispositivo e tiene i suoi pochi testi in
`android/res/values-<codice>/strings.xml`; l'installer ha i suoi messaggi in `tools/installer/SideDeck.iss`.

## Il modello di sicurezza, in breve

- L'editor e tutte le API di controllo rispondono **solo al PC stesso** (indirizzo di loopback, `localhost`
  nella barra, origine che corrisponde), anche con l'accesso dalla rete acceso.
- Dalla rete un dispositivo non vede niente finché non è **abbinato**; il PC tiene solo l'impronta del suo
  segreto. Toglierlo dall'editor lo taglia fuori.
- Un dispositivo non manda mai un comando: manda «è stato toccato questo widget». **Cosa fa un tasto si legge
  sul PC, dal layout salvato**, e al dispositivo il layout arriva senza percorsi, scorciatoie e bersagli.
- Il servizio gira come LocalSystem e **non preme tasti e non apre programmi**. Lo fa il programma di
  supporto, con i permessi normali di chi ha fatto l'accesso, e rifiuta di partire come amministratore.
- L'accesso dalla rete è spento finché non lo accendi. La regola del firewall vale **solo per le reti private
  e la rete locale**. SideDeck parla HTTP in chiaro: è fatto per una rete di casa di cui ti fidi, non per
  internet.

Hai trovato un problema? Vedi [SECURITY.md](SECURITY.md).

## Limiti noti

- Solo Windows sul lato PC; l'installer non è firmato.
- I sensori completi vogliono il driver PawnIO e un servizio che gira da amministratore (quello installato lo
  fa).
- Gli FPS li misura PresentMon di Intel, che il servizio avvia. SideDeck mostra i fotogrammi al secondo e il
  tempo tra un fotogramma e l'altro, non la latenza dal clic all'immagine.
- I tasti simulati non arrivano alle finestre aperte come amministratore.
- Il guscio Android non parte da solo all'accensione del dispositivo, e al PC serve un indirizzo fisso sulla
  rete.
- Il formato dei dati può ancora cambiare da una versione all'altra, senza conversione automatica.

## Contribuire

Segnalazioni, idee e modifiche sono benvenute: vedi [CONTRIBUTING.md](CONTRIBUTING.md).

## Licenza e crediti

SideDeck è distribuito con la [licenza MIT](LICENSE).

Si appoggia al lavoro di altri: [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
(MPL 2.0) legge i sensori, [PawnIO](https://pawnio.eu) di namazso (GPL 2) è il driver che glielo permette,
[PresentMon](https://github.com/GameTechDev/PresentMon) di Intel (MIT) misura i fotogrammi,
[NAudio](https://github.com/naudio/NAudio) (MIT) parla con l'audio di Windows, [Svelte](https://svelte.dev)
(MIT) disegna le pagine. L'elenco completo è in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

SideDeck è un progetto indipendente. Non è affiliato, sponsorizzato o approvato da Spotify, Microsoft, Google
o da alcun produttore di hardware: i loro nomi servono solo a dire con che cosa SideDeck funziona.
