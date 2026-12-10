using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SideDeck.Service;

/// <summary>
/// Il canale verso il programma di supporto (SideDeck.Helper), che gira nella sessione di chi usa il PC. Il
/// servizio è un servizio di sistema: non preme tasti e non apre programmi. Quando un pulsante della dashboard
/// agisce sul PC, l'azione passa da qui e la esegue il programma di supporto, con i permessi normali dell'utente.
/// Il canale lo crea il servizio e il programma di supporto vi si collega, mai il contrario.
/// </summary>
public sealed class HelperLink : BackgroundService
{
    /// <summary>Il motivo dato quando non c'è nessun programma di supporto collegato.</summary>
    public static string NoHelper => Texts.T("service.helper.notRunning");

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>La risposta a una richiesta: il motivo se non è andata, altrimenti (per un'icona) l'immagine.</summary>
    private sealed record Reply(string? Error, byte[]? Png = null);

    /// <summary>Una riga più lunga di così non è una risposta: è l'immagine più grande che si accetta, scritta in base64.</summary>
    private const int MaxLine = ImageStore.MaxBytes / 3 * 4 + 4096;

    private sealed class Peer(NamedPipeServerStream pipe, uint session, long order)
    {
        public NamedPipeServerStream Pipe => pipe;
        public uint Session => session;
        public long Order => order;
        public SemaphoreSlim Writing { get; } = new(1, 1);
        public ConcurrentDictionary<int, TaskCompletionSource<Reply>> Pending { get; } = new();
    }

    private readonly string _name;
    private readonly PlayerHub _player;
    private readonly StateHub _states;
    private readonly ILogger<HelperLink> _log;
    private readonly ConcurrentDictionary<Guid, Peer> _peers = new();
    private long _order;
    private int _request;
    /// <summary>
    /// Chi ha raccontato per ultimo cosa suona il riproduttore e gli stati del PC: quando se ne va, quello che ha
    /// raccontato non vale più.
    /// </summary>
    private Peer? _teller;

    public HelperLink(SideDeckSettings settings, PlayerHub player, StateHub states, ILogger<HelperLink> log)
    {
        _name = ButtonAction.PipeName(settings.Port);
        _player = player;
        _states = states;
        _log = log;
    }

    /// <summary>C'è almeno un programma di supporto collegato: i pulsanti che agiscono sul PC funzionano.</summary>
    public bool Connected => !_peers.IsEmpty;

    /// <summary>Fa eseguire un'azione sul PC. Restituisce null se è andata, altrimenti il motivo.</summary>
    public async Task<string?> Run(ButtonAction action) => (await Ask(n => new { n, action })).Error;

    /// <summary>
    /// L'icona che Windows mostra per un programma, un file o una cartella, come PNG. La prende il programma di
    /// supporto perché vede il PC come lo vede l'utente (i suoi percorsi, i suoi collegamenti).
    /// </summary>
    public async Task<(byte[]? Png, string? Error)> Icon(string target)
    {
        var reply = await Ask(n => new { n, icon = target }, seconds: 12);
        return (reply.Png, reply.Png is null ? reply.Error ?? Texts.T("service.helper.noIcon") : null);
    }

    /// <summary>
    /// Un comando al riproduttore dal widget «Spotify»: uno dei nomi di <see cref="PlayerCommand"/> e, per lo
    /// spostamento, il punto del brano in secondi. Restituisce null se è andata, altrimenti il motivo.
    /// </summary>
    public async Task<string?> Player(string command, double position) =>
        (await Ask(n => new { n, player = new { command, position } })).Error;

    /// <summary>
    /// Il widget «Volume» porta il volume a un livello (da 0 a 100). Mentre si trascina la barra ne arrivano molti
    /// di fila: al programma di supporto se ne manda uno alla volta, e quando ha finito si passa all'ultimo
    /// chiesto nel frattempo, saltando quelli in mezzo. Così il volume finisce sempre dove si è fermato il dito, e
    /// non si accumulano richieste. <paramref name="failed"/> è chiamato con il motivo se quel livello non è andato.
    /// </summary>
    public void Volume(int level, Action<string> failed)
    {
        lock (_volumeGate)
        {
            _volumeWanted = (level, failed);
            if (_volumeBusy) return;
            _volumeBusy = true;
        }
        _ = Task.Run(async () =>
        {
            while (true)
            {
                (int Level, Action<string> Failed) next;
                lock (_volumeGate)
                {
                    if (_volumeWanted is not { } wanted)
                    {
                        _volumeBusy = false;
                        return;
                    }
                    (next, _volumeWanted) = (wanted, null);
                }
                try
                {
                    if ((await Ask(n => new { n, volume = next.Level })).Error is { } error) next.Failed(error);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Volume non impostato");
                }
            }
        });
    }

    private readonly object _volumeGate = new();
    private (int Level, Action<string> Failed)? _volumeWanted;
    private bool _volumeBusy;

    /// <summary>
    /// Dice ai programmi di supporto in che lingua sono i testi: i loro messaggi tornano all'editor, e il menu
    /// della loro icona va scritto nella stessa lingua. Lo si chiama a ogni cambio; chi si collega lo sente subito.
    /// </summary>
    public void TellLanguage()
    {
        foreach (var peer in _peers.Values) _ = Tell(peer, new { lang = Texts.Language });
    }

    /// <summary>Una riga che non aspetta risposta.</summary>
    private static async Task Tell(Peer peer, object message)
    {
        try
        {
            var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, Wire) + "\n");
            await peer.Writing.WaitAsync();
            try
            {
                await peer.Pipe.WriteAsync(line);
                await peer.Pipe.FlushAsync();
            }
            finally
            {
                peer.Writing.Release();
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { /* se n'è andato */ }
    }

    private async Task<Reply> Ask(Func<int, object> request, int seconds = 4)
    {
        if (Pick() is not { } peer) return new Reply(NoHelper);
        var n = Interlocked.Increment(ref _request);
        var done = new TaskCompletionSource<Reply>(TaskCreationOptions.RunContinuationsAsynchronously);
        peer.Pending[n] = done;
        try
        {
            var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request(n), Wire) + "\n");
            await peer.Writing.WaitAsync();
            try
            {
                await peer.Pipe.WriteAsync(line);
                await peer.Pipe.FlushAsync();
            }
            finally
            {
                peer.Writing.Release();
            }
            return await done.Task.WaitAsync(TimeSpan.FromSeconds(seconds));
        }
        catch (TimeoutException)
        {
            return new Reply(Texts.T("service.helper.timeout"));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            return new Reply(NoHelper);
        }
        finally
        {
            peer.Pending.TryRemove(n, out _);
        }
    }

    /// <summary>
    /// A chi tocca: al programma di supporto di chi è seduto davanti al PC. Con più utenti collegati (cambio rapido
    /// di utente) gli altri non devono ritrovarsi programmi aperti; da desktop remoto non c'è nessuno «davanti», e
    /// allora vale l'ultimo arrivato.
    /// </summary>
    private Peer? Pick()
    {
        var console = WTSGetActiveConsoleSessionId();
        Peer? best = null;
        foreach (var peer in _peers.Values)
        {
            if (best is null || (peer.Session == console, peer.Order).CompareTo((best.Session == console, best.Order)) > 0) best = peer;
        }
        return best;
    }

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                pipe = Create();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.LogWarning(ex, "Canale per il programma di supporto non creato: si riprova");
                try { await Task.Delay(5000, stopping); } catch (OperationCanceledException) { break; }
                continue;
            }

            try
            {
                await pipe.WaitForConnectionAsync(stopping);
            }
            catch (OperationCanceledException)
            {
                pipe.Dispose();
                break;
            }
            catch (IOException)
            {
                pipe.Dispose();
                continue;
            }
            _ = Serve(pipe, stopping);
        }
    }

    /// <summary>
    /// Un posto sul canale. Chi può cosa: il servizio e gli amministratori tutto; gli utenti che hanno fatto
    /// l'accesso a questo PC possono solo collegarsi e parlare, non aprire altri posti a nome del servizio.
    /// </summary>
    private NamedPipeServerStream Create()
    {
        var security = new PipeSecurity();
        using var me = WindowsIdentity.GetCurrent();
        security.AddAccessRule(new PipeAccessRule(me.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(_name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
    }

    private async Task Serve(NamedPipeServerStream pipe, CancellationToken stopping)
    {
        var id = Guid.NewGuid();
        var session = GetNamedPipeClientSessionId(pipe.SafePipeHandle, out var s) ? s : uint.MaxValue;
        var peer = new Peer(pipe, session, Interlocked.Increment(ref _order));
        _peers[id] = peer;
        _log.LogInformation("Programma di supporto collegato (sessione {Session})", session);
        _ = Tell(peer, new { lang = Texts.Language });
        try
        {
            // Dall'altra parte c'è un programma dell'utente: ci si aspetta solo «richiesta n: fatto / non fatto /
            // ecco l'immagine» e, senza numero, «ecco cosa sta suonando» o «ecco se audio e microfono sono muti, e
            // a che volume è l'audio», una per riga; una riga che non finisce mai chiude il collegamento.
            var lines = new Lines(pipe);
            while (await lines.Next(stopping) is { } line)
            {
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object) continue;
                    if (!root.TryGetProperty("n", out var n))
                    {
                        // Cosa suona, e se audio e microfono sono muti, lo dice solo il programma di supporto di chi è
                        // davanti al PC, lo stesso che riceve i comandi.
                        if (!ReferenceEquals(Pick(), peer)) continue;
                        if (root.TryGetProperty("cover", out var cover))
                        {
                            if (cover.ValueKind == JsonValueKind.String && cover.TryGetBytesFromBase64(out var image)) _player.AddCover(image);
                        }
                        else if (root.TryGetProperty("player", out var player))
                        {
                            _teller = peer;
                            _player.Set(player);
                        }
                        else if (root.TryGetProperty("states", out var states))
                        {
                            _teller = peer;
                            _states.Set(states, root.TryGetProperty("volume", out var volume) ? volume : default);
                        }
                        continue;
                    }
                    if (!n.TryGetInt32(out var number)) continue;
                    var error = root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
                    var png = root.TryGetProperty("png", out var p) && p.ValueKind == JsonValueKind.String && p.TryGetBytesFromBase64(out var bytes) ? bytes : null;
                    if (peer.Pending.TryRemove(number, out var done)) done.TrySetResult(new Reply(error, png));
                }
                catch (JsonException) { /* riga non valida: ignorata */ }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { }
        finally
        {
            _peers.TryRemove(id, out _);
            if (Interlocked.CompareExchange(ref _teller, null, peer) == peer)
            {
                _player.Clear();
                _states.Clear();
            }
            foreach (var done in peer.Pending.Values) done.TrySetResult(new Reply(NoHelper));
            pipe.Dispose();
            _log.LogInformation("Programma di supporto scollegato (sessione {Session})", session);
        }
    }

    /// <summary>Legge dal collegamento una riga alla volta, di lunghezza limitata.</summary>
    private sealed class Lines(Stream pipe)
    {
        private readonly byte[] _chunk = new byte[16 * 1024];
        private int _start, _end;

        /// <summary>La prossima riga (senza l'«a capo»); null a collegamento chiuso, o se la riga è troppo lunga.</summary>
        public async Task<byte[]?> Next(CancellationToken stopping)
        {
            var line = new MemoryStream();
            while (true)
            {
                if (_start == _end)
                {
                    _start = 0;
                    _end = await pipe.ReadAsync(_chunk, stopping);
                    if (_end == 0) return null;
                }
                var newline = Array.IndexOf(_chunk, (byte)'\n', _start, _end - _start);
                var take = (newline < 0 ? _end : newline) - _start;
                line.Write(_chunk, _start, take);
                _start += take + (newline < 0 ? 0 : 1);
                if (line.Length > MaxLine) return null;
                if (newline >= 0) return line.ToArray();
            }
        }
    }

    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientSessionId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint sessionId);
}
