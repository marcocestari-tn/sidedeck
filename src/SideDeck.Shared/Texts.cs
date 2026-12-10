using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SideDeck;

/// <summary>
/// I testi che SideDeck mostra a chi lo usa, nella lingua scelta. Stanno tutti nei file della cartella
/// <c>locales</c> accanto al programma, uno per lingua (<c>it.json</c>, <c>en.json</c>…): gli stessi file servono
/// alle pagine, al servizio e al programma di supporto, così chi aggiunge una lingua aggiunge un file solo.
///
/// Un file è un oggetto JSON a più livelli; qui un testo si chiama con il suo percorso (<c>service.pair.expired</c>)
/// e i segnaposto sono tra graffe (<c>{name}</c>). Quello che manca in una lingua si prende dall'inglese.
///
/// I file possono arrivare da chiunque: il codice di una lingua vale solo se è il nome di un file trovato, ha la
/// forma di un codice di lingua e non diventa mai un percorso.
/// </summary>
public static partial class Texts
{
    /// <summary>La lingua da cui si prende quello che manca nelle altre, e quella di chi non ne ha una tra i file.</summary>
    public const string Fallback = "en";

    private const int MaxBytes = 1024 * 1024, MaxName = 40;

    [GeneratedRegex("^[a-z]{2,3}(-[A-Za-z]{2,4})?$")]
    private static partial Regex Code();

    [GeneratedRegex("\\{([a-zA-Z]+)\\}")]
    private static partial Regex Placeholder();

    private static readonly Dictionary<string, Dictionary<string, string>> All = Load();
    private static volatile string _language = Default();

    /// <summary>Le lingue trovate: codice e nome scritto nella lingua stessa (voce <c>$language</c> del file).</summary>
    public static IReadOnlyList<(string Code, string Name)> Languages { get; } =
        All.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => (l.Key, l.Value.GetValueOrDefault("$language", l.Key))).ToList();

    /// <summary>La lingua in uso. Si può impostare solo a una di quelle trovate; il resto si ignora.</summary>
    public static string Language
    {
        get => _language;
        set { if (Known(value)) _language = value!; }
    }

    public static bool Known(string? code) => code is not null && All.ContainsKey(code);

    /// <summary>
    /// La lingua di chi non ne ha scelta una: quella di Windows per chi esegue questo programma, se c'è il suo file
    /// (prima «it-IT», poi «it»), altrimenti l'inglese.
    /// </summary>
    public static string Default()
    {
        var ui = CultureInfo.CurrentUICulture;
        if (All.ContainsKey(ui.Name)) return ui.Name;
        if (All.ContainsKey(ui.TwoLetterISOLanguageName)) return ui.TwoLetterISOLanguageName;
        return Fallback;
    }

    /// <summary>Il testo <paramref name="key"/> nella lingua in uso, con i segnaposto riempiti. Se non c'è da nessuna parte, la chiave.</summary>
    public static string T(string key, params (string Name, object? Value)[] args)
    {
        var text = All.TryGetValue(_language, out var mine) && mine.TryGetValue(key, out var found) ? found
            : All.TryGetValue(Fallback, out var english) && english.TryGetValue(key, out var plain) ? plain
            : key;
        if (args.Length == 0) return text;
        // In una passata sola: un valore che contiene a sua volta un segnaposto resta com'è.
        return Placeholder().Replace(text, m => {
            foreach (var (name, value) in args)
                if (name == m.Groups[1].Value) return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return m.Value;
        });
    }

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        var all = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        try
        {
            var folder = new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "locales"));
            if (!folder.Exists) return all;
            foreach (var file in folder.EnumerateFiles("*.json"))
            {
                var code = Path.GetFileNameWithoutExtension(file.Name);
                if (!Code().IsMatch(code) || file.Length > MaxBytes) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllBytes(file.FullName));
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) continue;
                    var texts = new Dictionary<string, string>(StringComparer.Ordinal);
                    Flatten(doc.RootElement, "", texts);
                    if (texts.TryGetValue("$language", out var name) && name.Length > MaxName) texts["$language"] = name[..MaxName];
                    all[code] = texts;
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { /* file rovinato: quella lingua non c'è */ }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return all;
    }

    private static void Flatten(JsonElement node, string prefix, Dictionary<string, string> into)
    {
        foreach (var entry in node.EnumerateObject())
        {
            var key = prefix.Length == 0 ? entry.Name : $"{prefix}.{entry.Name}";
            if (entry.Value.ValueKind == JsonValueKind.Object) Flatten(entry.Value, key, into);
            else if (entry.Value.ValueKind == JsonValueKind.String) into[key] = entry.Value.GetString()!;
        }
    }
}
