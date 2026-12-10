using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace SideDeck.Service;

/// <summary>
/// I fotogrammi al secondo del gioco in esecuzione. Windows non ha una lettura pronta degli FPS: emette però un
/// evento per ogni fotogramma che un programma presenta. Leggerli e rimetterli insieme è il mestiere di PresentMon
/// (di Intel, licenza MIT): lo strumento da cui prendono gli FPS anche i programmi dei produttori di schede video.
/// Qui non si ascoltano gli eventi a mano: si avvia <c>presentmon\PresentMon.exe</c>, che sta accanto al servizio, e
/// si leggono le righe che scrive, una per fotogramma, con il tempo passato dal fotogramma precedente già calcolato.
///
/// Serve essere amministratore (il servizio lo è) o nel gruppo «Performance Log Users» di Windows; senza, o senza
/// il programma, gli FPS restano semplicemente senza valore.
///
/// L'ascolto ha il nome di questa copia di SideDeck (la porta), così due copie sullo stesso PC non se lo chiudono
/// a vicenda e non si tocca quello di chi usa PresentMon per conto suo. Se viene chiuso da fuori si riapre da solo.
/// </summary>
public sealed class FpsMonitor : IDisposable
{
    /// <summary>Dopo quanti secondi si riprova ad aprire un ascolto caduto: ogni volta il doppio, fino al massimo.</summary>
    private const int RetrySeconds = 2, RetryMax = 60;

    /// <summary>
    /// Programmi che presentano fotogrammi di continuo ma non sono giochi: il desktop, i browser, le applicazioni
    /// fatte con un browser dentro, i lettori video. Il servizio non vede quale finestra è in primo piano (gira in
    /// un'altra sessione di Windows), quindi il gioco si riconosce così: il programma, fuori da questo elenco, che
    /// presenta più fotogrammi.
    /// </summary>
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "explorer", "searchhost", "startmenuexperiencehost", "shellexperiencehost", "textinputhost",
        "applicationframehost", "systemsettings", "widgets", "lockapp", "taskmgr", "notepad", "windowsterminal",
        "chrome", "msedge", "msedgewebview2", "firefox", "brave", "opera", "vivaldi",
        "claude", "code", "devenv", "rider64", "discord", "slack", "ms-teams", "teams", "spotify", "whatsapp", "telegram",
        "steam", "steamwebhelper", "epicgameslauncher", "galaxyclient", "battle.net", "eadesktop", "upc",
        "nvidia overlay", "nvidia app", "nvcontainer", "obs64", "vlc", "mpc-hc64", "mpc-be64", "mpv", "microsoft.media.player",
        "photos", "sidedeck.service",
    };

    /// <summary>Un programma è un candidato quando presenta almeno questi fotogrammi al secondo, per qualche secondo di fila.</summary>
    private const int CandidateFps = 15, CandidateSeconds = 3;
    /// <summary>Il gioco seguito viene lasciato dopo questi secondi senza fotogrammi (chiuso, o ridotto a icona).</summary>
    private const int ReleaseSeconds = 6;
    /// <summary>Minimo, medio e massimo guardano gli ultimi minuti del gioco seguito, come i grafici della dashboard.</summary>
    private const int StatsSeconds = 300;
    /// <summary>Oltre questo distacco dal fotogramma precedente non è un fotogramma lento: il programma era fermo.</summary>
    private const double PauseMs = 1000;
    /// <summary>Si misura quando i fotogrammi arrivati coprono almeno questo tempo: con meno il numero non vuol dire niente.</summary>
    private const double EnoughMs = 50;

    /// <summary>
    /// Una superficie su cui un programma presenta (per PresentMon, una «swap chain»): i fotogrammi arrivati
    /// dall'ultima misura, il tempo che coprono e il più lento.
    /// </summary>
    private sealed class Surface
    {
        public int Frames;
        public double Ms, Worst;
        public int Quiet;
    }

    private sealed class Proc
    {
        /// <summary>Un programma può presentare su più superfici (il gioco e una sua finestra accanto): conta la più svelta.</summary>
        public readonly Dictionary<string, Surface> Surfaces = new();
        public string? Name;
        /// <summary>Fotogrammi al secondo dell'ultimo tratto misurato, e da quanti giri non arriva niente.</summary>
        public double Fps;
        /// <summary>Il fotogramma più lento dell'ultimo tratto misurato: i millisecondi passati dal precedente.</summary>
        public double Worst;
        public int Quiet;
        public int Streak;
    }

    private readonly ILogger<FpsMonitor> _log;
    /// <summary>Nome dell'ascolto: uno per copia di SideDeck.</summary>
    private readonly string _name;
    /// <summary>PresentMon sta in una cartella sua accanto al servizio: si avvia solo da lì, con il percorso intero.</summary>
    private readonly string _exe = Path.Combine(AppContext.BaseDirectory, "presentmon", "PresentMon.exe");
    private readonly object _gate = new();
    private readonly Dictionary<int, Proc> _procs = new();
    private Thread? _thread;
    private volatile bool _running;
    /// <summary>L'ascolto è caduto dopo aver funzionato: va riaperto. Non vale per chi non l'ha mai potuto aprire.</summary>
    private volatile bool _lost;
    private volatile bool _worked;
    private volatile int _retry = RetrySeconds;
    private int _waited;

    private int _target;
    private int _idle;
    private readonly float[] _recent = new float[StatsSeconds];
    private int _recentPos, _recentCount;

    /// <summary>Fotogrammi al secondo del gioco seguito, e minimo, medio e massimo dei suoi ultimi minuti. Null senza gioco.</summary>
    public float? Now { get; private set; }
    public float? Min { get; private set; }
    public float? Avg { get; private set; }
    public float? Max { get; private set; }
    /// <summary>
    /// Millisecondi per fotogramma del gioco seguito: quello medio dell'ultimo tratto (è l'altra faccia degli FPS)
    /// e il più lento, cioè lo scatto che una media non fa vedere. Null senza gioco o a gioco fermo.
    /// </summary>
    public float? FrameTime { get; private set; }
    public float? FrameWorst { get; private set; }
    /// <summary>Nome del programma seguito (senza ".exe"), o null.</summary>
    public string? Game { get; private set; }
    /// <summary>L'ascolto è aperto: senza (manca PresentMon, Windows non l'ha concesso, o è caduto) gli FPS non hanno valore.</summary>
    public bool Listening => _running;
    /// <summary>Chi sta presentando fotogrammi adesso, e come è stato considerato: per capire da fuori cosa si sta seguendo.</summary>
    public IReadOnlyList<Presenter> Presenters { get; private set; } = Array.Empty<Presenter>();

    /// <summary>Righe ricevute da PresentMon nell'ultimo giro: una per fotogramma presentato, di qualunque programma.</summary>
    public int Events { get; private set; }
    private int _seen;

    public sealed record Presenter(int Pid, string? Name, int Fps, bool Ignored, bool Followed);

    public FpsMonitor(SideDeckSettings settings, ILogger<FpsMonitor> log)
    {
        _log = log;
        _name = $"SideDeckFps.{settings.Port}";
    }

    // ---------- PresentMon ----------

    /// <summary>
    /// Le opzioni sono fisse. Righe su un canale invece che in un file; un ascolto col nome di questa copia, chiudendo
    /// quello rimasto da un arresto brusco; niente misure sul lavoro della scheda video né sui tasti e sul mouse,
    /// che qui non si mostrano e costano. Resta acceso il percorso fino allo schermo: è quello che fa vedere anche
    /// i giochi Vulkan e OpenGL, che non passano da Direct3D.
    /// </summary>
    private string[] Options => new[]
    {
        "--output_stdout", "--no_console_stats", "--session_name", _name, "--stop_existing_session",
        "--no_track_gpu", "--no_track_input",
    };

    public void Start()
    {
        if (!File.Exists(_exe))
        {
            _log.LogInformation("FPS non disponibili: manca PresentMon ({Path})", _exe);
            return;
        }
        try
        {
            var child = Launch(Options);
            // Se il servizio viene chiuso di colpo PresentMon deve chiudersi con lui, non restare acceso da solo.
            KillWithService(child);

            // Si riparte da zero: quello che si stava seguendo prima di una caduta non vale più.
            lock (_gate) _procs.Clear();
            _target = 0;
            _idle = 0;
            _lost = false;
            _running = true;
            _thread = new Thread(() => Read(child)) { IsBackground = true, Name = "fps-presentmon" };
            _thread.Start();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FPS non disponibili");
        }
    }

    private Process Launch(string[] options)
    {
        var info = new ProcessStartInfo(_exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(_exe)!,
        };
        foreach (var option in options) info.ArgumentList.Add(option);
        return Process.Start(info) ?? throw new InvalidOperationException("PresentMon non è partito");
    }

    /// <summary>Sul thread di lettura: la prima riga dice quali colonne ci sono, le altre sono un fotogramma ciascuna.</summary>
    private void Read(Process child)
    {
        var header = false;
        // Quello che PresentMon dice a parole (avvisi, il motivo di un rifiuto) si tiene per il registro.
        var said = new StringBuilder();
        child.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is { Length: > 0 } line && said.Length < 600) lock (said) said.Append(line.Trim()).Append(' ');
        };
        try
        {
            child.BeginErrorReadLine();
            // Il lettore riconosce da sé se il testo arriva a 8 o a 16 bit.
            using var reader = new StreamReader(child.StandardOutput.BaseStream, Encoding.UTF8, true);
            int app = -1, pid = -1, surface = -1, between = -1, columns = 0;
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0) continue;
                var cells = line.Split(',');
                if (!header)
                {
                    // Le colonne si cercano per nome: la loro posizione cambia con le opzioni e con la versione.
                    app = Array.IndexOf(cells, "Application");
                    pid = Array.IndexOf(cells, "ProcessID");
                    surface = Array.IndexOf(cells, "SwapChainAddress");
                    between = Array.IndexOf(cells, "MsBetweenPresents");
                    if (app < 0 || pid < 0 || surface < 0 || between < 0)
                    {
                        _log.LogWarning("FPS non disponibili: PresentMon scrive colonne che non conosco ({Header})", line.Length > 200 ? line[..200] : line);
                        return;
                    }
                    columns = cells.Length;
                    header = true;
                    _worked = true;
                    _retry = RetrySeconds;
                    _log.LogInformation("FPS: ascolto dei fotogrammi avviato (PresentMon)");
                    continue;
                }
                // Una riga con un numero diverso di celle (un nome di programma con la virgola) non si interpreta.
                if (cells.Length != columns || !int.TryParse(cells[pid], NumberStyles.None, CultureInfo.InvariantCulture, out var id)) continue;
                Frame(id, cells[app], cells[surface], cells[between]);
            }
        }
        catch (Exception ex)
        {
            if (_running) _log.LogWarning(ex, "FPS: ascolto interrotto");
        }
        finally
        {
            try
            {
                if (!child.WaitForExit(2000)) child.Kill();
            }
            catch
            {
                // Già chiuso.
            }
            if (_running)
            {
                string why;
                lock (said) why = said.ToString().Trim();
                // Chiuso senza che lo chiedesse Dispose. Se aveva funzionato l'ha chiuso qualcun altro, e Tick lo
                // riapre; se non ha mai scritto niente non può (permessi), e riprovare non serve.
                if (header) _log.LogWarning("FPS: ascolto interrotto, lo riapro. {Why}", why);
                else if (_worked) _log.LogWarning("FPS: ascolto non riaperto, riprovo. {Why}", why);
                else _log.LogInformation("FPS non disponibili: PresentMon non ha aperto l'ascolto (serve essere amministratore o nel gruppo Performance Log Users). {Why}", why);
                _lost = _worked;
            }
            _running = false;
            child.Dispose();
        }
    }

    /// <summary>Un fotogramma presentato: lo conta, col tempo passato dal precedente sulla stessa superficie.</summary>
    private void Frame(int pid, string app, string surface, string between)
    {
        _seen++;
        // I numeri sono scritti col punto, qualunque sia la lingua di Windows. «NA»: il primo fotogramma di una superficie.
        var timed = double.TryParse(between, NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) && ms > 0 && ms <= PauseMs;
        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p)) _procs[pid] = p = new Proc();
            // Il nome lo dice PresentMon, quando lo sa (di un programma di un altro utente, senza permessi, no).
            if (p.Name is null && app.Length > 0 && app[0] != '<') p.Name = Path.GetFileNameWithoutExtension(app);
            if (!p.Surfaces.TryGetValue(surface, out var s))
            {
                // Un programma che ne apre senza fine non deve far crescere la memoria.
                if (p.Surfaces.Count >= 16) return;
                p.Surfaces[surface] = s = new Surface();
            }
            if (!timed) return;
            s.Frames++;
            s.Ms += ms;
            if (ms > s.Worst) s.Worst = ms;
        }
    }

    // ---------- un giro al secondo ----------

    /// <summary>
    /// Chiamato a ogni giro di lettura dei sensori: misura i fotogrammi arrivati dall'ultimo giro, sceglie il gioco
    /// e aggiorna i valori.
    /// </summary>
    public void Tick()
    {
        if (!_running)
        {
            Clear();
            Presenters = Array.Empty<Presenter>();
            Events = 0;
            if (_lost && ++_waited >= _retry)
            {
                _waited = 0;
                _retry = Math.Min(_retry * 2, RetryMax);
                Start();
            }
            return;
        }
        Events = Interlocked.Exchange(ref _seen, 0);
        Follow();
    }

    /// <summary>
    /// Fotogrammi al secondo del tratto appena arrivato: quanti sono, diviso il tempo che coprono, che è la somma
    /// dei distacchi scritti da PresentMon. Le righe arrivano a blocchi, a volte un secondo e mezzo insieme e poi
    /// niente: contando "quelle arrivate in questo giro" il numero ballerebbe; così resta quello vero. Di più
    /// superfici vale la più svelta. Null se non è arrivato niente di misurabile. <paramref name="worst"/>: il
    /// distacco più lungo tra un fotogramma e il precedente in questo tratto, in millisecondi.
    /// </summary>
    private static double? Rate(Proc p, out double worst)
    {
        worst = 0;
        double? best = null;
        List<string>? gone = null;
        foreach (var (key, s) in p.Surfaces)
        {
            // Troppo poco per misurare: i fotogrammi restano da parte per il prossimo giro.
            if (s.Ms < EnoughMs)
            {
                if (++s.Quiet >= ReleaseSeconds) (gone ??= new()).Add(key);
                continue;
            }
            var fps = s.Frames * 1000 / s.Ms;
            if (best is null || fps > best) { best = fps; worst = s.Worst; }
            s.Frames = 0;
            s.Ms = s.Worst = 0;
            s.Quiet = 0;
        }
        if (gone is not null) foreach (var key in gone) p.Surfaces.Remove(key);
        return best;
    }

    private void Follow()
    {
        // Candidati: programmi che non sono nell'elenco dei "non giochi" e presentano fotogrammi con continuità.
        var best = 0;
        var bestFps = 0.0;
        var now = 0.0;
        var worst = 0.0;
        List<int>? quiet = null;
        var presenters = new List<Presenter>();
        lock (_gate)
        {
            foreach (var (pid, p) in _procs)
            {
                var rate = Rate(p, out var slowest);
                if (rate is { } r) { p.Fps = r; p.Worst = slowest; p.Quiet = 0; }
                // Un giro senza consegne capita anche a chi sta presentando; dal secondo in poi è fermo davvero.
                else if (++p.Quiet >= 2) p.Fps = p.Worst = 0;

                var fps = p.Fps;
                var game = fps >= 1 && IsGame(pid, p);
                if (fps >= 1) presenters.Add(new Presenter(pid, p.Name, (int)Math.Round(fps), !game, false));
                if (fps < CandidateFps || !game) p.Streak = 0;
                else if (++p.Streak >= CandidateSeconds && fps > bestFps) { best = pid; bestFps = fps; }
                if (pid == _target) { now = fps; worst = p.Worst; }
                // Chi non presenta più niente esce dall'elenco: i numeri di processo vengono riusati.
                else if (p.Quiet >= ReleaseSeconds) (quiet ??= new()).Add(pid);
            }
            if (quiet is not null) foreach (var pid in quiet) _procs.Remove(pid);
        }
        _idle = now >= 1 ? 0 : _idle + 1;

        // Si resta sul gioco seguito finché presenta fotogrammi; lo si lascia se si chiude o resta fermo a lungo.
        if (_target != 0 && _idle >= ReleaseSeconds) Release();
        if (_target == 0 && best != 0)
        {
            _target = best;
            lock (_gate)
            {
                Game = _procs.TryGetValue(best, out var p) ? p.Name : null;
                worst = p?.Worst ?? 0;
            }
            _recentPos = _recentCount = 0;
            _idle = 0;
            now = bestFps;
            _log.LogInformation("FPS: seguo {Game}", Game);
        }
        Presenters = presenters.Select(p => p with { Followed = p.Pid == _target }).OrderByDescending(p => p.Fps).ToList();
        if (_target == 0) { Clear(); return; }

        Now = (float)now;
        FrameTime = now >= 1 ? (float)(1000 / now) : null;
        FrameWorst = now >= 1 && worst > 0 ? (float)worst : null;
        // I secondi senza fotogrammi (gioco in pausa dietro un'altra finestra) non entrano in minimo e media.
        if (now >= 1)
        {
            _recent[_recentPos] = (float)now;
            _recentPos = (_recentPos + 1) % StatsSeconds;
            if (_recentCount < StatsSeconds) _recentCount++;
        }
        if (_recentCount == 0) { Min = Avg = Max = null; return; }
        float min = float.MaxValue, max = 0, sum = 0;
        for (var i = 0; i < _recentCount; i++)
        {
            var v = _recent[i];
            if (v < min) min = v;
            if (v > max) max = v;
            sum += v;
        }
        Min = min;
        Max = max;
        Avg = sum / _recentCount;
    }

    private void Release()
    {
        _log.LogInformation("FPS: {Game} non presenta più fotogrammi", Game);
        lock (_gate) _procs.Remove(_target);
        _target = 0;
        Clear();
    }

    private void Clear()
    {
        Now = Min = Avg = Max = FrameTime = FrameWorst = null;
        Game = null;
    }

    /// <summary>
    /// Il nome di solito lo ha già detto PresentMon; altrimenti si chiede a Windows, una volta sola (se il processo
    /// si è appena chiuso resta sconosciuto: non è un gioco).
    /// </summary>
    private static bool IsGame(int pid, Proc p)
    {
        if (p.Name is null)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                p.Name = process.ProcessName;
            }
            catch
            {
                return false;
            }
        }
        return !NotGames.Contains(p.Name);
    }

    public void Dispose()
    {
        _lost = false;
        if (!_running) return;
        _running = false;
        try
        {
            // Si chiede a PresentMon stesso di chiudere l'ascolto di questa copia: quello in corso finisce da sé,
            // e a Windows non resta un ascolto aperto senza nessuno che lo legga.
            using var stop = Launch(new[] { "--session_name", _name, "--terminate_existing_session" });
            stop.StandardOutput.ReadToEndAsync();
            stop.StandardError.ReadToEndAsync();
            if (!stop.WaitForExit(3000)) stop.Kill();
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "FPS: ascolto non chiuso");
        }
        // Il thread di lettura aspetta la fine di PresentMon e, se non arriva, lo chiude.
        _thread?.Join(TimeSpan.FromSeconds(4));
    }

    // ---------- Windows ----------

    private static readonly object JobGate = new();
    private static IntPtr _job;

    /// <summary>
    /// Lega la vita di PresentMon a quella del servizio: Windows lo chiude quando il servizio finisce, anche se
    /// finisce di colpo (l'installer lo fa). Altrimenti resterebbe acceso da solo, tenendo occupato il suo file.
    /// </summary>
    private void KillWithService(Process child)
    {
        try
        {
            lock (JobGate)
            {
                if (_job == IntPtr.Zero)
                {
                    var job = CreateJobObjectW(IntPtr.Zero, null);
                    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION (144 byte): conta solo LimitFlags, a 16.
                    var info = Marshal.AllocHGlobal(144);
                    try
                    {
                        for (var i = 0; i < 144; i += 8) Marshal.WriteInt64(info, i, 0);
                        Marshal.WriteInt32(info, 16, 0x2000); // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                        if (job == IntPtr.Zero || !SetInformationJobObject(job, 9, info, 144)) throw new InvalidOperationException($"errore {Marshal.GetLastWin32Error()}");
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(info);
                    }
                    // Resta aperto finché vive il servizio: è la sua chiusura a chiudere PresentMon.
                    _job = job;
                }
            }
            if (!AssignProcessToJobObject(_job, child.Handle)) throw new InvalidOperationException($"errore {Marshal.GetLastWin32Error()}");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FPS: PresentMon non è legato alla vita del servizio");
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObjectW(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
}
