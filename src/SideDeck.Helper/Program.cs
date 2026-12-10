using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using SideDeck;

// Il programma di supporto di SideDeck. Parte all'accesso a Windows, non ha finestre (solo l'icona accanto
// all'orologio) e resta in attesa del servizio: quando sulla dashboard viene premuto un pulsante che agisce sul PC,
// il servizio gli passa l'azione e lui la esegue qui, nella sessione dell'utente e con i suoi permessi normali.

var port = 8750;
for (var i = 0; i + 1 < args.Length; i++)
    if (args[i] == "--port" && int.TryParse(args[i + 1], out var given)) port = given;

// Mai con i permessi di amministratore: quello che un pulsante apre avrebbe gli stessi permessi.
if (Native.RunsElevated()) return;

// Uno solo per sessione (e per porta).
using var once = new Mutex(true, $@"Local\{ButtonAction.PipeName(port)}", out var first);
if (!first) return;

// L'icona accanto all'orologio: da lì si aprono editor e dashboard e si vede se il servizio risponde.
Tray.Start(port, () => Link.Connected);

// Il widget «Spotify» della dashboard: da qui il servizio sa cosa sta suonando.
PlayerWatch.Start();

// I tasti che mostrano lo stato del PC: da qui il servizio sa se audio e microfono sono muti.
StateWatch.Start();

// Quello che i due qui sopra leggono da Windows resta in memoria finché .NET non fa pulizia.
Tidy.Start();

while (true)
{
    try
    {
        await Serve(port);
    }
    catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or InvalidOperationException)
    {
        // Servizio fermo o in aggiornamento: si riprova.
    }
    await Task.Delay(3000);
}

static async Task Serve(int port)
{
    // «Identification»: chi sta dall'altra parte può sapere chi siamo, non agire al posto nostro.
    using var pipe = new NamedPipeClientStream(".", ButtonAction.PipeName(port), PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
    await pipe.ConnectAsync(2000);
    if (!Native.OwnedByService(pipe)) return;
    try
    {
        await Listen(pipe);
    }
    finally
    {
        Link.Close();
    }
}

static async Task Listen(NamedPipeClientStream pipe)
{
    using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, leaveOpen: true);

    // Sul canale si scrive da più punti (un'icona arriva quando è pronta, il riproduttore parla quando cambia
    // qualcosa): una riga alla volta.
    var turn = new SemaphoreSlim(1);
    async Task Write(byte[] line)
    {
        await turn.WaitAsync();
        try
        {
            await pipe.WriteAsync(line);
            await pipe.FlushAsync();
        }
        finally
        {
            turn.Release();
        }
    }
    Task Reply(int n, string? error, string? png = null) => Write(Link.Line(new { n, error, png }));
    Link.Open(Write);

    // Un comando al riproduttore dal widget «Spotify»: uno dell'elenco chiuso, ricontrollato anche qui.
    async Task Player(int n, string? command, double position)
    {
        try
        {
            var error = !PlayerCommand.Known(command) ? Texts.T("helper.invalidCommand")
                : command == PlayerCommand.Open ? Actions.OpenPlayer()
                : NowPlaying.Send(PlayerCommand.App, command!, position) ? null : Texts.T("helper.spotifyRefused");
            await Reply(n, error);
            // Il tempo che il riproduttore lo dica a Windows, poi si guarda subito com'è andata (e ancora poco dopo,
            // per chi ci mette di più).
            foreach (var wait in new[] { 150, 400 })
            {
                await Task.Delay(wait);
                PlayerWatch.Look();
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Il servizio nel frattempo se n'è andato: non c'è più a chi rispondere.
        }
    }

    // L'editor chiede l'icona di un programma o di un sito per metterla su un tasto: qui si legge soltanto.
    async Task Icon(int n, string target)
    {
        try
        {
            var site = SiteIcon.IsSite(target);
            var image = site ? await SiteIcon.Png(target) : AppIcon.Png(target);
            var missing = site ? Texts.T("helper.icon.site") : Texts.T("helper.icon.app");
            await Reply(n, image is null ? missing : null, image is null ? null : Convert.ToBase64String(image));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Il servizio nel frattempo se n'è andato: non c'è più a chi rispondere.
        }
    }

    while (await reader.ReadLineAsync() is { } line)
    {
        var n = 0;
        string? error;
        try
        {
            using var doc = JsonDocument.Parse(line);
            // Il servizio dice in che lingua sono i testi (al collegamento e a ogni cambio): vale per i messaggi
            // che tornano all'editor e per il menu dell'icona. Solo una delle lingue che ci sono.
            if (doc.RootElement.TryGetProperty("lang", out var lang))
            {
                if (lang.ValueKind == JsonValueKind.String) Texts.Language = lang.GetString()!;
                continue;
            }
            n = doc.RootElement.GetProperty("n").GetInt32();
            if (doc.RootElement.TryGetProperty("icon", out var icon))
            {
                // Un'icona può farsi aspettare (un sito lento, un disco di rete): la si cerca a parte, così un
                // pulsante premuto nel frattempo viene eseguito subito.
                var (number, target) = (n, icon.ValueKind == JsonValueKind.String ? icon.GetString()! : "");
                _ = Task.Run(() => Icon(number, target));
                continue;
            }
            if (doc.RootElement.TryGetProperty("player", out var player) && player.ValueKind == JsonValueKind.Object)
            {
                // Anche questo a parte: il riproduttore può metterci un momento a rispondere.
                var command = player.TryGetProperty("command", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                var position = player.TryGetProperty("position", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetDouble() : 0;
                var number = n;
                _ = Task.Run(() => Player(number, command, position));
                continue;
            }
            if (doc.RootElement.TryGetProperty("volume", out var volume))
            {
                // Il widget «Volume» porta il volume a un livello. Si fa qui, in fila con le altre richieste: mentre
                // si trascina la barra ne arrivano molte, e vanno eseguite nell'ordine in cui sono arrivate.
                error = VolumeCommand.Level(volume) is { } level ? PcAudio.SetLevel(level) : Texts.T("helper.invalidLevel");
                StateWatch.Look();
                await Reply(n, error);
                continue;
            }
            // Si ricontrolla tutto anche qui: si esegue solo un'azione scritta come previsto.
            var action = ButtonAction.Parse(doc.RootElement.GetProperty("action"));
            error = action is null ? Texts.T("helper.invalidAction") : Actions.Run(action);
            // Un comando multimediale può aver cambiato uno stato che i tasti mostrano (muto, microfono): il tempo
            // che Windows lo registri, e si guarda subito com'è andata.
            if (action?.Kind == ButtonAction.Media) _ = Task.Run(StateWatch.LookSoon);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            error = Texts.T("helper.invalidRequest");
        }
        await Reply(n, error);
    }
}

/// <summary>
/// Il collegamento con il servizio visto dal resto del programma: se c'è (per l'icona accanto all'orologio), e la
/// strada per dirgli qualcosa senza che lo abbia chiesto (cosa sta suonando il riproduttore).
/// </summary>
static class Link
{
    private static Func<byte[], Task>? _write;
    private static long _generation;

    public static bool Connected => _write is not null;

    /// <summary>Cambia a ogni nuovo collegamento: chi racconta qualcosa al servizio sa di dover ricominciare da capo.</summary>
    public static long Generation => Interlocked.Read(ref _generation);

    public static void Open(Func<byte[], Task> write)
    {
        Interlocked.Increment(ref _generation);
        Volatile.Write(ref _write, write);
    }

    public static void Close() => Volatile.Write(ref _write, null);

    /// <summary>Un messaggio come va sul canale: una riga di JSON.</summary>
    public static byte[] Line(object message) => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + "\n");

    /// <summary>Manda un messaggio al servizio; false se in questo momento non c'è, o se il canale è caduto.</summary>
    public static bool Push(object message)
    {
        if (Volatile.Read(ref _write) is not { } write) return false;
        try
        {
            write(Line(message)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            return false;
        }
    }
}

/// <summary>
/// La pulizia della memoria, chiesta a intervalli. Ogni lettura del riproduttore porta con sé la copertina del
/// brano (con Spotify, un 150 KB), e Windows la tiene impegnata finché .NET non butta via l'oggetto che la
/// rappresenta. .NET quella memoria non la vede: per lui sono oggetti minuscoli, e aspetta che siano migliaia. Il
/// programma arriverebbe così a un centinaio di megabyte prima di scendere di nuovo. Su un programma così piccolo
/// la pulizia dura un attimo: la si chiede ogni mezzo minuto.
/// </summary>
static class Tidy
{
    private const int EveryMs = 30_000;

    // Tenuto qui perché resti vivo quanto il programma.
    private static Timer? _timer;

    public static void Start() => _timer = new Timer(_ =>
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }, null, EveryMs, EveryMs);
}

/// <summary>Le azioni dei pulsanti. Ognuna restituisce null se è andata, altrimenti il motivo (lo vede chi usa l'editor).</summary>
static class Actions
{
    public static string? Run(ButtonAction action) => action.Kind switch
    {
        // «Microfono muto» non è un tasto della tastiera: si chiede a Windows.
        ButtonAction.Media => action.Key == PcState.MicMute ? PcAudio.ToggleMic() : Press([], KeyCodes.Media(action.Key!)!.Value),
        ButtonAction.Shortcut => Press(action.Mods!.Select(m => KeyCodes.Mod(m)!.Value).ToArray(), KeyCodes.Key(action.Key!)!.Value),
        ButtonAction.Open => Open(action.Target!, action.Args),
        _ => Texts.T("helper.notOnPc"),
    };

    /// <summary>Preme i modificatori, il tasto, e li rilascia in ordine inverso: come sulla tastiera.</summary>
    private static string? Press(ushort[] mods, ushort key)
    {
        var inputs = new List<Native.INPUT>();
        foreach (var m in mods) inputs.Add(Native.Key(m, up: false));
        inputs.Add(Native.Key(key, up: false));
        inputs.Add(Native.Key(key, up: true));
        foreach (var m in mods.Reverse()) inputs.Add(Native.Key(m, up: true));

        var sent = Native.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Native.INPUT>());
        return sent == inputs.Count ? null : Texts.T("helper.keysRefused");
    }

    /// <summary>Apre il riproduttore del widget «Spotify», se è chiuso.</summary>
    public static string? OpenPlayer() => Open(PlayerCommand.OpenAddress, null);

    private static string? Open(string target, string? args)
    {
        // «Copia come percorso» di Esplora file mette le virgolette: qui non servono.
        target = Environment.ExpandEnvironmentVariables(target.Trim().Trim('"'));
        if (target.Length == 0) return Texts.T("helper.noTarget");
        try
        {
            // Come un doppio clic o «Esegui» di Windows: programmi, file, cartelle, indirizzi web.
            var info = new ProcessStartInfo(target) { UseShellExecute = true, Arguments = args ?? "" };
            if (Path.IsPathFullyQualified(target) && Path.GetDirectoryName(target) is { Length: > 0 } dir && Directory.Exists(dir))
                info.WorkingDirectory = dir;
            using var started = Process.Start(info);
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return Texts.T("helper.openFailed", ("target", target), ("why", ex.Message));
        }
    }
}

static class Native
{
    /// <summary>
    /// Il programma è stato avviato «come amministratore» da un utente che di norma non lo è (permessi elevati con
    /// il controllo dell'account utente). Dove quel controllo è spento i permessi dell'utente sono già quelli pieni:
    /// non è un'elevazione, e lì si lavora.
    /// </summary>
    public static bool RunsElevated()
    {
        const int TokenElevationType = 18, Full = 2;
        using var me = WindowsIdentity.GetCurrent();
        return GetTokenInformation(me.Token, TokenElevationType, out var type, sizeof(int), out _) && type == Full;
    }

    /// <summary>
    /// Il canale è stato creato dal servizio (utente di sistema, o un amministratore), oppure da noi stessi (istanza
    /// di prova). Un programma qualunque che creasse un canale con lo stesso nome non verrebbe ascoltato.
    /// </summary>
    public static bool OwnedByService(PipeStream pipe)
    {
        if (pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner) return false;
        using var me = WindowsIdentity.GetCurrent();
        return owner.IsWellKnown(WellKnownSidType.LocalSystemSid) || owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || (me.User is { } user && owner.Equals(user));
    }

    public static INPUT Key(ushort vk, bool up)
    {
        const uint Keyboard = 1, ExtendedKey = 0x1, KeyUp = 0x2;
        return new INPUT
        {
            type = Keyboard,
            u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = (KeyCodes.Extended(vk) ? ExtendedKey : 0) | (up ? KeyUp : 0) } },
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        // Solo per la misura: Windows vuole la struttura grande quanto la sua variante più grande.
        [FieldOffset(0)] public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint count, INPUT[] inputs, int size);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int length, out int returned);
}
