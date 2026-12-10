# PawnIO

SideDeck reads the complete set of sensors (CPU temperatures, clocks, fan speeds) through
LibreHardwareMonitor, which needs the **PawnIO** kernel driver by namazso.

- Website: https://pawnio.eu
- Source: https://github.com/namazso/PawnIO
- License: GNU GPL v2 or later (`COPYING.txt` in this folder). The upstream project adds an exception
  for programs that talk to the driver only through its control interface: read it in the source
  repository. SideDeck does exactly that, through LibreHardwareMonitorLib, and contains no PawnIO code.

## The installer is not in this repository

The SideDeck setup offers to install PawnIO when the driver is missing. To do that it embeds the
**official, unmodified PawnIO installer**, signed by its author. That file is deliberately not committed:
a third-party driver installer does not belong in this source tree, and whoever redistributes a GPL
binary takes on the duty of offering its source.

Before building the setup, download `PawnIO_setup.exe` from the official website or from the releases of
the source repository and put it in this folder. The version SideDeck 1.0.0 was built and tested with:

| | |
|---|---|
| Version | 2.2.0 |
| SHA-256 | `1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032` |
| Signature | Authenticode, valid, signer `CN=namazso.eu, O=namazso` |

Check both before building:

```powershell
(Get-FileHash third_party\pawnio\PawnIO_setup.exe -Algorithm SHA256).Hash
(Get-AuthenticodeSignature third_party\pawnio\PawnIO_setup.exe).Status
```

Without the file the installer script does not compile. Everything else (the service, the helper, the
pages, a test instance) builds and runs without it.

## If you publish a setup

A SideDeck setup that embeds the PawnIO installer distributes a GPL binary. Whoever publishes it must
keep `COPYING.txt` with it (the setup installs it under `licenses\`) and tell users where the
corresponding source is: the tag of the same version in the source repository above. Mirroring that
source archive next to the release is the simplest way to stay on the safe side.
