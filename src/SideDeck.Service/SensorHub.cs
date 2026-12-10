using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text.Json;
using System.Threading.Channels;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace SideDeck.Service;

public sealed class SideDeckSettings
{
    public int Port { get; set; } = 8750;
    public int IntervalMs { get; set; } = 1000;
    /// <summary>Dischi e moduli RAM vengono letti una volta ogni N giri.</summary>
    public int SlowEvery { get; set; } = 5;
    /// <summary>Quanti minuti di storico restano in memoria per ogni sensore: è il massimo che un grafico può mostrare.</summary>
    public int HistoryMinutes { get; set; } = 60;
    /// <summary>La cadenza vera di lettura: sotto i 250 ms non si scende.</summary>
    public int Interval => Math.Max(250, IntervalMs);
    /// <summary>Campioni di storico per sensore: i minuti da tenere, alla cadenza di lettura.</summary>
    public int HistoryLength => Math.Max(2, (int)Math.Ceiling(Math.Clamp(HistoryMinutes, 1, 24 * 60) * 60000.0 / Interval));
    public string? DataDir { get; set; }
}

/// <summary>Un sensore del catalogo. Il tipo di componente serve solo alle ricette, qui sul PC: alle pagine non arriva.</summary>
public sealed record SensorDto(
    string Id, string Name, string Hw,
    [property: System.Text.Json.Serialization.JsonIgnore] string HwType,
    string Type);

/// <summary>Cosa dichiara di sé una pagina collegata: una dashboard (con le misure del suo schermo) o l'editor.</summary>
public sealed record DeviceInfo(string Role, int W, int H, double Dpr, string Kind);

/// <summary>Una dashboard collegata adesso: di chi è (questo PC o un dispositivo) e quanto è grande il suo schermo.</summary>
public sealed record Display(string Owner, int W, int H, double Dpr, string Kind);

/// <summary>
/// Legge i sensori su un thread dedicato a cadenza fissa, tiene catalogo, ultimo
/// campione e storico, e distribuisce i messaggi ai client WebSocket collegati.
/// </summary>
public sealed class SensorHub : IHostedService, IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed class Entry
    {
        public required SensorDto Dto { get; set; }
        /// <summary>Per i sensori calcolati qui: le chiavi (nei file di lingua) del nome e del componente.</summary>
        public (string Name, string Hw)? Keys { get; init; }
        public ISensor? Sensor { get; init; }
        public Func<float?>? Compute { get; init; }
        /// <summary>Sensore che senza driver restituisce un valore falso (es. 0 W) invece di niente.</summary>
        public bool NeedsDriver { get; init; }
    }

    private readonly SideDeckSettings _settings;
    private readonly DashboardStore _dashboards;
    private readonly FpsMonitor _fps;
    private readonly PlayerHub _player;
    private readonly StateHub _states;
    private readonly ILogger<SensorHub> _log;
    private readonly ConcurrentDictionary<Guid, DeviceInfo> _devices = new();
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<Guid, Channel<byte[]>> _clients = new();
    /// <summary>Di chi è la dashboard che ogni pagina collegata mostra: questo PC oppure un dispositivo abbinato.</summary>
    private readonly ConcurrentDictionary<Guid, string> _owners = new();
    private readonly CancellationTokenSource _cts = new();
    private Thread? _thread;
    private Computer? _computer;

    private string _state = "starting";
    private string? _error;
    private List<Entry> _entries = new();
    private float?[] _values = Array.Empty<float?>();
    private float[][] _history = Array.Empty<float[]>();
    private int _histPos;
    private int _histCount;
    private IHardware? _primaryNic;
    private string? _primaryNicName;

    public bool Elevated { get; }
    /// <summary>Driver PawnIO utilizzabile: all'inizio "installato", dopo l'apertura dei sensori "caricato".</summary>
    public bool PawnIo => _pawnIo;
    private volatile bool _pawnIo;
    public bool FullSensors => Elevated && PawnIo;
    public int ClientCount => _clients.Count;
    public string State { get { lock (_gate) return _state; } }

    public SensorHub(SideDeckSettings settings, DashboardStore dashboards, FpsMonitor fps, PlayerHub player, StateHub states, ILogger<SensorHub> log)
    {
        _settings = settings;
        _dashboards = dashboards;
        _fps = fps;
        _player = player;
        _states = states;
        _log = log;
        // Cosa sta suonando il riproduttore: arriva alle pagine appena cambia.
        _player.Changed += () => Broadcast(JsonSerializer.SerializeToUtf8Bytes(new { type = "player", player = _player.Now }, Json));
        // Lo stesso per gli stati che i tasti seguono (audio muto, microfono muto) e per il volume.
        _states.Changed += () => Broadcast(JsonSerializer.SerializeToUtf8Bytes(new { type = "states", states = _states.Now, volume = _states.Volume }, Json));
        // Ogni cambio di una dashboard arriva subito alle pagine che la mostrano, e solo a quelle.
        _dashboards.Changed += (owner, by) =>
        {
            foreach (var (id, mine) in _owners)
            {
                if (owner is not null && owner != mine) continue;
                if (_clients.TryGetValue(id, out var ch))
                    ch.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "layout", layout = _dashboards.ForDisplay(mine) }, Json));
            }
            // Agli editor aperti (sono pagine di questo PC): quale dashboard è cambiata e quale editor l'ha cambiata.
            // Chi non l'ha cambiata lui la riprende dal servizio, così non lavora su una copia vecchia.
            var note = JsonSerializer.SerializeToUtf8Bytes(new { type = "dashboard", owner, by }, Json);
            foreach (var (id, device) in _devices)
            {
                if (device.Role != "editor" || !_owners.TryGetValue(id, out var mine) || mine != DashboardStore.Local) continue;
                if (_clients.TryGetValue(id, out var ch)) ch.Writer.TryWrite(note);
            }
        };
        using var identity = WindowsIdentity.GetCurrent();
        Elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        _pawnIo = PawnIoInstalled();
    }

    /// <summary>
    /// PawnIO conta come presente solo se c'è il driver e anche la sua voce tra le applicazioni installate:
    /// la libreria dei sensori lo usa solo se trova quella voce. Una disinstallazione rimasta a metà (driver
    /// ancora caricato, voce sparita) lascia i sensori limitati, e lo stato non deve dire "completi".
    /// </summary>
    private static bool PawnIoInstalled()
    {
        using var driver = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
        if (driver is null) return false;
        const string app = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = root.OpenSubKey(app);
            if (key is not null) return true;
        }
        return false;
    }

    // ---------- ciclo di vita ----------

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "sensor-sampler" };
        _thread.Start();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _cts.Cancel();
        _thread?.Join(TimeSpan.FromSeconds(5));
        foreach (var ch in _clients.Values) ch.Writer.TryComplete();
        return Task.CompletedTask;
    }

    public void Dispose() => _cts.Dispose();

    /// <summary>
    /// Il driver PawnIO è ad avvio manuale: dopo un riavvio del PC nessuno lo carica da solo.
    /// Se è fermo lo avvia il servizio (serve essere amministratore); senza driver restano i sensori di base.
    /// </summary>
    private bool EnsureDriverRunning()
    {
        try
        {
            using var driver = new ServiceController("PawnIO");
            if (driver.Status != ServiceControllerStatus.Running)
            {
                if (!Elevated) return false;
                _log.LogInformation("Driver PawnIO fermo: avvio");
                driver.Start();
                driver.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
            }
            return driver.Status == ServiceControllerStatus.Running;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Driver PawnIO non avviabile: sensori limitati");
            return false;
        }
    }

    private void Run()
    {
        var ct = _cts.Token;
        try
        {
            if (_pawnIo) _pawnIo = EnsureDriverRunning();
            _log.LogInformation("Apertura sensori (amministratore={Elevated}, PawnIO={PawnIo})", Elevated, PawnIo);
            var sw0 = Stopwatch.StartNew();
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true,
                IsControllerEnabled = true,
                IsNetworkEnabled = true,
                IsStorageEnabled = true,
                IsPsuEnabled = true,
            };
            _computer.Open();
            foreach (var hw in _computer.Hardware) UpdateRecursive(hw, includeSlow: true);
            PickPrimaryNic();
            _fps.Start();
            BuildCatalog();
            // Con il catalogo pronto le ricette (layout predefinito, widget di esempio) si possono preparare per questo PC.
            _dashboards.SetCatalog(_entries.Select(e => e.Dto).ToList());
            lock (_gate) _state = "running";
            _log.LogInformation("Sensori pronti: {Count} in {Ms} ms", _entries.Count, sw0.ElapsedMilliseconds);
            BroadcastHello();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura sensori fallita");
            lock (_gate) { _state = "error"; _error = ex.Message; }
            BroadcastHello();
            return;
        }

        // Cadenza fissa: il giro N parte a N * intervallo dall'inizio, non "intervallo dopo la fine del precedente".
        var interval = _settings.Interval;
        var slowEvery = Math.Max(1, _settings.SlowEvery);
        var sw = Stopwatch.StartNew();
        long tick = 0;
        while (!ct.IsCancellationRequested)
        {
            tick++;
            var wait = tick * interval - sw.ElapsedMilliseconds;
            if (wait > 0)
            {
                if (ct.WaitHandle.WaitOne((int)wait)) break;
            }
            else
            {
                // Giro in ritardo: salta quelli persi invece di accumularli.
                tick = sw.ElapsedMilliseconds / interval;
            }

            try
            {
                var slow = tick % slowEvery == 0;
                foreach (var hw in _computer.Hardware) UpdateRecursive(hw, slow);
                if (tick % 30 == 0) PickPrimaryNic();
                _fps.Tick();
                Sample();
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Giro di lettura fallito");
            }
        }

        try { _computer.Close(); } catch (Exception ex) { _log.LogWarning(ex, "Chiusura sensori"); }
    }

    private static bool IsSlow(IHardware hw) =>
        hw.HardwareType == HardwareType.Storage ||
        hw.Identifier.ToString().StartsWith("/memory/dimm", StringComparison.OrdinalIgnoreCase);

    private static void UpdateRecursive(IHardware hw, bool includeSlow)
    {
        if (!includeSlow && IsSlow(hw)) return;
        try { hw.Update(); } catch { /* un hardware che fallisce non ferma gli altri */ }
        foreach (var sub in hw.SubHardware) UpdateRecursive(sub, includeSlow);
    }

    // ---------- catalogo ----------

    /// <summary>
    /// La lingua è cambiata: i sensori calcolati qui prendono il nome nuovo, e le ricette (layout predefinito, widget
    /// di esempio) si rifanno con i testi nuovi. Le pagine si ricaricano da sole e li ritrovano.
    /// </summary>
    public void Relabel()
    {
        List<Entry> entries;
        lock (_gate)
        {
            if (_state != "running") return;
            entries = _entries;
        }
        foreach (var e in entries)
            if (e.Keys is { } keys) e.Dto = e.Dto with { Name = Texts.T(keys.Name), Hw = Texts.T(keys.Hw) };
        _dashboards.SetCatalog(entries.Select(e => e.Dto).ToList());
    }

    private void BuildCatalog()
    {
        var entries = new List<Entry>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);

        void Walk(IHardware hw)
        {
            foreach (var s in hw.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
            {
                // La libreria può dare lo stesso identificativo a due sensori diversi
                // (es. "GPU Bus" e "GPU Memory"). Il secondo prende un suffisso ricavato dal
                // suo nome, non dall'ordine di lettura: i layout salvati puntano a questi identificativi.
                var id = s.Identifier.ToString();
                if (seen.ContainsKey(id))
                {
                    var slug = new string(s.Name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
                    id = $"{id}~{slug}";
                    for (var k = 2; seen.ContainsKey(id); k++) id = $"{s.Identifier}~{slug}-{k}";
                }
                seen[id] = 1;

                entries.Add(new Entry
                {
                    Dto = new SensorDto(id, s.Name, hw.Name, hw.HardwareType.ToString(), s.SensorType.ToString()),
                    Sensor = s,
                    NeedsDriver = hw.HardwareType == HardwareType.Cpu && s.SensorType == SensorType.Power,
                });
            }
            foreach (var sub in hw.SubHardware) Walk(sub);
        }

        foreach (var hw in _computer!.Hardware) Walk(hw);

        // Sensori calcolati dal servizio: traffico della scheda di rete principale, scelta a runtime.
        entries.Add(new Entry
        {
            Dto = new SensorDto("/sidedeck/net/down", Texts.T("sensor.net.down"), Texts.T("sensor.net.hw"), "SideDeck", "Throughput"),
            Keys = ("sensor.net.down", "sensor.net.hw"),
            Compute = () => NicThroughput("Download Speed"),
        });
        entries.Add(new Entry
        {
            Dto = new SensorDto("/sidedeck/net/up", Texts.T("sensor.net.up"), Texts.T("sensor.net.hw"), "SideDeck", "Throughput"),
            Keys = ("sensor.net.up", "sensor.net.hw"),
            Compute = () => NicThroughput("Upload Speed"),
        });

        // Fotogrammi al secondo del gioco in esecuzione, contati dagli eventi di Windows (vedi FpsMonitor).
        void Fps(string id, Func<float?> value, string type = "Fps") => entries.Add(new Entry
        {
            Dto = new SensorDto($"/sidedeck/fps/{id}", Texts.T($"sensor.fps.{id}"), Texts.T("sensor.fps.hw"), "SideDeck", type),
            Keys = ($"sensor.fps.{id}", "sensor.fps.hw"),
            Compute = value,
        });
        Fps("now", () => _fps.Now);
        Fps("min", () => _fps.Min);
        Fps("avg", () => _fps.Avg);
        Fps("max", () => _fps.Max);
        // Gli stessi fotogrammi in millisecondi: quanto dura in media, e il più lento (lo scatto) dell'ultima lettura.
        Fps("frametime", () => _fps.FrameTime, "FrameTime");
        Fps("frametime-max", () => _fps.FrameWorst, "FrameTime");

        var history = new float[entries.Count][];
        for (var i = 0; i < history.Length; i++)
        {
            history[i] = new float[_settings.HistoryLength];
            Array.Fill(history[i], float.NaN);
        }

        lock (_gate)
        {
            _entries = entries;
            _values = new float?[entries.Count];
            _history = history;
            _histPos = 0;
            _histCount = 0;
        }
    }

    private float? NicThroughput(string sensorName)
    {
        var nic = _primaryNic;
        if (nic is null) return null;
        foreach (var s in nic.Sensors)
            if (s.SensorType == SensorType.Throughput && s.Name == sensorName) return s.Value;
        return null;
    }

    /// <summary>
    /// Scheda principale = scheda fisica (Ethernet o Wi-Fi) attiva e con gateway.
    /// Le VPN restano escluse: il loro traffico passa comunque dalla scheda fisica.
    /// </summary>
    private void PickPrimaryNic()
    {
        try
        {
            var nics = _computer!.Hardware.Where(h => h.HardwareType == HardwareType.Network).ToList();
            if (nics.Count == 0) { _primaryNic = null; _primaryNicName = null; return; }

            var physical = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211
                            && n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any)))
                .Select(n => n.Id.Trim('{', '}'))
                .ToList();

            IHardware? pick = null;
            foreach (var guid in physical)
            {
                pick = nics.FirstOrDefault(h => Uri.UnescapeDataString(h.Identifier.ToString())
                    .Contains(guid, StringComparison.OrdinalIgnoreCase));
                if (pick is not null) break;
            }

            // Ripiego: la scheda che sta muovendo più dati.
            pick ??= nics.OrderByDescending(h => h.Sensors
                .Where(s => s.SensorType == SensorType.Throughput).Sum(s => s.Value ?? 0)).First();

            if (!ReferenceEquals(pick, _primaryNic))
            {
                _primaryNic = pick;
                _primaryNicName = pick.Name;
                _log.LogInformation("Scheda di rete principale: {Name}", pick.Name);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Scelta scheda di rete");
        }
    }

    // ---------- campioni ----------

    private void Sample()
    {
        byte[] message;
        lock (_gate)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                float? v = e.Compute is not null ? e.Compute() : e.Sensor!.Value;
                if (v is { } f && (float.IsNaN(f) || float.IsInfinity(f))) v = null;
                if (e.NeedsDriver && !FullSensors) v = null;
                if (v is { } r) v = MathF.Round(r, 2);
                _values[i] = v;
                _history[i][_histPos] = v ?? float.NaN;
            }
            _histPos = (_histPos + 1) % _settings.HistoryLength;
            if (_histCount < _settings.HistoryLength) _histCount++;

            message = JsonSerializer.SerializeToUtf8Bytes(new
            {
                type = "sample",
                t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                v = _values,
                // Il programma di cui si stanno contando i fotogrammi (null se non c'è un gioco in esecuzione).
                game = _fps.Game,
            }, Json);
        }
        Broadcast(message);
    }

    /// <summary>
    /// Impronta delle pagine servite: cambia a ogni versione. Una pagina rimasta aperta la confronta con quella
    /// con cui è nata e, se è diversa, si ricarica da sola invece di restare con il codice vecchio.
    /// </summary>
    private static readonly string Build = ComputeBuild();

    private static string ComputeBuild()
    {
        try
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var root = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            foreach (var page in new[] { "index.html", "editor.html" })
            {
                var path = Path.Combine(root, page);
                if (!File.Exists(path)) continue;
                var bytes = File.ReadAllBytes(path);
                sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
            }
            sha.TransformFinalBlock([], 0, 0);
            return Convert.ToHexString(sha.Hash!, 0, 6).ToLowerInvariant();
        }
        catch
        {
            return "";
        }
    }

    /// <summary>Il primo messaggio per una pagina: stato, catalogo dei sensori e la dashboard del suo proprietario.</summary>
    private byte[] BuildHello(string owner)
    {
        var layout = _dashboards.ForDisplay(owner);
        lock (_gate)
        {
            return JsonSerializer.SerializeToUtf8Bytes(new
            {
                type = "hello",
                build = Build,
                layout,
                state = _state,
                error = _error,
                // Quanto storico c'è al massimo (in campioni) e ogni quanto arriva un campione: da qui i grafici
                // sanno quanti campioni fanno i minuti che devono mostrare.
                historyLength = _settings.HistoryLength,
                intervalMs = _settings.Interval,
                driver = new { elevated = Elevated, pawnio = PawnIo, full = FullSensors },
                net = new { primary = _primaryNicName },
                sensors = _entries.Select(e => e.Dto),
                v = _values,
                player = _player.Now,
                states = _states.Now,
                volume = _states.Volume,
            }, Json);
        }
    }

    /// <summary>
    /// Storico (dal più vecchio al più recente) dei sensori richiesti per indice di catalogo: gli ultimi
    /// <paramref name="count"/> campioni, o quelli che ci sono. La richiesta arriva da una pagina, quindi quanti
    /// sensori e quanti campioni si decide qui.
    /// </summary>
    public byte[] BuildHistory(IEnumerable<int> indexes, int count)
    {
        var series = new Dictionary<string, float?[]>();
        // Sotto il lucchetto solo la copia: il testo da mandare si scrive dopo, senza fermare la lettura dei sensori.
        lock (_gate)
        {
            var take = Math.Min(Math.Max(count, 1), _histCount);
            foreach (var idx in indexes.Distinct().Take(64))
            {
                if (idx < 0 || idx >= _history.Length) continue;
                var ring = _history[idx];
                var outp = new float?[take];
                var start = (_histPos - take + ring.Length) % ring.Length;
                for (var k = 0; k < take; k++)
                {
                    var f = ring[(start + k) % ring.Length];
                    outp[k] = float.IsNaN(f) ? null : f;
                }
                series[idx.ToString()] = outp;
            }
        }
        return JsonSerializer.SerializeToUtf8Bytes(new { type = "history", series }, Json);
    }

    // ---------- client ----------

    /// <param name="owner">Di chi è la dashboard che la pagina mostra: questo PC oppure un dispositivo abbinato.</param>
    public (Guid Id, ChannelReader<byte[]> Reader, ChannelWriter<byte[]> Writer) Subscribe(string owner)
    {
        // Coda corta che scarta i messaggi più vecchi: un client lento non rallenta gli altri.
        var ch = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(16)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });
        var id = Guid.NewGuid();
        // Prima si registra, poi si manda lo stato: un cambio di stato nel mezzo arriva comunque.
        _owners[id] = owner;
        _clients[id] = ch;
        ch.Writer.TryWrite(BuildHello(owner));
        return (id, ch.Reader, ch.Writer);
    }

    public void Unsubscribe(Guid id)
    {
        _devices.TryRemove(id, out _);
        _owners.TryRemove(id, out _);
        if (_clients.TryRemove(id, out var ch)) ch.Writer.TryComplete();
    }

    public void SetDevice(Guid id, DeviceInfo info)
    {
        if (_clients.ContainsKey(id)) _devices[id] = info;
    }

    /// <summary>Le dashboard collegate in questo momento, con il proprietario e le misure dello schermo.</summary>
    public List<Display> Displays => _devices
        .Where(d => d.Value.Role == "display" && _owners.ContainsKey(d.Key))
        .Select(d => new Display(_owners[d.Key], d.Value.W, d.Value.H, d.Value.Dpr, d.Value.Kind))
        .ToList();

    /// <summary>
    /// Gli schermi che mostrano quella dashboard passano a un'altra pagina: l'ha aperta l'editor, oppure lo chiede
    /// un pulsante di un altro dispositivo. Dice se in questo momento c'era almeno uno schermo a riceverlo.
    /// </summary>
    public bool ShowPage(string owner, string page) => ToScreens(owner, JsonSerializer.SerializeToUtf8Bytes(new { type = "page", page }, Json));

    /// <summary>
    /// Gli schermi che mostrano quella dashboard passano alla pagina dopo (1) o a quella prima (-1), ciascuno da
    /// quella che sta guardando; dopo l'ultima si torna alla prima. Lo chiede il widget «Cambio pagina» di un altro
    /// dispositivo. Dice se in questo momento c'era almeno uno schermo a riceverlo.
    /// </summary>
    public bool TurnPage(string owner, int step) => ToScreens(owner, JsonSerializer.SerializeToUtf8Bytes(new { type = "page", step }, Json));

    private bool ToScreens(string owner, byte[] message)
    {
        var shown = false;
        foreach (var (id, mine) in _owners)
        {
            if (mine != owner || !_devices.TryGetValue(id, out var device) || device.Role != "display") continue;
            if (_clients.TryGetValue(id, out var ch) && ch.Writer.TryWrite(message)) shown = true;
        }
        return shown;
    }

    /// <summary>
    /// Chiude tutti i collegamenti in corso. Serve prima di cambiare indirizzo di ascolto:
    /// il server aspetta che i collegamenti aperti finiscano, e questi non finiscono da soli.
    /// Le pagine si ricollegano da sole dopo un paio di secondi.
    /// </summary>
    public void DropClients()
    {
        foreach (var id in _clients.Keys.ToList()) Unsubscribe(id);
    }

    private void Broadcast(byte[] message)
    {
        foreach (var ch in _clients.Values) ch.Writer.TryWrite(message);
    }

    /// <summary>Lo stato è cambiato per tutti: ogni pagina riceve di nuovo il primo messaggio, con la propria dashboard.</summary>
    private void BroadcastHello()
    {
        foreach (var (id, owner) in _owners)
            if (_clients.TryGetValue(id, out var ch)) ch.Writer.TryWrite(BuildHello(owner));
    }
}
