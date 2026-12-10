// Prova sensori: elenca tutto ciò che LibreHardwareMonitorLib espone su questo PC.
// Uso: SensorProbe.exe <percorso-output.json>
// Va eseguito tre volte (non elevato, elevato senza PawnIO, elevato con PawnIO):
// la differenza tra i tre file è la tabella dei livelli di sensori del prodotto.

using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

var outputPath = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "probe.json");
var report = new ProbeReport
{
    Timestamp = DateTimeOffset.Now,
    Elevated = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),
    User = WindowsIdentity.GetCurrent().IsSystem ? "SYSTEM" : "utente",
    LibraryVersion = typeof(Computer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                     ?? typeof(Computer).Assembly.GetName().Version?.ToString() ?? "?",
};

Computer? computer = null;
try
{
    computer = new Computer
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true,
        IsNetworkEnabled = true,
        IsStorageEnabled = true,
        IsBatteryEnabled = false,
        IsPsuEnabled = true,
    };

    var sw = Stopwatch.StartNew();
    computer.Open();
    report.OpenMs = sw.Elapsed.TotalMilliseconds;

    // Primo giro: inizializza i contatori (carichi e traffico di rete hanno bisogno di due letture).
    foreach (var hw in computer.Hardware) UpdateRecursive(hw, null);
    Thread.Sleep(1500);

    // Secondo giro: misurato, è quello che finisce nel report.
    var timings = new Dictionary<string, double>();
    foreach (var hw in computer.Hardware) UpdateRecursive(hw, timings);

    foreach (var hw in computer.Hardware) report.Hardware.Add(Describe(hw, timings));
    report.TotalUpdateMs = timings.Values.Sum();

    // Modalità tempi (--loops N): N giri a 1 secondo, mediana e massimo per hardware,
    // più il tempo CPU consumato dal processo stesso.
    var loopsIdx = Array.IndexOf(args, "--loops");
    if (loopsIdx >= 0 && loopsIdx + 1 < args.Length && int.TryParse(args[loopsIdx + 1], out var loops) && loops > 0)
    {
        var samples = new Dictionary<string, List<double>>();
        var cycleTotals = new List<double>();
        var proc = Process.GetCurrentProcess();
        var cpuStart = proc.TotalProcessorTime;
        var wall = Stopwatch.StartNew();
        for (var i = 0; i < loops; i++)
        {
            var t = new Dictionary<string, double>();
            foreach (var hw in computer.Hardware) UpdateRecursive(hw, t);
            foreach (var (id, ms) in t)
            {
                if (!samples.TryGetValue(id, out var list)) samples[id] = list = new List<double>();
                list.Add(ms);
            }
            cycleTotals.Add(t.Values.Sum());
            Thread.Sleep(1000);
        }
        proc.Refresh();
        report.Timing = new TimingReport
        {
            Loops = loops,
            CycleMedianMs = Median(cycleTotals),
            CycleMaxMs = Math.Round(cycleTotals.Max(), 2),
            ProcessCpuMs = Math.Round((proc.TotalProcessorTime - cpuStart).TotalMilliseconds, 1),
            WallMs = Math.Round(wall.Elapsed.TotalMilliseconds, 1),
            PerHardware = samples
                .Select(kv => new HardwareTiming { Id = kv.Key, MedianMs = Median(kv.Value), MaxMs = Math.Round(kv.Value.Max(), 2) })
                .OrderByDescending(h => h.MedianMs).ToList(),
        };
    }
}
catch (Exception ex)
{
    report.Error = ex.ToString();
}
finally
{
    try { computer?.Close(); } catch (Exception ex) { report.CloseError = ex.Message; }
}

var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
File.WriteAllText(outputPath, json);
Console.WriteLine($"Scritto {outputPath} ({report.Hardware.Count} hardware, elevato={report.Elevated})");
return report.Error is null ? 0 : 1;

static void UpdateRecursive(IHardware hw, Dictionary<string, double>? timings)
{
    var sw = Stopwatch.StartNew();
    try { hw.Update(); } catch { /* un hardware che fallisce non deve fermare gli altri */ }
    timings?.TryAdd(hw.Identifier.ToString(), sw.Elapsed.TotalMilliseconds);
    foreach (var sub in hw.SubHardware) UpdateRecursive(sub, timings);
}

static HardwareInfo Describe(IHardware hw, Dictionary<string, double> timings)
{
    var info = new HardwareInfo
    {
        Id = hw.Identifier.ToString(),
        Name = hw.Name,
        Type = hw.HardwareType.ToString(),
        UpdateMs = timings.TryGetValue(hw.Identifier.ToString(), out var ms) ? Math.Round(ms, 2) : null,
    };
    foreach (var s in hw.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
    {
        info.Sensors.Add(new SensorInfo
        {
            Id = s.Identifier.ToString(),
            Name = s.Name,
            Type = s.SensorType.ToString(),
            Value = Clean(s.Value),
            Min = Clean(s.Min),
            Max = Clean(s.Max),
        });
    }
    foreach (var sub in hw.SubHardware) info.SubHardware.Add(Describe(sub, timings));
    return info;
}

static float? Clean(float? v) => v is { } f && !float.IsNaN(f) && !float.IsInfinity(f) ? f : null;

static double Median(List<double> values)
{
    var sorted = values.OrderBy(v => v).ToList();
    var mid = sorted.Count / 2;
    var m = sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    return Math.Round(m, 2);
}

class TimingReport
{
    public int Loops { get; set; }
    public double CycleMedianMs { get; set; }
    public double CycleMaxMs { get; set; }
    public double ProcessCpuMs { get; set; }
    public double WallMs { get; set; }
    public List<HardwareTiming> PerHardware { get; set; } = new();
}

class HardwareTiming
{
    public string Id { get; set; } = "";
    public double MedianMs { get; set; }
    public double MaxMs { get; set; }
}

class ProbeReport
{
    public TimingReport? Timing { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public bool Elevated { get; set; }
    public string User { get; set; } = "";
    public string LibraryVersion { get; set; } = "";
    public double OpenMs { get; set; }
    public double TotalUpdateMs { get; set; }
    public string? Error { get; set; }
    public string? CloseError { get; set; }
    public List<HardwareInfo> Hardware { get; } = new();
}

class HardwareInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public double? UpdateMs { get; set; }
    public List<SensorInfo> Sensors { get; } = new();
    public List<HardwareInfo> SubHardware { get; } = new();
}

class SensorInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public float? Value { get; set; }
    public float? Min { get; set; }
    public float? Max { get; set; }
}
