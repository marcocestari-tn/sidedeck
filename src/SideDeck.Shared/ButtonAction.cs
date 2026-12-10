using System.Globalization;
using System.Text.Json;

namespace SideDeck;

/// <summary>
/// Quello che fa un pulsante della dashboard, così com'è scritto nel layout ("action" di un widget "button").
/// Questo file è compilato sia nel servizio sia nel programma di supporto: il servizio lo usa per controllare
/// i layout e per leggere l'azione quando un pulsante viene premuto, il programma di supporto per ricontrollare
/// quello che gli arriva prima di eseguirlo. I nomi ammessi sono elenchi chiusi: tutto il resto è rifiutato.
/// </summary>
public sealed record ButtonAction(string Kind, string? Page = null, string? Key = null, string[]? Mods = null, string? Target = null, string? Args = null, string? Device = null)
{
    /// <summary>Va a una pagina della dashboard: lo fa il dispositivo da solo, sul PC non succede niente.</summary>
    public const string GoPage = "page";
    /// <summary>
    /// Fa cambiare pagina a un altro dispositivo (o alla dashboard aperta su questo PC): lo fa il servizio, che
    /// dice a quello schermo di mostrarla. Sul PC non si esegue niente.
    /// </summary>
    public const string Show = "show";
    /// <summary>Un comando multimediale o del volume: un tasto multimediale, oppure il muto del microfono.</summary>
    public const string Media = "media";
    /// <summary>Una scorciatoia: modificatori e un tasto.</summary>
    public const string Shortcut = "keys";
    /// <summary>Apre un programma, un file, una cartella o un indirizzo web.</summary>
    public const string Open = "open";

    private const int MaxText = 2000;

    /// <summary>L'azione si esegue sul PC, attraverso il programma di supporto.</summary>
    public bool OnPc => Kind is Media or Shortcut or Open;

    /// <summary>
    /// Un comando multimediale che si può dare: uno dei tasti multimediali della tastiera, oppure «microfono
    /// muto», che un tasto non ce l'ha e si chiede a Windows.
    /// </summary>
    public static bool MediaCommand(string name) => name == PcState.MicMute || KeyCodes.Media(name) is not null;

    /// <summary>Il canale tra il servizio e il programma di supporto: uno per porta, così un'istanza di prova non incrocia quella installata.</summary>
    public static string PipeName(int port) => $"SideDeck.Helper.{port}";

    /// <summary>Legge un'azione; null se non è scritta esattamente come previsto.</summary>
    public static ButtonAction? Parse(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object || !Text(e, "kind", out var kind)) return null;
        switch (kind)
        {
            case GoPage:
                return Text(e, "page", out var page) && page.Length is > 0 and <= 64 ? new(kind, Page: page) : null;

            case Show:
                // Qui si guarda solo com'è scritta: che il dispositivo e la pagina ci siano ancora lo si vede quando il pulsante viene premuto.
                return Text(e, "device", out var device) && device.Length is > 0 and <= 64 && Text(e, "page", out var shown) && shown.Length is > 0 and <= 64
                    ? new(kind, Page: shown, Device: device)
                    : null;

            case Media:
                return Text(e, "key", out var command) && MediaCommand(command) ? new(kind, Key: command) : null;

            case Shortcut:
                if (!Text(e, "key", out var key) || KeyCodes.Key(key) is null) return null;
                var mods = new List<string>();
                if (e.TryGetProperty("mods", out var list))
                {
                    if (list.ValueKind != JsonValueKind.Array) return null;
                    foreach (var m in list.EnumerateArray())
                    {
                        if (m.ValueKind != JsonValueKind.String || m.GetString() is not { } mod) return null;
                        if (KeyCodes.Mod(mod) is null || mods.Contains(mod)) return null;
                        mods.Add(mod);
                    }
                }
                return new(kind, Key: key, Mods: mods.ToArray());

            case Open:
                // Il bersaglio può essere vuoto: nell'editor lo si sta ancora scrivendo. Vuoto, il pulsante non fa niente.
                if (!Text(e, "target", out var target) || target.Length > MaxText) return null;
                string? args = null;
                if (e.TryGetProperty("args", out var a))
                {
                    if (a.ValueKind != JsonValueKind.String) return null;
                    args = a.GetString();
                    if (args!.Length > MaxText) return null;
                }
                return new(kind, Target: target, Args: args);

            default:
                return null;
        }
    }

    private static bool Text(JsonElement obj, string name, out string value)
    {
        var found = obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String;
        value = found ? p.GetString()! : "";
        return found;
    }
}

/// <summary>I tasti che un pulsante può premere, per nome, con il loro codice di Windows (virtual key).</summary>
public static class KeyCodes
{
    /// <summary>I tasti multimediali della tastiera. «Microfono muto» non è tra questi: vedi <see cref="ButtonAction.MediaCommand"/>.</summary>
    public static ushort? Media(string name) => name switch
    {
        "playPause" => 0xB3,
        "next" => 0xB0,
        "prev" => 0xB1,
        "stop" => 0xB2,
        "mute" => 0xAD,
        "volDown" => 0xAE,
        "volUp" => 0xAF,
        _ => null,
    };

    public static ushort? Mod(string name) => name switch
    {
        "ctrl" => 0x11,
        "alt" => 0x12,
        "shift" => 0x10,
        "win" => 0x5B,
        _ => null,
    };

    public static ushort? Key(string name)
    {
        // Lettere e cifre: il codice è il carattere stesso.
        if (name.Length == 1 && name[0] is (>= 'A' and <= 'Z') or (>= '0' and <= '9')) return name[0];
        // Da F1 a F24 (da F13 in su non ci sono sulle tastiere: comode proprio perché non le usa nessun altro).
        if (name.Length is 2 or 3 && name[0] == 'F' && name[1] != '0'
            && int.TryParse(name.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 24)
            return (ushort)(0x70 + n - 1);
        return name switch
        {
            "Enter" => 0x0D,
            "Esc" => 0x1B,
            "Tab" => 0x09,
            "Space" => 0x20,
            "Backspace" => 0x08,
            "Delete" => 0x2E,
            "Insert" => 0x2D,
            "Home" => 0x24,
            "End" => 0x23,
            "PageUp" => 0x21,
            "PageDown" => 0x22,
            "Up" => 0x26,
            "Down" => 0x28,
            "Left" => 0x25,
            "Right" => 0x27,
            "PrintScreen" => 0x2C,
            _ => null,
        };
    }

    /// <summary>Tasti che Windows vuole segnati come «estesi» quando li si simula (frecce, blocco di navigazione, multimediali, Win).</summary>
    public static bool Extended(ushort vk) => vk is (>= 0x21 and <= 0x28) or 0x2C or 0x2D or 0x2E or 0x5B or (>= 0xAD and <= 0xB3);
}
