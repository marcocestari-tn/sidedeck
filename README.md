# SideDeck

**Turn the tablet or the phone you already own into a live panel next to your PC.**

SideDeck is a small Windows service that reads your PC's sensors and serves beautiful, touch-friendly
dashboards to any device with a browser: temperatures, loads, clocks, memory, network, frame rate, charts over
time, and glass keys that control the PC. You design every screen from the PC with a live editor: what you
drag is what the device shows, the moment you drop it.

Free, open source, no account, no cloud. Everything stays on your home network.

*[Leggilo in italiano](README.it.md)*

![A desk in 3D: a tablet next to the PC shows the dashboard, and a phone near the keyboard flips its pages](docs/media/sidedeck-desk.gif)

![A tablet showing the SideDeck dashboard: processor, graphics card and memory gauges, clock, network and per-thread load](docs/media/tablet.png)

▶ [Watch the short tour](docs/media/sidedeck-promo.mp4) · [the editor in one minute](docs/media/sidedeck-editor.mp4) · [the desk clip as a video](docs/media/sidedeck-desk.mp4)

## What it does

**Sensors you can read from across the room**

- Gauges, values, lists and bars for processor, graphics card, memory, disks, fans and network: every widget
  shows exactly the sensors you pick. A gauge can carry a second value on a thin ring around its arc, such as
  the graphics card memory clock under its load.
- **Charts over time**, one strip per line, each with its own scale and its own reference marks: usage,
  temperature and clock of the same component, one under the other, on the same time axis. Up to an hour of
  history.
- **FPS** of the game you are playing, with minimum, average and maximum, and the frame time in milliseconds
  (average and slowest frame), with no overlay and nothing injected into the game.
- Colours and blinking by threshold, per value: you decide when a number turns orange or red.

![The charts page on the tablet: usage, temperature and clock of the processor, one strip each, and memory below](docs/media/tablet-charts.png)

**Keys that do things**

- **Glass keys** you lay out freely: media and volume commands, keyboard shortcuts, open a program, a file or
  a website, change page. Each key can take a colour and the real icon of what it opens.
- Mute and microphone keys **show the real state of the PC**: you see whether the touch worked.
- A **Volume** widget with a draggable level bar, and a **now playing** widget for Spotify with cover,
  progress, pause, skip, shuffle and repeat.
- A **page switcher**: two keys on one device that flip the pages of another one, so the phone in your hand
  drives the tablet on the desk.

![A phone used as a deck of glass keys, with the music and volume widgets](docs/media/phone.png)

**An editor that shows the truth**

- Runs in the browser **on the PC only** (`http://localhost:8750/editor`). Drag, resize, pick sensors and
  colours: every connected screen follows live.
- One dashboard per device, each with its own pages, grid and orientation. A side shelf keeps the widgets you
  are not using.
- Backup and restore of everything in one file.
- **English and Italian** out of the box, chosen in the settings; a new language is one JSON file (see
  [Languages](#languages)).

![The SideDeck editor: device preview, widget shelf and the panel of the selected widget](docs/media/editor.png)

The real editor at work: looking around, building a dashboard from scratch, adding a sensor and a page,
changing language ([as a video](docs/media/sidedeck-editor.mp4)).

![A recording of the editor: a gauge is dragged onto an empty grid, a sensor is added to it, more widgets and a second page follow, then the language changes](docs/media/sidedeck-editor.gif)

**Any device, nothing to install**

- A dashboard is a web page: an old tablet, a phone, a second monitor, a browser on another PC.
- Devices are **paired** once with a short code or a QR code shown by the editor.
- Optional **Android app** (`android/`): a thin shell that starts full screen, keeps the screen on while the PC
  is on, lets it sleep when the PC goes off and wakes it up when the PC comes back.

## Requirements

- Windows 10 or 11, 64-bit.
- For the complete set of sensors (processor temperatures and clocks, fans): the
  [PawnIO](https://pawnio.eu) driver. The setup offers to install it; without it SideDeck still works with
  the sensors Windows exposes.
- On the device: any recent browser on the same network as the PC.

There is **no ready-made release yet**: for now SideDeck is built from source. The setup is **not
code-signed**, so Windows will warn about an unknown publisher.

## Build and install

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org) 20 or later
and, for the setup, [Inno Setup 6](https://jrsoftware.org/isinfo.php). From the root of the repository, in
PowerShell:

```powershell
cd web; npm ci; npm run build; cd ..          # pages -> src\SideDeck.Service\wwwroot
Remove-Item dist\stage -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish src\SideDeck.Service -c Release -r win-x64 --self-contained true -o dist\stage --nologo
dotnet publish src\SideDeck.Helper  -c Release -r win-x64 --self-contained true -o dist\stage --nologo
```

For the FPS, put PresentMon in `third_party\presentmon\` before publishing (see
[third_party/presentmon/README.md](third_party/presentmon/README.md)): without it everything else works and
the FPS simply have no value.

To build the setup, first put the official PawnIO installer in `third_party\pawnio\` (see
[third_party/pawnio/README.md](third_party/pawnio/README.md): it is not part of this repository), then:

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" tools\installer\SideDeck.iss   # -> dist\SideDeck-Setup-1.2.0.exe
```

Run the setup as administrator. It installs the `SideDeck` Windows service, registers the helper that starts
with your Windows session, and adds two shortcuts: the editor and the dashboard.

Then:

1. Open the editor on the PC: `http://localhost:8750/editor`.
2. In **Settings**, turn on *Local network access*: it opens port 8750 for private networks and the local
   subnet only.
3. Choose *Pair a device* and scan the QR code with the tablet or the phone, or type
   the address and the code in its browser.
4. Lay out its dashboard. The device follows as you go.

### Try it without installing

The published service runs as a normal program too, on another port and with its own data folder:

```powershell
dist\stage\SideDeck.Service.exe --SideDeck:Port=8751 --SideDeck:DataDir=$env:TEMP\sidedeck-try
```

It listens on `http://localhost:8751` only. Without administrator rights the sensors are limited.

### The Android shell

`android\build.ps1` builds `dist\android\SideDeck-shell.apk` with nothing but the Android SDK and a JDK 17 or
later: no Gradle, no downloads. It signs with Android Studio's debug key: to hand the app to other people,
sign it with a key of your own.

## How it is made

| | |
|---|---|
| `src/SideDeck.Service` | The Windows service (ASP.NET Core, .NET 8): sensors, history, dashboards, pairing, HTTP and WebSocket. |
| `src/SideDeck.Helper` | A small program in the user's session: presses keys, opens programs, reads and controls media and audio. Never elevated. |
| `web` | Dashboard and editor: Svelte 5, Vite, TypeScript. |
| `locales` | Every text of the interface, one JSON file per language. |
| `android` | The optional Android shell (plain Java, no libraries). |
| `tools/installer` | The Inno Setup script. |

[AGENTS.md](AGENTS.md) (in Italian) is the full map of the code and of the rules the project follows.

## Languages

SideDeck speaks **English and Italian**. The language is chosen in the editor (**Settings → Screen →
Language**) and applies to the editor, to the dashboards on every device and to the icon next to the Windows
clock; until you choose, it follows the language of Windows. The titles and names you typed yourself never
change.

Every text lives in one file per language, [`locales/en.json`](locales/en.json) and
[`locales/it.json`](locales/it.json): plain nested JSON, with `{placeholders}` in braces, read by the pages,
the service and the helper alike. **To add a language:**

1. Copy `locales/en.json` to `locales/<code>.json` (`de.json`, `ja.json`, `pt-BR.json`…) and translate the
   values. Set `"$language"` to the name of the language in the language itself. Leave the keys, the
   `{placeholders}` and the `<b>`/`<a1>` marks as they are. A text with `one`/`other` forms is a plural: use
   the forms your language needs (`zero`, `one`, `two`, `few`, `many`, `other`).
2. Run `node tools/check-locales.mjs`: it lists what is missing or does not match the English file. Anything
   you leave out is shown in English.
3. Build (see above), start a test instance and pick your language in the settings.
4. Open a pull request with that one file.

Optional extras: the Android shell follows the language of the device and keeps its few texts in
`android/res/values-<code>/strings.xml`; the setup has its own messages in `tools/installer/SideDeck.iss`.

## Security model, in short

- The editor and every control API answer **only to the PC itself** (loopback address, `localhost` in the
  address bar, matching origin), even when network access is on.
- From the network, a device sees nothing until it is **paired**; the PC keeps only a fingerprint of its
  secret. Removing a device from the editor cuts it off.
- A device never sends a command: it sends "this widget was touched". **What a key does is read on the PC from
  the saved layout**, and the layout sent to a device carries no paths, no shortcuts and no targets.
- The service runs as LocalSystem and **never presses keys or opens programs**. Those go through the helper,
  which runs with the normal rights of the logged-in user and refuses to run elevated.
- Network access is off until you turn it on. The firewall rule covers **private networks and the local
  subnet only**. SideDeck speaks plain HTTP: it is made for a home network you trust, not for the internet.

Found a problem? See [SECURITY.md](SECURITY.md).

## Known limits

- Windows only on the PC side; the setup is not code-signed.
- Full sensors need the PawnIO driver and a service running as administrator (the installed service does).
- FPS are measured by Intel's PresentMon, which the service runs. SideDeck shows frames per second and the
  time between frames, not the click-to-photon latency.
- Simulated keys do not reach windows opened as administrator.
- The Android shell does not start by itself when the device boots, and the PC needs a fixed address on the
  network.
- The data format may still change between versions without automatic conversion.

## Contributing

Issues, ideas and pull requests are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md).

## License and credits

SideDeck is released under the [MIT License](LICENSE).

It stands on the work of others: [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
(MPL 2.0) reads the sensors, [PawnIO](https://pawnio.eu) by namazso (GPL 2) is the driver behind them,
[PresentMon](https://github.com/GameTechDev/PresentMon) by Intel (MIT) measures the frames,
[NAudio](https://github.com/naudio/NAudio) (MIT) talks to Windows audio, [Svelte](https://svelte.dev) (MIT)
draws the pages. The full list is in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

SideDeck is an independent project. It is not affiliated with, sponsored or endorsed by Spotify, Microsoft,
Google or any hardware maker; their names are used only to say what SideDeck works with.
