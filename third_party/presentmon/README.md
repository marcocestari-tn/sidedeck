# PresentMon

SideDeck does not measure frames itself: the service runs **PresentMon**, Intel's tool for it, and reads the
numbers it writes (one line per presented frame).

- Source: https://github.com/GameTechDev/PresentMon
- License: MIT (`LICENSE.txt` in this folder; it is shipped next to the program).

## The program is not in this repository

Only the console application is needed (about 1 MB), not the full PresentMon installer. It is deliberately
not committed: download it from the releases of the source repository and put it in this folder, keeping its
name (`PresentMon-<version>-x64.exe`). The service project copies it to `presentmon\PresentMon.exe` next to
the service.

The version SideDeck 1.1.0 was built and tested with:

| | |
|---|---|
| File | `PresentMon-2.6.1-x64.exe` (980,320 bytes) |
| SHA-256 | `809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A` |
| Signature | Authenticode, valid, signer `CN=Intel Corporation, O=Intel Corporation` |

Check both before building:

```powershell
(Get-FileHash third_party\presentmon\PresentMon-2.6.1-x64.exe -Algorithm SHA256).Hash
(Get-AuthenticodeSignature third_party\presentmon\PresentMon-2.6.1-x64.exe).Status
```

Keep one version only in the folder. Without the file everything builds and runs; the FPS sensors simply have
no value, and the service log says why.

## If you publish a setup

The setup then distributes the PresentMon binary: keep `LICENSE.txt` with it (the build copies it to
`presentmon\`) and keep its entry in `third_party/CREDITS.txt`.
