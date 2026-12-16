# Third-party notices

SideDeck itself is released under the MIT License (see `LICENSE`). It uses the components below, each under
its own license. Versions are the ones SideDeck 1.2.0 is built with. The same list, in the form shipped with
the setup, is in `third_party/CREDITS.txt`.

## Shipped with the program

| Component | Version | License | Used for |
|---|---|---|---|
| [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | 0.9.6 | MPL 2.0 | Reading the PC's sensors (service). Used unmodified, as the published package. |
| HidSharp | 2.6.4 | Apache 2.0 | Dependency of LibreHardwareMonitorLib. |
| DiskInfoToolkit, RAMSPDToolkit-NDD, BlackSharp.Core | 1.1.2, 1.4.2, 1.0.7 | MPL 2.0 | Dependencies of LibreHardwareMonitorLib. |
| [PresentMon](https://github.com/GameTechDev/PresentMon) by Intel (console application) | 2.6.1 | MIT | Measures the frames programs present: the service runs it and reads its numbers for the FPS. The official program, unmodified and signed by Intel. It is **not** in this repository: see `third_party/presentmon/README.md`. License text: `third_party/presentmon/LICENSE.txt`. |
| [NAudio](https://github.com/naudio/NAudio) (NAudio.Wasapi, NAudio.Core) | 2.4.0 | MIT | Volume and mute of output and microphone (helper). |
| .NET 8 runtime, ASP.NET Core, Microsoft.Extensions.*, System.Management, System.IO.Ports, System.CodeDom, System.Threading.AccessControl | 8.x / 10.x | MIT | Runtime and base libraries (self-contained publish). |
| Microsoft.Windows.SDK.NET, WinRT.Runtime | 10.0.19041.56 | Windows SDK license terms | Lets the helper call the Windows media-session interfaces. |
| [Svelte](https://svelte.dev) | 5 | MIT | The runtime of the dashboard and editor pages. |
| qrcode-generator | 2.0.4 | MIT | Draws the pairing QR code in the editor. |

## Offered by the setup, not part of SideDeck

| Component | Version | License | Notes |
|---|---|---|---|
| [PawnIO](https://pawnio.eu) by namazso | 2.2.0 | GPL 2.0 or later | Kernel driver LibreHardwareMonitor needs for the complete sensors. The setup can run its official, unmodified, signed installer when the driver is missing. It stays a separate program, with its own entry among the installed apps. The installer is **not** in this repository: see `third_party/pawnio/README.md`. License text: `third_party/pawnio/COPYING.txt`. |

## Build tools (not shipped)

Vite (MIT), @sveltejs/vite-plugin-svelte (MIT), TypeScript (Apache 2.0), esbuild (MIT), Rollup (MIT) and
their dependencies listed in `web/package-lock.json`; Inno Setup for the installer.

## Names and trademarks

Spotify, Windows, Android and the names of hardware makers belong to their owners. SideDeck is an independent
project, not affiliated with or endorsed by any of them: it shows what the Windows media session reports
and uses no Spotify API or account.
