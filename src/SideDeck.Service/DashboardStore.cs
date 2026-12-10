using System.Text.Json;
using System.Text.Json.Nodes;

namespace SideDeck.Service;

/// <summary>
/// Le dashboard: una per dispositivo abbinato, più quella di questo PC (chi guarda dal browser del PC non è
/// abbinato). Chi non ne ha una sua vede quella predefinita. È l'unica copia che conta: l'editor le modifica
/// da qui e ogni pagina collegata riceve da qui la propria.
/// </summary>
public sealed class DashboardStore
{
    /// <summary>Il proprietario della dashboard che si vede da questo PC. Gli altri sono gli identificativi dei dispositivi.</summary>
    public const string Local = "local";

    private const int MaxBytes = 256 * 1024;
    private const int MaxPages = 12;
    private const int MaxWidgets = 200;
    private static readonly string Recipes = Path.Combine(AppContext.BaseDirectory, "Layouts");

    private readonly string _path;
    private readonly ILogger<DashboardStore> _log;
    private readonly object _gate = new();
    /// <summary>Le dashboard dell'utente, per proprietario. Chi qui non c'è vede quella predefinita.</summary>
    private readonly Dictionary<string, JsonElement> _own = new();
    /// <summary>
    /// La dashboard predefinita. Manca finché i sensori non sono pronti: è una ricetta, e senza i sensori
    /// di questo PC non si può preparare.
    /// </summary>
    private JsonElement? _default;
    private JsonElement? _samples;
    private long _saveTicket;
    /// <summary>L'ultima modifica arrivata su disco; chi scrive su disco lo fa uno alla volta.</summary>
    private long _savedTicket;
    private readonly object _disk = new();

    /// <summary>
    /// Scatta dopo ogni cambio, fuori dal lock, con il proprietario della dashboard cambiata (null = tutte) e il
    /// nome dell'editor che l'ha cambiata (null = non è stato un editor: uno script, un abbinamento, un ripristino).
    /// </summary>
    public event Action<string?, string?>? Changed;

    public DashboardStore(SideDeckSettings settings, ILogger<DashboardStore> log)
    {
        _log = log;
        _path = Path.Combine(settings.DataDir!, "dashboards.json");
        if (!File.Exists(_path)) return;

        // Un file rovinato, o una dashboard non più valida, non deve impedire l'avvio: chi resta senza vede quella predefinita.
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(_path));
            foreach (var entry in doc.RootElement.EnumerateObject())
            {
                if (Validate(entry.Value) is { } why) _log.LogWarning("Dashboard di {Owner} ignorata: {Why}", entry.Name, why);
                else _own[entry.Name] = entry.Value.Clone();
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Dashboard salvate illeggibili: si riparte da quella predefinita");
            _own.Clear();
        }
    }

    /// <summary>La dashboard di un proprietario: la sua, oppure quella predefinita (che manca finché i sensori non sono pronti).</summary>
    public (JsonElement? Layout, bool IsDefault) Get(string owner)
    {
        lock (_gate) return _own.TryGetValue(owner, out var own) ? (own, false) : (_default, true);
    }

    /// <summary>
    /// La dashboard come la riceve una pagina che la mostra. Di un pulsante che agisce sul PC la pagina sa solo
    /// che lo fa: cosa preme o cosa apre (percorsi, scorciatoie) resta sul PC, dove lo legge il servizio quando il
    /// pulsante viene premuto. Fa eccezione il comando multimediale, che è un nome di un elenco chiuso e non dice
    /// niente del PC: la pagina lo riceve, perché da quello sa quale stato il tasto deve mostrare (muto, microfono
    /// muto). L'editor lavora sulla copia completa, che prende dalle sue API.
    /// </summary>
    public JsonElement? ForDisplay(string owner)
    {
        if (Get(owner).Layout is not { } layout) return null;
        if (!Widgets(layout).Any(w => PcAction(w) is not null || IsType(w, PagerCommand.Widget))) return layout;

        var copy = JsonNode.Parse(layout.GetRawText())!;
        var lists = copy["pages"]!.AsArray().Select(page => page!["widgets"]).Append(copy["parked"]);
        foreach (var w in lists.OfType<JsonArray>().SelectMany(list => list).OfType<JsonObject>())
        {
            if (w["type"] is JsonValue type && type.TryGetValue<string>(out var t) && t == "button"
                && w["action"] is JsonObject action && action["kind"] is JsonValue kind && kind.TryGetValue<string>(out var k) && k != ButtonAction.GoPage)
            {
                var shown = new JsonObject { ["kind"] = k };
                if (k == ButtonAction.Media && action["key"] is JsonValue key && key.TryGetValue<string>(out var command) && ButtonAction.MediaCommand(command))
                    shown["key"] = command;
                w["action"] = shown;
            }
            // Il widget «Cambio pagina» sulla dashboard mostra solo il suo titolo: chi comanda resta sul PC.
            if (w["type"] is JsonValue pager && pager.TryGetValue<string>(out var p) && p == PagerCommand.Widget) w.Remove("device");
        }
        return copy.Deserialize<JsonElement>();
    }

    /// <summary>
    /// L'azione di un pulsante piazzato su una pagina di quella dashboard; null se non c'è, o se non è un pulsante.
    /// I widget nell'appoggio non contano: non si vedono, quindi non si premono.
    /// </summary>
    public ButtonAction? ActionOf(string owner, string widgetId) =>
        Placed(owner, widgetId, "button") is { } w && w.TryGetProperty("action", out var action) ? ButtonAction.Parse(action) : null;

    /// <summary>
    /// Il dispositivo che comanda un widget «Cambio pagina» piazzato su una pagina di quella dashboard; null se il
    /// widget non c'è o non ha ancora un dispositivo.
    /// </summary>
    public string? PagerTarget(string owner, string widgetId) =>
        Placed(owner, widgetId, PagerCommand.Widget) is { } w && Text(w, "device", out var device) && device.Length is > 0 and <= 64 ? device : null;

    /// <summary>
    /// Su una pagina di quella dashboard c'è un widget di quel tipo con quell'identificativo: chi la mostra può
    /// usarlo (il widget «Spotify» comanda il riproduttore solo dalle dashboard che lo hanno).
    /// </summary>
    public bool Has(string owner, string widgetId, string type) => Placed(owner, widgetId, type) is not null;

    /// <summary>Quella dashboard ha una pagina con quell'identificativo.</summary>
    public bool HasPage(string owner, string pageId) =>
        Get(owner).Layout is { } layout
        && layout.GetProperty("pages").EnumerateArray().Any(p => p.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == pageId);

    private JsonElement? Placed(string owner, string widgetId, string type)
    {
        if (Get(owner).Layout is not { } layout) return null;
        foreach (var page in layout.GetProperty("pages").EnumerateArray())
        foreach (var w in page.GetProperty("widgets").EnumerateArray())
        {
            if (IsType(w, type) && w.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == widgetId) return w;
        }
        return null;
    }

    /// <summary>Le immagini che le dashboard dell'utente usano (identificativi di <see cref="ImageStore"/>).</summary>
    public HashSet<string> Images()
    {
        var used = new HashSet<string>();
        foreach (var layout in All().Values)
        foreach (var w in Widgets(layout))
            if (w.ValueKind == JsonValueKind.Object && w.TryGetProperty("image", out var image) && image.ValueKind == JsonValueKind.String)
                used.Add(image.GetString()!);
        return used;
    }

    private static bool IsButton(JsonElement w) => IsType(w, "button");

    private static bool IsType(JsonElement w, string name) =>
        w.ValueKind == JsonValueKind.Object && w.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == name;

    /// <summary>
    /// Il tipo di azione di un pulsante di cui la dashboard deve sapere solo il tipo: quelle che agiscono sul PC e
    /// quella che cambia pagina a un altro dispositivo. Null per tutto il resto.
    /// </summary>
    private static string? PcAction(JsonElement w) =>
        IsButton(w) && w.TryGetProperty("action", out var action) && action.ValueKind == JsonValueKind.Object
        && action.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() != ButtonAction.GoPage
            ? kind.GetString()
            : null;

    /// <summary>Tutti i widget di una dashboard: quelli delle pagine e quelli nell'appoggio.</summary>
    private static IEnumerable<JsonElement> Widgets(JsonElement layout)
    {
        foreach (var page in layout.GetProperty("pages").EnumerateArray())
        foreach (var w in page.GetProperty("widgets").EnumerateArray())
            yield return w;
        if (layout.TryGetProperty("parked", out var parked) && parked.ValueKind == JsonValueKind.Array)
            foreach (var w in parked.EnumerateArray())
                yield return w;
    }

    /// <summary>Tutte le dashboard dell'utente, per proprietario (quelle predefinite non ci sono).</summary>
    public Dictionary<string, JsonElement> All()
    {
        lock (_gate) return new(_own);
    }

    /// <summary>I contenuti di esempio dei widget nuovi, con i sensori di questo PC. Mancano finché i sensori non sono pronti.</summary>
    public JsonElement? Samples
    {
        get { lock (_gate) return _samples; }
    }

    /// <summary>Chiamato quando i sensori sono pronti: da qui le ricette si possono preparare per questo PC.</summary>
    public void SetCatalog(IReadOnlyList<SensorDto> catalog)
    {
        lock (_gate)
        {
            _samples = LayoutRecipe.Resolve(Path.Combine(Recipes, "samples.json"), catalog);
            _default = LayoutRecipe.Resolve(Path.Combine(Recipes, "default.json"), catalog);
        }
    }

    /// <summary>Sostituisce la dashboard di un proprietario. Restituisce il motivo del rifiuto, oppure null se accettata.</summary>
    public string? TrySet(string owner, JsonElement candidate, string? by = null)
    {
        var error = Validate(candidate);
        if (error is not null) return error;
        lock (_gate) _own[owner] = candidate.Clone();
        Touched(owner, by);
        return null;
    }

    /// <summary>Il proprietario torna alla dashboard predefinita (anche quando un dispositivo viene rimosso).</summary>
    public void Reset(string owner, string? by = null)
    {
        lock (_gate)
        {
            if (!_own.Remove(owner)) return;
        }
        Touched(owner, by);
    }

    /// <summary>La dashboard di <paramref name="to"/> diventa una copia di quella di <paramref name="from"/>; da lì in poi sono indipendenti.</summary>
    public void Copy(string from, string to)
    {
        lock (_gate)
        {
            if (_own.TryGetValue(from, out var source)) _own[to] = source;
            else if (!_own.Remove(to)) return;
        }
        Touched(to);
    }

    /// <summary>Sostituisce tutte le dashboard con quelle di un backup (già controllate).</summary>
    public void ReplaceAll(IEnumerable<KeyValuePair<string, JsonElement>> incoming)
    {
        lock (_gate)
        {
            _own.Clear();
            foreach (var (owner, layout) in incoming) _own[owner] = layout.Clone();
        }
        Touched(null);
    }

    /// <summary>Tiene solo le dashboard di questo PC e dei dispositivi indicati: una dashboard senza proprietario non si vedrebbe da nessuna parte.</summary>
    public void KeepOnly(IEnumerable<string> devices)
    {
        var keep = devices.Append(Local).ToHashSet();
        lock (_gate)
        {
            var orphans = _own.Keys.Where(owner => !keep.Contains(owner)).ToList();
            if (orphans.Count == 0) return;
            foreach (var owner in orphans) _own.Remove(owner);
        }
        Touched(null);
    }

    private void Touched(string? owner, string? by = null)
    {
        long ticket;
        lock (_gate) ticket = ++_saveTicket;
        Changed?.Invoke(owner, by);

        // Durante un trascinamento arrivano molte modifiche al secondo: su disco va solo l'ultima.
        _ = Task.Run(async () =>
        {
            await Task.Delay(400);
            Save(ticket);
        });
    }

    /// <summary>Allo spegnimento del servizio: le modifiche che aspettano ancora vanno su disco subito.</summary>
    public void Flush()
    {
        long ticket;
        lock (_gate) ticket = _saveTicket;
        Save(ticket);
    }

    private void Save(long ticket)
    {
        try
        {
            lock (_disk)
            {
                Dictionary<string, JsonElement> all;
                lock (_gate)
                {
                    if (ticket != _saveTicket || ticket == _savedTicket) return;
                    all = new(_own);
                }
                JsonFile.Write(_path, all);
                lock (_gate) _savedTicket = ticket;
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Salvataggio delle dashboard fallito");
        }
    }

    // ---------- controllo ----------

    private static bool Text(JsonElement obj, string name, out string value)
    {
        value = obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()! : "";
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool HexColor(string c) => c.Length == 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit);

    private static bool Int(JsonElement obj, string name, int min, int max, out int value)
    {
        value = 0;
        return obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number
               && p.TryGetInt32(out value) && value >= min && value <= max;
    }

    public static string? Validate(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return Texts.T("service.layout.notObject");
        if (root.GetRawText().Length > MaxBytes) return Texts.T("service.layout.tooBig");

        if (!root.TryGetProperty("grid", out var grid) || grid.ValueKind != JsonValueKind.Object) return Texts.T("service.layout.noGrid");
        if (!Int(grid, "cols", 1, 48, out var cols)) return Texts.T("service.layout.cols");
        if (!Int(grid, "rows", 1, 48, out var rows)) return Texts.T("service.layout.rows");
        if (!Int(grid, "gap", 0, 64, out _)) return Texts.T("service.layout.gap");
        if (!Int(grid, "padding", 0, 64, out _)) return Texts.T("service.layout.padding");

        // Il verso per cui la dashboard è disegnata: facoltativo (senza, segue il dispositivo).
        if (root.TryGetProperty("orientation", out var orientation)
            && !(orientation.ValueKind == JsonValueKind.String && orientation.GetString() is "landscape" or "portrait"))
            return Texts.T("service.layout.orientation");

        // La vibrazione al tocco dei pulsanti: facoltativa, acceso o spento.
        if (root.TryGetProperty("haptics", out var haptics) && haptics.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return Texts.T("service.layout.haptics");

        // Le pagine si scorrono di lato sul dispositivo: almeno una, tutte con la stessa griglia.
        if (!root.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Array) return Texts.T("service.layout.noPages");
        if (pages.GetArrayLength() is < 1 or > MaxPages) return Texts.T("service.layout.pageCount", ("max", MaxPages));

        var pageIds = new HashSet<string>();
        // Gli identificativi dei widget non si ripetono in tutta la dashboard: un widget può cambiare pagina.
        var ids = new HashSet<string>();
        foreach (var page in pages.EnumerateArray())
        {
            if (page.ValueKind != JsonValueKind.Object) return Texts.T("service.layout.page");
            if (!Text(page, "id", out var pageId)) return Texts.T("service.layout.pageNoId");
            if (!pageIds.Add(pageId)) return Texts.T("service.layout.pageIdRepeated", ("id", pageId));
            if (page.TryGetProperty("name", out var name) && name.ValueKind != JsonValueKind.String) return Texts.T("service.layout.pageName", ("id", pageId));
            if (!page.TryGetProperty("widgets", out var widgets) || widgets.ValueKind != JsonValueKind.Array) return Texts.T("service.layout.pageNoWidgets", ("id", pageId));

            var occupied = new bool[cols, rows];
            foreach (var w in widgets.EnumerateArray())
            {
                if (w.ValueKind != JsonValueKind.Object) return Texts.T("service.layout.widget");
                if (!Text(w, "id", out var id)) return Texts.T("service.layout.widgetNoId");
                if (!ids.Add(id)) return Texts.T("service.layout.widgetIdRepeated", ("id", id));
                if (ids.Count > MaxWidgets) return Texts.T("service.layout.tooManyWidgets");
                if (!w.TryGetProperty("type", out var tp) || tp.ValueKind != JsonValueKind.String) return Texts.T("service.layout.widgetNoType", ("id", id));
                if (!Int(w, "x", 0, cols - 1, out var x) || !Int(w, "y", 0, rows - 1, out var y)
                    || !Int(w, "w", 1, cols, out var ww) || !Int(w, "h", 1, rows, out var hh)
                    || x + ww > cols || y + hh > rows)
                    return Texts.T("service.layout.widgetOutside", ("id", id));
                // Quello che un pulsante fa sul PC si accetta solo se è scritto esattamente come previsto.
                if (IsButton(w) && w.TryGetProperty("action", out var action) && ButtonAction.Parse(action) is null)
                    return Texts.T("service.layout.buttonAction", ("id", id));
                // Colore e immagine di un pulsante finiscono in stili e indirizzi: solo nella forma prevista.
                if (IsButton(w) && w.TryGetProperty("color", out var color) && !(color.ValueKind == JsonValueKind.String && HexColor(color.GetString()!)))
                    return Texts.T("service.layout.buttonColor", ("id", id));
                if (IsButton(w) && w.TryGetProperty("image", out var image) && !(image.ValueKind == JsonValueKind.String && ImageStore.ValidId(image.GetString())))
                    return Texts.T("service.layout.buttonImage", ("id", id));
                if (IsType(w, PagerCommand.Widget) && w.TryGetProperty("device", out var commanded)
                    && !(commanded.ValueKind == JsonValueKind.String && commanded.GetString()!.Length is > 0 and <= 64))
                    return Texts.T("service.layout.widgetDevice", ("id", id));
                for (var cx = x; cx < x + ww; cx++)
                for (var cy = y; cy < y + hh; cy++)
                {
                    if (occupied[cx, cy]) return Texts.T("service.layout.widgetOverlap", ("id", id));
                    occupied[cx, cy] = true;
                }
            }
        }
        return null;
    }
}
