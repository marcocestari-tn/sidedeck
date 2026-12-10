using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SideDeck.Service;

/// <summary>
/// I fotogrammi al secondo del gioco in esecuzione. Windows non ha una lettura pronta degli FPS: emette però un
/// evento per ogni fotogramma che un programma presenta (ETW), ed è da lì che li ricavano anche gli strumenti dei
/// produttori di schede video. Qui si apre una sessione di ascolto in tempo reale e si contano quegli eventi per
/// processo. Serve essere amministratore (il servizio lo è) o nel gruppo «Performance Log Users» di Windows; senza,
/// gli FPS restano semplicemente senza valore.
///
/// La sessione ha il nome di questa copia di SideDeck (la porta), così due copie sullo stesso PC non si chiudono
/// l'ascolto a vicenda. Se qualcuno la chiude da fuori viene riaperta da sola.
///
/// Si contano solo tre eventi: l'inizio di Present di DXGI (Direct3D 10/11/12) e di Direct3D 9 e, per i programmi
/// che non passano da lì (Vulkan, OpenGL), il Present che arriva al kernel grafico.
/// </summary>
public sealed class FpsMonitor : IDisposable
{
    /// <summary>Dopo quanti secondi si riprova ad aprire un ascolto caduto: ogni volta il doppio, fino al massimo.</summary>
    private const int RetrySeconds = 2, RetryMax = 60;

    // Identificativi dei fornitori di eventi (primo campo del GUID, basta a distinguerli) e degli eventi contati.
    private static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    private static readonly Guid DxgKrnl = new("802EC45A-1E99-4B83-9920-87C98277BA9D");
    private const int DxgiData1 = unchecked((int)0xCA11C036), D3D9Data1 = 0x783ACA0A, DxgKrnlData1 = unchecked((int)0x802EC45A);
    private const ushort DxgiPresentStart = 42, D3D9PresentStart = 1, DxgKrnlPresent = 184;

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

    private sealed class Proc
    {
        /// <summary>Istanti (contatore ad alta risoluzione) dei fotogrammi presentati: da DXGI/D3D9 e dal kernel grafico.</summary>
        public readonly List<long> Api = new(), Kernel = new();
        /// <summary>L'ultimo fotogramma già contato, per ciascuna delle due fonti (0 = nessuno).</summary>
        public long LastApi, LastKernel;
        public string? Name;
        /// <summary>Fotogrammi al secondo dell'ultimo tratto misurato, e da quanti giri non arriva niente.</summary>
        public double Fps;
        /// <summary>Il fotogramma più lento dell'ultimo tratto misurato: i millisecondi passati dal precedente.</summary>
        public double Worst;
        public int Quiet;
        public int Streak;
    }

    private readonly ILogger<FpsMonitor> _log;
    /// <summary>Nome della sessione di ascolto: uno per copia di SideDeck.</summary>
    private readonly string _name;
    private readonly object _gate = new();
    private readonly Dictionary<int, Proc> _procs = new();
    private readonly EventRecordCallback _callback;
    private readonly IntPtr _props;
    private Thread? _thread;
    private ulong _session;
    private volatile bool _running;
    /// <summary>L'ascolto è stato chiuso da fuori: va riaperto. Non vale per chi non l'ha mai potuto aprire.</summary>
    private volatile bool _lost;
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
    /// <summary>La sessione di ascolto è aperta: senza (Windows non l'ha concessa, o è caduta) gli FPS non hanno valore.</summary>
    public bool Listening => _running;
    /// <summary>Chi sta presentando fotogrammi adesso, e come è stato considerato: per capire da fuori cosa si sta seguendo.</summary>
    public IReadOnlyList<Presenter> Presenters { get; private set; } = Array.Empty<Presenter>();

    /// <summary>Eventi ricevuti da Windows nell'ultimo giro: devono essere poco più dei fotogrammi (il filtro lascia passare solo quelli).</summary>
    public int Events { get; private set; }
    private int _seen;

    public sealed record Presenter(int Pid, string? Name, int Fps, bool Ignored, bool Followed);

    public FpsMonitor(SideDeckSettings settings, ILogger<FpsMonitor> log)
    {
        _log = log;
        _name = $"SideDeckFps.{settings.Port}";
        _callback = OnEvent;
        _props = Marshal.AllocHGlobal(PropsSize);
    }

    // ---------- sessione di ascolto ----------

    public void Start()
    {
        try
        {
            // Una sessione rimasta da un arresto brusco va chiusa, altrimenti non se ne apre un'altra con lo stesso nome.
            ControlTraceW(0, _name, FreshProps(), ControlStop);

            var err = StartTraceW(out _session, _name, FreshProps());
            if (err != 0)
            {
                _log.LogInformation(err == 5
                    ? "FPS non disponibili: per ascoltare i fotogrammi serve essere amministratore o nel gruppo Performance Log Users"
                    : "FPS non disponibili: sessione di ascolto non aperta (errore {Err})", err);
                return;
            }

            Enable(Dxgi, 0x2, DxgiPresentStart);
            Enable(D3D9, 0x2, D3D9PresentStart);
            Enable(DxgKrnl, 0x8000000, DxgKrnlPresent);

            // Si riparte da zero: quello che si stava seguendo prima di una caduta non vale più.
            lock (_gate) _procs.Clear();
            _target = 0;
            _idle = 0;
            _lost = false;
            _running = true;
            _thread = new Thread(Listen) { IsBackground = true, Name = "fps-trace" };
            _thread.Start();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FPS non disponibili");
        }
    }

    /// <summary>Accende un fornitore di eventi chiedendo un solo evento: gli altri (sono molti di più) non partono nemmeno.</summary>
    private void Enable(Guid provider, ulong keyword, ushort eventId)
    {
        // EVENT_FILTER_EVENT_ID { FilterIn, Reserved, Count, Events[1] }, EVENT_FILTER_DESCRIPTOR { Ptr, Size, Type }
        // ed ENABLE_TRACE_PARAMETERS (versione 2), uno dopo l'altro nello stesso blocco di memoria.
        var mem = Marshal.AllocHGlobal(8 + 16 + 48);
        try
        {
            for (var i = 0; i < 72; i += 8) Marshal.WriteInt64(mem, i, 0);
            Marshal.WriteByte(mem, 0, 1);
            Marshal.WriteInt16(mem, 2, 1);
            Marshal.WriteInt16(mem, 4, (short)eventId);
            Marshal.WriteInt64(mem, 8, mem.ToInt64());
            Marshal.WriteInt32(mem, 16, 6);
            Marshal.WriteInt32(mem, 20, unchecked((int)0x80000200)); // EVENT_FILTER_TYPE_EVENT_ID
            Marshal.WriteInt32(mem, 24, 2);
            Marshal.WriteIntPtr(mem, 24 + 32, mem + 8);
            Marshal.WriteInt32(mem, 24 + 40, 1);

            var err = EnableTraceEx2(_session, provider, 1, 4, keyword, 0, 0, mem + 24);
            if (err != 0) _log.LogWarning("FPS: eventi {Provider} non attivati (errore {Err})", provider, err);
        }
        finally
        {
            Marshal.FreeHGlobal(mem);
        }
    }

    private void Listen()
    {
        // EVENT_TRACE_LOGFILEW: servono solo il nome della sessione, il modo e la funzione che riceve gli eventi.
        var logfile = Marshal.AllocHGlobal(448);
        var name = Marshal.StringToHGlobalUni(_name);
        var trace = InvalidHandle;
        try
        {
            for (var i = 0; i < 448; i += 8) Marshal.WriteInt64(logfile, i, 0);
            Marshal.WriteIntPtr(logfile, 8, name);
            // Tempo reale, eventi nel formato nuovo, istanti lasciati come contatore ad alta risoluzione.
            Marshal.WriteInt32(logfile, 28, 0x100 | 0x10000000 | 0x1000);
            Marshal.WriteIntPtr(logfile, 424, Marshal.GetFunctionPointerForDelegate(_callback));

            trace = OpenTraceW(logfile);
            if (trace == InvalidHandle)
            {
                _log.LogWarning("FPS: ascolto non avviato (errore {Err})", Marshal.GetLastWin32Error());
                return;
            }
            _log.LogInformation("FPS: ascolto dei fotogrammi avviato");
            _retry = RetrySeconds;
            // Resta qui finché la sessione non viene chiusa.
            var err = ProcessTrace(new[] { trace }, 1, IntPtr.Zero, IntPtr.Zero);
            if (_running) _log.LogWarning("FPS: ascolto interrotto (errore {Err}), lo riapro", err);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FPS: ascolto interrotto");
        }
        finally
        {
            // Finito senza che lo chiedesse Dispose: l'ha chiuso qualcun altro, e Tick lo riapre.
            _lost = _running;
            _running = false;
            if (trace != InvalidHandle) CloseTrace(trace);
            Marshal.FreeHGlobal(logfile);
            Marshal.FreeHGlobal(name);
        }
    }

    /// <summary>Chiamata da Windows per ogni evento, sul thread di ascolto: deve fare pochissimo.</summary>
    private void OnEvent(IntPtr record)
    {
        // EVENT_RECORD: intestazione (flag a 4, processo a 12, istante a 16, fornitore a 24, evento a 40), poi i dati.
        _seen++;
        var id = (ushort)Marshal.ReadInt16(record, 40);
        var provider = Marshal.ReadInt32(record, 24);
        bool api;
        if (provider == DxgiData1 && id == DxgiPresentStart)
        {
            // Un Present "di prova" (DXGI_PRESENT_TEST) non mostra niente: non è un fotogramma. I flag stanno dopo il
            // puntatore alla swap chain, largo 4 o 8 byte secondo il programma che ha scritto l'evento.
            var pointer = (Marshal.ReadInt16(record, 4) & 0x20) != 0 ? 4 : 8;
            var data = Marshal.ReadIntPtr(record, 96);
            if ((ushort)Marshal.ReadInt16(record, 86) >= pointer + 4 && (Marshal.ReadInt32(data, pointer) & 1) != 0) return;
            api = true;
        }
        else if (provider == D3D9Data1 && id == D3D9PresentStart) api = true;
        else if (provider == DxgKrnlData1 && id == DxgKrnlPresent) api = false;
        else return;

        var pid = Marshal.ReadInt32(record, 12);
        var at = Marshal.ReadInt64(record, 16);
        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p)) _procs[pid] = p = new Proc();
            (api ? p.Api : p.Kernel).Add(at);
        }
    }

    // ---------- un giro al secondo ----------

    /// <summary>
    /// Chiamato a ogni giro di lettura dei sensori: misura i fotogrammi arrivati dall'ultimo giro, sceglie il gioco
    /// e aggiorna i valori. Poi chiede a Windows di consegnare subito gli eventi raccolti fin qui.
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
        ControlTraceW(0, _name, FreshProps(), ControlFlush);
    }

    /// <summary>
    /// Fotogrammi al secondo del tratto appena arrivato: quanti sono, diviso il tempo che coprono (dall'ultimo già
    /// contato all'ultimo di questi). Windows consegna gli eventi a blocchi, a volte un secondo e mezzo insieme e
    /// poi niente: contando "quelli arrivati in questo giro" il numero ballerebbe; così resta quello vero.
    /// Null se non è arrivato niente di misurabile. <paramref name="worst"/>: il distacco più lungo tra un
    /// fotogramma e il precedente in questo tratto, in millisecondi.
    /// </summary>
    private static double? Rate(List<long> times, ref long last, out double worst)
    {
        worst = 0;
        if (times.Count == 0) return null;
        // Gli eventi arrivano quasi sempre in ordine di tempo; per i distacchi serve che lo siano tutti.
        times.Sort();
        long first = times[0], end = times[^1];
        var frames = times.Count;
        // Dopo una pausa (o al primo tratto) il tempo si conta dal primo fotogramma arrivato, che quindi non fa numero.
        var from = last;
        if (from == 0 || first - from > Stopwatch.Frequency) { from = first; frames--; }
        long before = from, gap = 0;
        foreach (var t in times)
        {
            if (t - before > gap) gap = t - before;
            before = t;
        }
        times.Clear();
        if (end > last) last = end;
        var seconds = (end - from) / (double)Stopwatch.Frequency;
        if (frames <= 0 || seconds <= 0.05) return null;
        worst = gap * 1000.0 / Stopwatch.Frequency;
        return frames / seconds;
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
                // Chi passa da DXGI o Direct3D 9 si conta lì: il Present del kernel sarebbe lo stesso fotogramma due volte.
                var rate = Rate(p.Api, ref p.LastApi, out var slowest);
                if (rate is null && p.LastApi == 0) rate = Rate(p.Kernel, ref p.LastKernel, out slowest);
                else p.Kernel.Clear();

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

    /// <summary>Il nome del programma si chiede una volta sola (se il processo si è appena chiuso resta sconosciuto: non è un gioco).</summary>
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
        if (_running)
        {
            _running = false;
            ControlTraceW(0, _name, FreshProps(), ControlStop);
            _thread?.Join(TimeSpan.FromSeconds(3));
        }
        Marshal.FreeHGlobal(_props);
    }

    // ---------- Windows ----------

    private const uint ControlStop = 1, ControlFlush = 3;
    private const ulong InvalidHandle = ulong.MaxValue;
    /// <summary>EVENT_TRACE_PROPERTIES (120 byte) seguita dallo spazio per il nome della sessione.</summary>
    private const int PropsSize = 120 + 2 * 256;

    /// <summary>Le proprietà di una sessione in tempo reale, da riscrivere prima di ogni chiamata: Windows le sovrascrive.</summary>
    private IntPtr FreshProps()
    {
        for (var i = 0; i < PropsSize; i += 8) Marshal.WriteInt64(_props, i, 0);
        Marshal.WriteInt32(_props, 0, PropsSize);   // Wnode.BufferSize
        Marshal.WriteInt32(_props, 40, 1);          // Wnode.ClientContext: istanti dal contatore ad alta risoluzione
        Marshal.WriteInt32(_props, 44, 0x20000);    // Wnode.Flags: WNODE_FLAG_TRACED_GUID
        Marshal.WriteInt32(_props, 64, 0x100);      // LogFileMode: EVENT_TRACE_REAL_TIME_MODE
        Marshal.WriteInt32(_props, 68, 1);          // FlushTimer: al più tardi ogni secondo
        Marshal.WriteInt32(_props, 116, 120);       // LoggerNameOffset
        return _props;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void EventRecordCallback(IntPtr record);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int StartTraceW(out ulong handle, string name, IntPtr properties);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int ControlTraceW(ulong handle, string name, IntPtr properties, uint code);

    [DllImport("advapi32.dll")]
    private static extern int EnableTraceEx2(ulong handle, in Guid provider, uint code, byte level, ulong matchAny, ulong matchAll, uint timeout, IntPtr parameters);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ulong OpenTraceW(IntPtr logfile);

    [DllImport("advapi32.dll")]
    private static extern int ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);

    [DllImport("advapi32.dll")]
    private static extern int CloseTrace(ulong handle);
}
