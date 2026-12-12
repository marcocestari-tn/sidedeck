; Installer di SideDeck (Inno Setup 6).
; Prima di compilarlo: `npm run build` in web\ e, nella stessa cartella dist\stage (vuota), il servizio e poi il
; programma di supporto, che ne condivide il runtime:
; `dotnet publish src\SideDeck.Service -c Release -r win-x64 --self-contained true -o dist\stage`
; `dotnet publish src\SideDeck.Helper -c Release -r win-x64 --self-contained true -o dist\stage`.
; Compilazione: ISCC.exe tools\installer\SideDeck.iss  ->  dist\SideDeck-Setup-<versione>.exe

#define AppName "SideDeck"
#define AppVersion "1.1.1"
#define ServiceName "SideDeck"
#define RuleName "SideDeck"
#define Port "8750"
#define Exe "SideDeck.Service.exe"
; Il programma di supporto: gira nella sessione di chi usa il PC ed esegue le azioni dei pulsanti.
#define Helper "SideDeck.Helper.exe"

[Setup]
AppId={{6E1F5B0C-5C0B-4E0E-9A54-51DEDEC0A8F1}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=SideDeck
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\..\dist
OutputBaseFilename=SideDeck-Setup-{#AppVersion}
SetupIconFile=..\..\assets\sidedeck.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Il servizio lo fermiamo noi prima di copiare i file: niente richiesta di chiudere programmi.
CloseApplications=no
; L'unica scelta (il driver PawnIO) viene proposta solo quando manca: deve partire sempre da "si'",
; non da quello che era stato scelto in un'installazione precedente.
UsePreviousTasks=no

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
italian.OpenEditor=Apri l'editor di SideDeck
english.OpenEditor=Open the SideDeck editor
italian.StoppingService=Arresto del servizio SideDeck...
english.StoppingService=Stopping the SideDeck service...
italian.PawnIOTask=Installa il driver PawnIO di namazso (pawnio.eu), che serve per temperature e potenza del processore e sensori della scheda madre
english.PawnIOTask=Install the PawnIO driver by namazso (pawnio.eu), needed for CPU temperatures and power and motherboard sensors
italian.PawnIOGroup=Sensori completi:
english.PawnIOGroup=Full sensors:
italian.InstallingPawnIO=Installazione del driver PawnIO...
english.InstallingPawnIO=Installing the PawnIO driver...
italian.AskRemovePawnIO=Rimuovere anche il driver PawnIO?%n%nAltri programmi di monitoraggio potrebbero usarlo: in quel caso smetterebbero di leggere alcuni sensori.
english.AskRemovePawnIO=Remove the PawnIO driver too?%n%nOther monitoring programs may be using it: they would stop reading some sensors.
italian.AskRemoveData=Rimuovere anche il layout e le impostazioni di SideDeck?%n%nScegliendo No restano sul PC e una nuova installazione li ritrova.
english.AskRemoveData=Remove the SideDeck layout and settings too?%n%nIf you choose No they stay on this PC and a new installation finds them again.
italian.StartingService=Avvio del servizio SideDeck...
english.StartingService=Starting the SideDeck service...
italian.ServiceDescription=Legge i sensori del PC e serve la dashboard SideDeck a tablet e browser.
english.ServiceDescription=Reads the PC sensors and serves the SideDeck dashboard to tablets and browsers.

[Tasks]
; Proposto solo se il driver manca. PawnIO resta un programma separato (GPL 2, di namazso): vedi CREDITS.txt.
Name: "pawnio"; Description: "{cm:PawnIOTask}"; GroupDescription: "{cm:PawnIOGroup}"; Check: PawnIOMissing

[Dirs]
Name: "{commonappdata}\{#AppName}"

[InstallDelete]
; La cartella del sito e' tutta generata e viene ricopiata per intero: prima si svuota, cosi' non restano
; i file con il nome della versione precedente ne' quelli che il sito non ha piu'.
Type: filesandordirs; Name: "{app}\wwwroot"


[Files]
Source: "..\..\dist\stage\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\..\assets\sidedeck.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\third_party\CREDITS.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\third_party\pawnio\COPYING.txt"; DestDir: "{app}\licenses"; DestName: "PawnIO-COPYING.txt"; Flags: ignoreversion
; Programma di installazione ufficiale di PawnIO, non modificato: si esegue da una cartella temporanea e poi si toglie.
Source: "..\..\third_party\pawnio\PawnIO_setup.exe"; Flags: dontcopy

[Registry]
; Il programma di supporto parte all'accesso a Windows di ogni utente, con i permessi di quell'utente.
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#Helper}"""; Flags: uninsdeletevalue

[INI]
Filename: "{app}\Editor.url"; Section: "InternetShortcut"; Key: "URL"; String: "http://localhost:{#Port}/editor"
Filename: "{app}\Dashboard.url"; Section: "InternetShortcut"; Key: "URL"; String: "http://localhost:{#Port}/"

[Icons]
Name: "{group}\SideDeck Editor"; Filename: "{app}\Editor.url"; IconFilename: "{app}\sidedeck.ico"
Name: "{group}\SideDeck Dashboard"; Filename: "{app}\Dashboard.url"; IconFilename: "{app}\sidedeck.ico"
Name: "{group}\Crediti e licenze"; Filename: "{app}\CREDITS.txt"

[Run]
; Il programma di supporto riparte subito, per chi ha avviato l'installazione e con i suoi permessi normali.
; Se l'installazione e' partita gia' "come amministratore" non c'e' un utente normale a cui tornare: il programma
; se ne accorge e si chiude da solo, e parte al prossimo accesso a Windows.
Filename: "{app}\{#Helper}"; Flags: nowait runasoriginaluser
Filename: "{app}\Editor.url"; Description: "{cm:OpenEditor}"; Flags: postinstall shellexec nowait skipifsilent runasoriginaluser

[UninstallDelete]
; La cartella del programma contiene solo file nostri (i dati dell'utente stanno altrove): si toglie tutta,
; anche se era nata prima dell'installer e sarebbe rimasta vuota.
Type: filesandordirs; Name: "{app}"

[Code]
function Run(const FileName, Params: String): Integer;
var
  rc: Integer;
begin
  if Exec(ExpandConstant('{sys}\' + FileName), Params, '', SW_HIDE, ewWaitUntilTerminated, rc) then
    Result := rc
  else
    Result := -1;
end;

function ServiceExists(const Name: String): Boolean;
begin
  Result := Run('sc.exe', 'query "' + Name + '"') = 0;
end;

// Ferma un servizio e aspetta che sia fermo davvero ("net stop" ritorna solo a servizio fermo).
procedure StopService(const Name: String);
begin
  if ServiceExists(Name) then
    Run('net.exe', 'stop "' + Name + '" /y');
end;

// PawnIO conta come presente solo se c'e' il driver e anche la sua voce in "App installate": la libreria dei
// sensori lo usa solo se trova quella voce. Una disinstallazione rimasta a meta' lascia il driver ma non la
// voce: in quel caso va rimesso, altrimenti i sensori restano limitati.
function PawnIOMissing: Boolean;
begin
  Result := not RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\PawnIO')
    or not (RegKeyExists(HKLM64, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO')
      or RegKeyExists(HKLM32, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  WizardForm.PreparingLabel.Caption := CustomMessage('StoppingService');
  StopService('{#ServiceName}');
  // Il programma avviato a mano, fuori dal servizio.
  Run('taskkill.exe', '/F /IM {#Exe}');
  // Il programma di supporto: i suoi file stanno per essere sostituiti. Prima con garbo, cosi' toglie da se'
  // la sua icona accanto all'orologio; poi comunque, in tutte le sessioni.
  Run('taskkill.exe', '/IM {#Helper}');
  Sleep(800);
  Run('taskkill.exe', '/F /IM {#Helper}');
  Sleep(500);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  exe, data: String;
  rc: Integer;
begin
  if CurStep <> ssPostInstall then
    exit;
  WizardForm.StatusLabel.Caption := CustomMessage('StartingService');
  exe := ExpandConstant('{app}\{#Exe}');
  data := ExpandConstant('{commonappdata}\{#AppName}');

  if ServiceExists('{#ServiceName}') then
    Run('sc.exe', 'config "{#ServiceName}" binPath= "\"' + exe + '\"" start= auto')
  else
    Run('sc.exe', 'create "{#ServiceName}" binPath= "\"' + exe + '\"" start= auto DisplayName= "{#AppName}"');
  Run('sc.exe', 'description "{#ServiceName}" "' + CustomMessage('ServiceDescription') + '"');
  // Se il servizio cade: due riavvii dopo 5 secondi, poi uno ogni 30; il conteggio si azzera dopo un giorno.
  Run('sc.exe', 'failure "{#ServiceName}" reset= 86400 actions= restart/5000/restart/5000/restart/30000');
  // Deve partire dopo il firewall di Windows: lo stato "rete aperta/chiusa" si legge dalla regola all'avvio.
  if ServiceExists('MpsSvc') then
    Run('sc.exe', 'config "{#ServiceName}" depend= MpsSvc');

  // Se l'accesso dalla rete era aperto, la regola deve puntare al programma installato (senza regola non fa nulla).
  Run('netsh.exe', 'advfirewall firewall set rule name="{#RuleName}" new program="' + exe + '"');

  // I dati sono letti da un servizio di sistema: gli utenti normali possono solo leggerli.
  Run('icacls.exe', '"' + data + '" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX');

  // Il driver va messo prima di avviare il servizio, che lo cerca alla partenza.
  if WizardIsTaskSelected('pawnio') then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('InstallingPawnIO');
    ExtractTemporaryFile('PawnIO_setup.exe');
    if Exec(ExpandConstant('{tmp}\PawnIO_setup.exe'), '-install -silent', '', SW_HIDE, ewWaitUntilTerminated, rc) then
    begin
      Log('PawnIO setup: codice di uscita ' + IntToStr(rc));
      // Si ricorda che il driver l'ha messo SideDeck: alla disinstallazione la proposta di toglierlo parte da "Si".
      if (rc = 0) or (rc = 3010) then
        RegWriteDWordValue(HKLM, 'SOFTWARE\{#AppName}', 'InstalledPawnIO', 1);
    end
    else
      Log('PawnIO setup: non avviato (' + SysErrorMessage(rc) + ')');
    WizardForm.StatusLabel.Caption := CustomMessage('StartingService');
  end;

  Run('sc.exe', 'start "{#ServiceName}"');
end;

var
  RemovePawnIO, RemoveData: Boolean;

function HasParam(const Name: String): Boolean;
var
  i: Integer;
begin
  Result := False;
  for i := 1 to ParamCount do
    if CompareText(ParamStr(i), Name) = 0 then
      Result := True;
end;

// Il programma di disinstallazione di PawnIO, letto dalla sua voce in "App installate" ('' se non c'e').
function PawnIOUninstaller: String;
var
  s: String;
begin
  Result := '';
  if RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO', 'UninstallString', s) then
    if (Length(s) > 2) and (s[1] = '"') then
    begin
      Delete(s, 1, 1);
      Result := Copy(s, 1, Pos('"', s) - 1);
    end;
  if (Result <> '') and not FileExists(Result) then
    Result := '';
end;

// Cosa togliere oltre al programma:
// - con la finestra: lo si chiede (driver PawnIO, poi layout e impostazioni);
// - in silenzio: niente, a meno del parametro /ALL che toglie tutto (serve per le prove dell'installer).
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  un: String;
  def, rc: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    un := PawnIOUninstaller;
    if HasParam('/ALL') then
    begin
      RemovePawnIO := True;
      RemoveData := True;
    end
    else if not UninstallSilent then
    begin
      if un <> '' then
      begin
        if RegValueExists(HKLM, 'SOFTWARE\{#AppName}', 'InstalledPawnIO') then
          def := MB_DEFBUTTON1
        else
          def := MB_DEFBUTTON2;
        RemovePawnIO := MsgBox(CustomMessage('AskRemovePawnIO'), mbConfirmation, MB_YESNO or def) = IDYES;
      end;
      RemoveData := MsgBox(CustomMessage('AskRemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
    end;

    StopService('{#ServiceName}');
    Run('sc.exe', 'delete "{#ServiceName}"');
    Run('netsh.exe', 'advfirewall firewall delete rule name="{#RuleName}"');
    // Ci si assicura che il programma sia chiuso davvero prima di toccare il driver.
    Run('taskkill.exe', '/F /IM {#Exe}');
    Run('taskkill.exe', '/IM {#Helper}');
    Sleep(800);
    Run('taskkill.exe', '/F /IM {#Helper}');
    Sleep(2000);

    if RemovePawnIO and (un <> '') then
    begin
      // La cartella di lavoro NON deve essere quella di PawnIO: lasciandola vuota Inno usa la cartella del
      // programma avviato, e il programma di PawnIO non riesce a togliere la cartella in cui sta lavorando.
      if Exec(un, '-uninstall -silent', ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, rc) then
      begin
        if (rc = 0) or (rc = 3010) then
          Log('PawnIO disinstallato: codice di uscita ' + IntToStr(rc))
        else
          Log('PawnIO: disinstallazione NON riuscita, codice di uscita ' + IntToStr(rc));
      end
      else
        Log('PawnIO: disinstallazione non avviata (' + SysErrorMessage(rc) + ')');
    end;
  end;

  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteKeyIncludingSubkeys(HKLM, 'SOFTWARE\{#AppName}');
    if RemoveData then
      DelTree(ExpandConstant('{commonappdata}\{#AppName}'), True, True, True);
  end;
end;
