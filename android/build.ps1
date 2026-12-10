# Compila il guscio Android di SideDeck (prova) con quello che c'è già sul PC: gli strumenti dell'SDK di Android
# e un JDK. Niente Gradle e niente librerie, quindi non scarica nulla.
# Uso:  .\android\build.ps1        ->  dist\android\SideDeck-shell.apk
# Firma: la chiave di prova che Android Studio tiene nel profilo dell'utente (debug.keystore). Non ne crea altre.

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path $here
$out = Join-Path $root 'dist\android'

$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { Join-Path $env:LOCALAPPDATA 'Android\Sdk' }
$tools = Get-ChildItem (Join-Path $sdk 'build-tools') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$platform = Get-ChildItem (Join-Path $sdk 'platforms') -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'android.jar') } | Sort-Object Name | Select-Object -Last 1
$jdk = Get-ChildItem 'C:\Program Files\Java', 'C:\Program Files\Eclipse Adoptium', 'C:\Program Files\Microsoft' -Directory -Filter 'jdk-*' -ErrorAction SilentlyContinue |
    Where-Object { (Test-Path (Join-Path $_.FullName 'bin\javac.exe')) -and $_.Name -match '^jdk-(1[7-9]|2\d)' } | Sort-Object Name | Select-Object -First 1
$keystore = Join-Path $env:USERPROFILE '.android\debug.keystore'
if (-not $tools -or -not $platform -or -not $jdk) { throw "Servono l'SDK di Android (build-tools e una piattaforma) e un JDK 17 o successivo." }
if (-not (Test-Path $keystore)) { throw "Manca la chiave di prova di Android Studio ($keystore): qui non se ne creano." }

$android = Join-Path $platform.FullName 'android.jar'
$java = Join-Path $jdk.FullName 'bin\java.exe'
$javac = Join-Path $jdk.FullName 'bin\javac.exe'
function Run([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path $exe -Leaf) è uscito con $LASTEXITCODE" }
}

Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
$res = Join-Path $out 'res'; $classes = Join-Path $out 'classes'; $dex = Join-Path $out 'dex'; $gen = Join-Path $out 'gen'
New-Item -ItemType Directory -Force (Join-Path $res 'mipmap'), $classes, $dex, $gen | Out-Null

# I testi, una cartella per lingua (values = inglese, values-it = italiano...): l'app segue la lingua del dispositivo.
Copy-Item (Join-Path $here 'res\*') $res -Recurse

# L'icona è quella del sito, la stessa della dashboard.
Copy-Item (Join-Path $root 'web\public\icon-192.png') (Join-Path $res 'mipmap\icon.png')

# Risorse e manifest -> un pacchetto ancora senza codice.
Run (Join-Path $tools.FullName 'aapt2.exe') @('compile', '--dir', $res, '-o', (Join-Path $out 'res.zip'))
Run (Join-Path $tools.FullName 'aapt2.exe') @('link', '-o', (Join-Path $out 'base.apk'), '-I', $android, '--manifest', (Join-Path $here 'AndroidManifest.xml'), '--java', $gen, (Join-Path $out 'res.zip'))

# Java -> classi -> il formato di Android.
$sources = @(Get-ChildItem (Join-Path $here 'src') -Recurse -Filter *.java | ForEach-Object FullName) + @(Get-ChildItem $gen -Recurse -Filter *.java | ForEach-Object FullName)
Run $javac (@('-encoding', 'UTF-8', '-source', '11', '-target', '11', '-Xlint:-options', '-classpath', $android, '-d', $classes) + $sources)
$compiled = Get-ChildItem $classes -Recurse -Filter *.class | ForEach-Object FullName
Run $java (@('-cp', (Join-Path $tools.FullName 'lib\d8.jar'), 'com.android.tools.r8.D8', '--release', '--min-api', '26', '--lib', $android, '--output', $dex) + $compiled)

# Il codice dentro il pacchetto, poi allineamento e firma.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open((Join-Path $out 'base.apk'), 'Update')
try { [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $dex 'classes.dex'), 'classes.dex') | Out-Null } finally { $zip.Dispose() }
$apk = Join-Path $out 'SideDeck-shell.apk'
Run (Join-Path $tools.FullName 'zipalign.exe') @('-f', '4', (Join-Path $out 'base.apk'), $apk)
Run $java @('-jar', (Join-Path $tools.FullName 'lib\apksigner.jar'), 'sign', '--ks', $keystore, '--ks-pass', 'pass:android', '--ks-key-alias', 'androiddebugkey', '--key-pass', 'pass:android', $apk)
Run $java @('-jar', (Join-Path $tools.FullName 'lib\apksigner.jar'), 'verify', $apk)

"{0}  ({1:N0} KB)  build-tools {2}, {3}, {4}" -f $apk, ((Get-Item $apk).Length / 1KB), $tools.Name, $platform.Name, $jdk.Name
