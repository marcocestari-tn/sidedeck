<#
  Prova dell'installer su questo PC (da amministratore): aggiornamento sopra l'installazione presente,
  disinstallazione, reinstallazione. Alla fine riapre l'accesso dalla rete se all'inizio era aperto.
  Con -Full fa anche il giro completo: disinstallazione di tutto (/ALL: via anche driver PawnIO, dashboard e
  impostazioni), reinstallazione da zero (che rimette PawnIO) e ripristino dei dati salvati prima
  (dashboard, immagini dei pulsanti, dispositivi abbinati, preferenze).
  Il risultato finisce in dist\installer-test.log.

  -Snapshot: cartella con una copia dei dati del servizio (C:\ProgramData\SideDeck) fatta prima della prova.
  Serve da riferimento per "dashboard uguali" e, con -Full, è quello che viene rimesso alla fine.

  Disinstalla e reinstalla il programma vero: mentre gira, dashboard e pulsanti non rispondono. L'installer chiude
  il programma di supporto e, lanciato da amministratore, non lo può riavviare con i permessi normali: alla fine
  va riavviato a mano da una shell non elevata, oppure riparte al prossimo accesso a Windows.
#>
param([switch]$Full, [Parameter(Mandatory)][string]$Snapshot)
$ErrorActionPreference = 'Continue'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$setup = Get-ChildItem (Join-Path $root 'dist\SideDeck-Setup-*.exe') | Sort-Object LastWriteTime | Select-Object -Last 1
$log = Join-Path $root 'dist\installer-test.log'
$app = Join-Path $env:ProgramFiles 'SideDeck'
$dataDir = Join-Path $env:ProgramData 'SideDeck'
$dashboards = Join-Path $dataDir 'dashboards.json'
$Snapshot = (Resolve-Path $Snapshot).Path
$backup = Join-Path $Snapshot 'dashboards.json'
# I dati dell'utente: le dashboard, i dispositivi abbinati, le preferenze e la cartella con le immagini dei pulsanti.
$userFiles = 'dashboards.json', 'devices.json', 'prefs.json'
$userDirs = 'images'

function Say($t) { $t | Tee-Object -FilePath $log -Append }
function Status {
    foreach ($i in 1..40) {
        try { $s = Invoke-RestMethod 'http://localhost:8750/api/status' -TimeoutSec 2; if ($s.state -ne 'starting') { return $s } } catch { }
        Start-Sleep -Milliseconds 700
    }
    return $null
}
# Quanti sensori vede davvero il servizio (lo stato da solo non basta: va contato il catalogo).
function Sensors {
    try {
        $ws = [System.Net.WebSockets.ClientWebSocket]::new()
        $ws.ConnectAsync([Uri]'ws://localhost:8750/ws', [Threading.CancellationToken]::None).Wait(5000) | Out-Null
        $buf = [byte[]]::new(4MB)
        foreach ($i in 1..6) {
            $ms = [IO.MemoryStream]::new()
            do { $res = $ws.ReceiveAsync([ArraySegment[byte]]::new($buf), [Threading.CancellationToken]::None).GetAwaiter().GetResult(); $ms.Write($buf, 0, $res.Count) } until ($res.EndOfMessage)
            $m = [Text.Encoding]::UTF8.GetString($ms.ToArray()) | ConvertFrom-Json -Depth 30
            if ($m.sensors) {
                $ws.Dispose()
                return "$(@($m.sensors).Count) in tutto, scheda madre $(@($m.sensors | Where-Object { $_.id -like '/lpc/*' }).Count)"
            }
        }
        $ws.Dispose()
        return 'catalogo non ricevuto'
    } catch { return "non leggibili ($($_.Exception.Message))" }
}
function Report($title) {
    Say "== $title"
    $svc = Get-CimInstance Win32_Service -Filter "Name='SideDeck'"
    Say "servizio      : $(if ($svc) { "$($svc.State), $($svc.StartMode), $($svc.StartName), $($svc.PathName)" } else { 'assente' })"
    $s = Status
    Say "stato         : $(if ($s) { $s | ConvertTo-Json -Compress -Depth 4 } else { 'non risponde' })"
    Say "cartella      : $(Test-Path $app)  file: $(if (Test-Path $app) { (Get-ChildItem $app -Recurse -File).Count })"
    Say "dashboard uguali: $(if (-not (Test-Path $dashboards)) { 'file assente' } elseif (-not (Test-Path $backup)) { 'nel riferimento non ci sono' } else { (Get-FileHash $dashboards).Hash -eq (Get-FileHash $backup).Hash })"
    $run = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).SideDeck
    Say "supporto      : all'accesso $(if ($run) { $run } else { 'non registrato' }), file $(Test-Path (Join-Path $app 'SideDeck.Helper.exe')), in esecuzione $([bool](Get-Process 'SideDeck.Helper' -ErrorAction SilentlyContinue))"
    $r = Get-NetFirewallRule -DisplayName 'SideDeck' -ErrorAction SilentlyContinue
    Say "firewall      : $(if ($r) { ($r | Get-NetFirewallApplicationFilter).Program } else { 'nessuna regola' })"
    $u = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object DisplayName -eq 'SideDeck'
    Say "app installate: $(if ($u) { "$($u.DisplayName) $($u.DisplayVersion)" } else { 'assente' })"
    Say "menu Start    : $((Get-ChildItem (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\SideDeck') -ErrorAction SilentlyContinue).Name -join ', ')"
    Say "crediti       : $(Test-Path (Join-Path $app 'CREDITS.txt'))  licenza PawnIO: $(Test-Path (Join-Path $app 'licenses\PawnIO-COPYING.txt'))"
    Say "driver PawnIO : $((Get-CimInstance Win32_SystemDriver -Filter "Name='PawnIO'").State)"
    Say "cartella dati : $(Test-Path $dataDir)  file: $((Get-ChildItem $dataDir -ErrorAction SilentlyContinue).Name -join ', ')"
    $drvKey = Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Services\PawnIO' -ErrorAction SilentlyContinue
    # Se il driver è "da cancellare al riavvio" l'installer lo crede presente e non lo rimette: va saputo.
    Say "PawnIO        : in App installate $(Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO'), chiave del driver $([bool]$drvKey), da cancellare al riavvio $([bool]$drvKey.DeleteFlag), messo da SideDeck $([bool](Get-ItemProperty 'HKLM:\SOFTWARE\SideDeck' -ErrorAction SilentlyContinue).InstalledPawnIO)"
    Say "PawnIO file   : cartella del programma $(Test-Path (Join-Path $env:ProgramFiles 'PawnIO')) ($((Get-ChildItem (Join-Path $env:ProgramFiles 'PawnIO') -ErrorAction SilentlyContinue).Name -join ', ')), pacchetto driver nel sistema $([bool](pnputil /enum-drivers 2>$null | Select-String 'pawnio.inf'))"
    Say "sensori       : $(Sensors)"
    if ($svc) { Say "dipende da    : $((Get-Service SideDeck).ServicesDependedOn.Name -join ', ')" }
}
function Install($n) {
    $p = Start-Process $setup.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$root\dist\setup-$n.log`"" -Wait -PassThru
    Say "setup codice di uscita: $($p.ExitCode)"
}

Remove-Item $log -ErrorAction SilentlyContinue
Say "Setup: $($setup.Name)  $(Get-Date -Format s)"
$lanBefore = (Status).lan
Say "rete aperta all'inizio: $lanBefore"

Install 1
Report 'Dopo aggiornamento sopra l''installazione presente'

$un = Join-Path $app 'unins000.exe'
$p = Start-Process $un -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
foreach ($i in 1..40) { if (-not (Test-Path $un)) { break }; Start-Sleep -Milliseconds 500 }
Say "disinstallazione codice di uscita: $($p.ExitCode)"
Report 'Dopo disinstallazione'
Say "processo ancora vivo: $([bool](Get-Process 'SideDeck.Service' -ErrorAction SilentlyContinue))"

Install 2
Report 'Dopo reinstallazione'

if ($Full) {
    Say "dati di riferimento: $Snapshot ($((Get-ChildItem $Snapshot).Name -join ', '))"
    $p = Start-Process $un -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/ALL', "/LOG=`"$root\dist\uninstall-all.log`"" -Wait -PassThru
    foreach ($i in 1..40) { if (-not (Test-Path $un)) { break }; Start-Sleep -Milliseconds 500 }
    Say "disinstallazione completa codice di uscita: $($p.ExitCode)"
    Say "driver nel registro della disinstallazione: $((Select-String -Path "$root\dist\uninstall-all.log" -Pattern 'PawnIO' -ErrorAction SilentlyContinue).Line -join ' | ')"
    Report 'Dopo disinstallazione completa (/ALL)'

    Install 3
    Report 'Dopo installazione da zero (deve aver rimesso PawnIO)'
    Say "dashboard nuove: $(if (Test-Path $dashboards) { "$(@((Get-Content -Raw $dashboards | ConvertFrom-Json).PSObject.Properties).Count) nel file" } else { 'nessun file: vale quella predefinita' })"
    try { $served = Invoke-RestMethod 'http://localhost:8750/api/layout' -TimeoutSec 5; Say "dashboard servita: griglia $($served.grid.cols)x$($served.grid.rows), $(@($served.pages).Count) pagine, $(@($served.pages | ForEach-Object { $_.widgets }).Count) widget, nome '$($served.name)'" } catch { Say "dashboard servita: $($_.Exception.Message)" }
    Say "driver nel registro del setup: $((Select-String -Path "$root\dist\setup-3.log" -Pattern 'PawnIO setup' -ErrorAction SilentlyContinue).Line -join ' | ')"

    # Si rimettono i dati di prima: a servizio fermo, perché li legge all'avvio.
    Stop-Service SideDeck -Force
    foreach ($f in $userFiles) {
        $dst = Join-Path $dataDir $f
        if (Test-Path $dst) { Remove-Item -LiteralPath $dst -Force }
        $src = Join-Path $Snapshot $f
        if (Test-Path $src) { Copy-Item -LiteralPath $src -Destination $dst -Force }
    }
    foreach ($d in $userDirs) {
        $dst = Join-Path $dataDir $d
        if (Test-Path $dst) { Remove-Item -LiteralPath $dst -Recurse -Force }
        $src = Join-Path $Snapshot $d
        if (Test-Path $src) { Copy-Item -LiteralPath $src -Destination $dst -Recurse -Force }
    }
    Start-Service SideDeck
    Report 'Dopo aver rimesso i dati'
    foreach ($f in $userFiles) {
        $src = Join-Path $Snapshot $f
        if (Test-Path $src) { Say "  $f uguale a prima: $((Get-FileHash $src).Hash -eq (Get-FileHash (Join-Path $dataDir $f) -ErrorAction SilentlyContinue).Hash)" }
    }
    foreach ($d in $userDirs) {
        $src = Join-Path $Snapshot $d
        if (Test-Path $src) { Say "  $d uguale a prima: $(((Get-ChildItem $src -File | Get-FileHash | ForEach-Object Hash | Sort-Object) -join ' ') -eq ((Get-ChildItem (Join-Path $dataDir $d) -File -ErrorAction SilentlyContinue | Get-FileHash | ForEach-Object Hash | Sort-Object) -join ' '))" }
    }
}

if ($lanBefore) {
    try { Invoke-RestMethod -Method Post 'http://localhost:8750/api/admin/lan' -ContentType 'application/json' -Body '{"enabled":true}' -TimeoutSec 10 | Out-Null } catch { Say "riapertura rete: $($_.Exception.Message)" }
    Start-Sleep -Seconds 3
    Report 'Dopo aver riaperto la rete'
}
Say 'FINE'
