using System.Net;
using System.Net.WebSockets;
using System.Text.Json;
using SideDeck;
using SideDeck.Service;

// Un solo eseguibile: gira come programma da console (sviluppo) oppure come servizio Windows.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});
builder.Host.UseWindowsService(o => o.ServiceName = "SideDeck");

// Cartella dati (configurazione e layout dell'utente): di default sotto ProgramData.
var dataDir = builder.Configuration["SideDeck:DataDir"];
if (string.IsNullOrWhiteSpace(dataDir))
    dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SideDeck");
builder.Configuration.AddJsonFile(Path.Combine(dataDir, "config.json"), optional: true, reloadOnChange: false);
builder.Configuration.AddCommandLine(args);

var settings = builder.Configuration.GetSection("SideDeck").Get<SideDeckSettings>() ?? new SideDeckSettings();
settings.DataDir = dataDir;

// Accesso dalla rete locale: chiuso = in ascolto solo su questo PC, aperto = anche sulla rete.
// L'indirizzo di ascolto sta nella configurazione, così si può cambiare a servizio acceso.
var lan = new LanAccess(settings.Port);
const string EndpointKey = "Kestrel:Endpoints:Http:Url";
string ListenUrl(bool open) => open ? $"http://*:{settings.Port}" : $"http://localhost:{settings.Port}";
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [EndpointKey] = ListenUrl(lan.IsOpen) });

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(lan);
builder.Services.AddSingleton<DashboardStore>();
builder.Services.AddSingleton<ImageStore>();
builder.Services.AddSingleton<DeviceStore>();
builder.Services.AddSingleton<PrefsStore>();
builder.Services.AddSingleton<FpsMonitor>();
builder.Services.AddSingleton<PlayerHub>();
builder.Services.AddSingleton<StateHub>();
builder.Services.AddSingleton<SensorHub>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SensorHub>());
builder.Services.AddSingleton<HelperLink>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<HelperLink>());

var app = builder.Build();

// Le funzioni di controllo valgono solo per chi sta davanti a questo PC: richiesta locale,
// indirizzo locale nella barra del browser, e nessuna pagina di un altro sito a fare da tramite.
bool IsLocalControl(HttpContext ctx)
{
    if (!IsLocal(ctx)) return false;
    var origin = ctx.Request.Headers.Origin.ToString();
    if (origin.Length > 0 && !(Uri.TryCreate(origin, UriKind.Absolute, out var o) && o.IsLoopback && o.Port == settings.Port)) return false;
    return true;
}

// L'editor e le API di controllo non escono mai da questo PC, nemmeno a rete aperta.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    if ((path.StartsWithSegments("/editor") || path.StartsWithSegments("/editor.html") || path.StartsWithSegments("/api/admin"))
        && !IsLocalControl(ctx))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next();
});

// Abbinamento: da fuori di questo PC i dati (sensori, layout) li riceve solo un dispositivo abbinato.
// Le pagine restano raggiungibili, altrimenti non ci sarebbe dove scrivere il codice. Da questo PC si entra sempre.
var devices = app.Services.GetRequiredService<DeviceStore>();

// Una dashboard per dispositivo, più quella di questo PC. Quella di un dispositivo rimosso sparisce con lui,
// e all'avvio non ne restano di orfane: una dashboard senza proprietario non si vedrebbe da nessuna parte.
var dashboards = app.Services.GetRequiredService<DashboardStore>();
dashboards.KeepOnly(devices.List().Select(d => d.Id));
devices.Revoked += id => dashboards.Reset(id);
// Le modifiche vanno su disco con un attimo di ritardo: se il servizio si ferma prima, ci vanno adesso.
app.Lifetime.ApplicationStopping.Register(dashboards.Flush);
// Le immagini dei pulsanti: all'avvio restano solo quelle che una dashboard usa ancora.
var images = app.Services.GetRequiredService<ImageStore>();
images.KeepOnly(dashboards.Images());
string OwnerOf(HttpContext ctx) => ctx.Items.TryGetValue("device", out var d) && d is PairedDevice p ? p.Id : DashboardStore.Local;
bool KnownOwner(string owner) => owner == DashboardStore.Local || devices.List().Any(d => d.Id == owner);
var online = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentDictionary<Guid, CancellationTokenSource>>();
devices.Revoked += id =>
{
    // Dispositivo rimosso: i suoi collegamenti aperti si chiudono subito.
    if (!online.TryGetValue(id, out var sockets)) return;
    foreach (var cts in sockets.Values)
    {
        try { cts.Cancel(); } catch (ObjectDisposedException) { }
    }
};

// Impostazioni che la pagina riceve: quelle generali più quelle del singolo dispositivo abbinato.
// La pagina le legge da /api/session prima di ogni collegamento; a collegamento aperto, ogni cambio le arriva subito.
var prefs = app.Services.GetRequiredService<PrefsStore>();
var sockets = new System.Collections.Concurrent.ConcurrentDictionary<Guid, (string? DeviceId, System.Threading.Channels.ChannelWriter<byte[]> Writer)>();
// La lingua dei testi: quella scelta nelle Impostazioni se il suo file c'è ancora, altrimenti quella di Windows.
void UseLanguage() => Texts.Language = Texts.Known(prefs.Current.Language) ? prefs.Current.Language! : Texts.Default();
UseLanguage();
object ClientSettings(PairedDevice? device) => new { motion = device?.Motion ?? "auto", idleScreen = prefs.Current.IdleScreen, language = Texts.Language };
byte[] SettingsMessage(PairedDevice? device) =>
    JsonSerializer.SerializeToUtf8Bytes(new { type = "settings", settings = ClientSettings(device) }, SensorHub.Json);
devices.Changed += device =>
{
    // Ogni dispositivo riceve solo le proprie impostazioni.
    var message = SettingsMessage(device);
    foreach (var s in sockets.Values)
        if (s.DeviceId == device.Id) s.Writer.TryWrite(message);
};
prefs.Changed += () =>
{
    var before = Texts.Language;
    UseLanguage();
    if (Texts.Language != before)
    {
        app.Services.GetRequiredService<HelperLink>().TellLanguage();
        app.Services.GetRequiredService<SensorHub>().Relabel();
    }
    var byId = devices.List().ToDictionary(d => d.Id);
    foreach (var s in sockets.Values)
        s.Writer.TryWrite(SettingsMessage(s.DeviceId is not null && byId.TryGetValue(s.DeviceId, out var d) ? d : null));
};

// «Da questo PC» vuol dire richiesta locale e indirizzo locale nella barra del browser. Il secondo controllo ferma
// una pagina di un altro sito che si faccia passare per locale puntando il proprio nome a 127.0.0.1: da questo PC
// si entra senza abbinamento e si possono premere i pulsanti, quindi deve essere davvero una nostra pagina.
bool IsLocal(HttpContext ctx) =>
    ctx.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
    && ctx.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]" or "::1";

void SetDeviceCookie(HttpContext ctx, string value) => ctx.Response.Cookies.Append(DeviceStore.CookieName, value, new CookieOptions
{
    HttpOnly = true,                 // la pagina non lo legge: lo manda solo il browser
    SameSite = SameSiteMode.Strict,
    Path = "/",
    MaxAge = TimeSpan.FromDays(400), // rinnovato a ogni visita
    IsEssential = true,
});

app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    var guarded = path.StartsWithSegments("/ws")
                  || (path.StartsWithSegments("/api") && !path.StartsWithSegments("/api/session") && !path.StartsWithSegments("/api/pair"));
    if (guarded && !IsLocal(ctx))
    {
        var device = devices.Authenticate(ctx.Request.Cookies[DeviceStore.CookieName]);
        if (device is null)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        ctx.Items["device"] = device;
    }
    await next();
});

// Indirizzo pulito: /editor mostra la pagina senza ".html" nella barra del browser.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.Value?.TrimEnd('/').Equals("/editor", StringComparison.OrdinalIgnoreCase) == true) ctx.Request.Path = "/editor.html";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // I file in /assets hanno un nome che cambia a ogni versione: si possono tenere in memoria per sempre.
        // Le pagine no: il browser deve richiederle ogni volta, altrimenti dopo un aggiornamento mostra la versione vecchia.
        var isAsset = ctx.Context.Request.Path.StartsWithSegments("/assets");
        ctx.Context.Response.Headers.CacheControl = isAsset ? "public, max-age=31536000, immutable" : "no-cache";
    },
});
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });

app.MapGet("/api/status", (SensorHub hub) => Results.Json(new
{
    state = hub.State,
    clients = hub.ClientCount,
    driver = new { elevated = hub.Elevated, pawnio = hub.PawnIo, full = hub.FullSensors },
    lan = lan.IsOpen,
    port = settings.Port,
}));

// La pagina chiede "posso entrare?" prima di collegarsi: così distingue "non abbinato" da "PC spento".
app.MapGet("/api/session", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    // La lingua la sa anche chi non è ancora abbinato: la pagina dell'abbinamento va scritta in quella.
    if (IsLocal(ctx)) return Results.Json(new { local = true, paired = true, language = Texts.Language, settings = ClientSettings(null) });
    var cookie = ctx.Request.Cookies[DeviceStore.CookieName];
    var device = devices.Authenticate(cookie);
    if (device is not null) SetDeviceCookie(ctx, cookie!);
    return Results.Json(new { local = false, paired = device is not null, name = device?.Name, language = Texts.Language, settings = device is null ? null : ClientSettings(device) });
});

// Scambio del codice (o del segreto del QR) con l'abbinamento: l'unica cosa che un estraneo può chiamare.
app.MapPost("/api/pair", (PairRequest req, HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    var (device, cookie, error) = devices.Redeem(req.Secret ?? "", req.Name);
    if (device is null) return Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);
    SetDeviceCookie(ctx, cookie!);
    // Un dispositivo nuovo non parte da zero: la sua dashboard nasce come copia di quella di questo PC.
    dashboards.Copy(DashboardStore.Local, device.Id);
    return Results.Json(new { paired = true, name = device.Name });
});

// I dispositivi abbinati come li vede l'editor: chi sono, se sono collegati adesso e quanto è grande il loro schermo.
IEnumerable<object> DeviceRows() => devices.List().Select(d => new
{
    id = d.Id,
    name = d.Name,
    created = d.Created,
    lastSeen = d.LastSeen,
    motion = d.Motion ?? "auto",
    screen = d.Screen,
    online = online.TryGetValue(d.Id, out var sockets) && !sockets.IsEmpty,
});

// Gestione degli abbinamenti, solo da questo PC (percorso /api/admin): invito in corso e dispositivi.
object PairingState()
{
    var offer = devices.Offer;
    return new
    {
        lan = lan.IsOpen,
        port = settings.Port,
        addresses = LanAccess.LanAddresses(),
        offer = offer is null ? null : new { code = offer.Code, token = offer.Token, expiresIn = Math.Max(0, (int)(offer.Expires - DateTime.UtcNow).TotalSeconds) },
        devices = DeviceRows(),
    };
}

app.MapGet("/api/admin/pairing", () => Results.Json(PairingState()));
app.MapPost("/api/admin/pairing", () => { devices.NewOffer(); return Results.Json(PairingState()); });
app.MapDelete("/api/admin/pairing", () => { devices.CancelOffer(); return Results.Json(PairingState()); });
app.MapDelete("/api/admin/devices/{id}", (string id) =>
    devices.Remove(id) ? Results.Json(PairingState()) : Results.Json(new { error = Texts.T("service.device.notFound") }, statusCode: StatusCodes.Status404NotFound));
// Nome e animazioni di un dispositivo abbinato.
app.MapPut("/api/admin/devices/{id}", (string id, DeviceUpdate req) =>
    devices.Update(id, req.Name, req.Motion) is not null
        ? Results.Json(PairingState())
        : Results.Json(new { error = Texts.T("service.device.notFound") }, statusCode: StatusCodes.Status404NotFound));

// Impostazioni generali, dalla finestra «Impostazioni» dell'editor.
// `language` è la lingua in uso (quella scelta, o quella di Windows se non se n'è scelta una); `languages` quelle
// che ci sono. Si può scegliere solo una di quelle.
object PrefsState() => new
{
    idleScreen = prefs.Current.IdleScreen,
    language = Texts.Language,
    languages = Texts.Languages.Select(l => new { code = l.Code, name = l.Name }),
};
app.MapGet("/api/admin/settings", () => Results.Json(PrefsState()));
app.MapPut("/api/admin/settings", (PrefsUpdate req) =>
{
    prefs.Set(prefs.Current with
    {
        IdleScreen = req.IdleScreen ?? prefs.Current.IdleScreen,
        Language = Texts.Known(req.Language) ? req.Language : prefs.Current.Language,
    });
    return Results.Json(PrefsState());
});

// Le ricette (layout predefinito, widget di esempio) non ci sono finché i sensori non sono pronti.
IResult OrNotReady(JsonElement? value) => value is { } ready ? Results.Json(ready) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

// La dashboard di chi chiede: quella del dispositivo abbinato, oppure quella di questo PC.
app.MapGet("/api/layout", (HttpContext ctx) => OrNotReady(dashboards.ForDisplay(OwnerOf(ctx))));

// Un'immagine di un pulsante. L'identificativo viene dal contenuto: lo stesso indirizzo dà sempre la stessa immagine.
app.MapGet("/api/images/{id}", (string id, HttpContext ctx) =>
{
    if (images.Find(id) is not { } path) return Results.NotFound();
    ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    return Results.File(path, "image/png");
});

// La copertina del brano che il riproduttore sta suonando, per il widget «Spotify». Viene da un programma
// dell'utente: esce con il tipo riconosciuto qui, e il browser non deve provare a indovinarne un altro.
app.MapGet("/api/player/cover/{id}", (string id, HttpContext ctx, PlayerHub covers) =>
{
    if (covers.Cover(id) is not { } cover) return Results.NotFound();
    ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    return Results.Bytes(cover.Bytes, cover.Type);
});

// Un'immagine scelta nell'editor: arriva già rimpicciolita e in PNG, qui si controlla e si mette da parte.
app.MapPost("/api/admin/images", async (HttpContext ctx) =>
{
    using var body = new MemoryStream();
    var buffer = new byte[64 * 1024];
    int read;
    while ((read = await ctx.Request.Body.ReadAsync(buffer, ctx.RequestAborted)) > 0)
    {
        body.Write(buffer, 0, read);
        if (body.Length > ImageStore.MaxBytes) break;
    }
    return images.Add(body.GetBuffer().AsSpan(0, (int)body.Length)) is { } id
        ? Results.Json(new { id })
        : Results.Json(new { error = Texts.T("service.image.invalid") }, statusCode: StatusCodes.Status400BadRequest);
});

// L'icona del programma che un pulsante apre: la prende il programma di supporto, nella sessione dell'utente.
app.MapPost("/api/admin/images/app", async (AppIconRequest req, HelperLink link) =>
{
    IResult No(string error) => Results.Json(new { error }, statusCode: StatusCodes.Status409Conflict);
    if (string.IsNullOrWhiteSpace(req.Target) || req.Target.Length > 2000) return No(Texts.T("service.image.noTarget"));
    var (png, error) = await link.Icon(req.Target);
    if (png is null) return No(error!);
    return images.Add(png) is { } id ? Results.Json(new { id }) : No(Texts.T("service.image.unusable"));
});

// I contenuti di esempio con cui nasce un widget nuovo nell'editor, uno per tipo, già con i sensori di questo PC.
app.MapGet("/api/admin/samples", () => OrNotReady(dashboards.Samples));

// L'editor (solo da questo PC) lavora sulla dashboard di un proprietario alla volta: "local" oppure un dispositivo.
IResult NoOwner() => Results.Json(new { error = Texts.T("service.device.notFound") }, statusCode: StatusCodes.Status404NotFound);
IResult Dashboard(string owner) => dashboards.Get(owner) is { Layout: { } layout } got
    ? Results.Json(new { layout, isDefault = got.IsDefault })
    : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

app.MapGet("/api/admin/dashboards/{owner}", (string owner) => KnownOwner(owner) ? Dashboard(owner) : NoOwner());

// Ogni editor aperto si dà un nome a caso e lo dice con le sue modifiche: quando il servizio avvisa gli editor che
// una dashboard è cambiata, ognuno riconosce le proprie. Chi non lo dice (uno script) vale come «da fuori».
string? EditorOf(HttpContext ctx) =>
    ctx.Request.Headers["X-SideDeck-Editor"].ToString() is { Length: > 0 and <= 64 } name && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ? name : null;

// Ogni modifica: il servizio la controlla, la salva e la manda alle pagine che mostrano quella dashboard.
app.MapPut("/api/admin/dashboards/{owner}", (string owner, JsonElement body, HttpContext ctx) =>
{
    if (!KnownOwner(owner)) return NoOwner();
    var error = dashboards.TrySet(owner, body, EditorOf(ctx));
    return error is null ? Results.NoContent() : Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);
});

// Ritorno alla dashboard predefinita.
app.MapDelete("/api/admin/dashboards/{owner}", (string owner, HttpContext ctx) =>
{
    if (!KnownOwner(owner)) return NoOwner();
    dashboards.Reset(owner, EditorOf(ctx));
    return Dashboard(owner);
});

// Nell'editor si è passati a un'altra pagina: gli schermi che mostrano quella dashboard la seguono.
app.MapPost("/api/admin/dashboards/{owner}/page", (string owner, PageRequest req, SensorHub hub) =>
{
    if (!KnownOwner(owner) || string.IsNullOrWhiteSpace(req.Page)) return NoOwner();
    hub.ShowPage(owner, req.Page);
    return Results.NoContent();
});

// Backup: tutto quello che l'utente ha scelto in un solo documento (dashboard, impostazioni, dispositivi abbinati).
// Il formato 2 ha una dashboard per proprietario; il formato 1 (una dashboard sola) non si ripristina più.
const int BackupFormat = 2;
// Dei dispositivi c'è solo l'impronta del segreto: con il file non si può entrare al posto loro.
// L'accesso dalla rete locale non c'è: è una regola del firewall di Windows, non un'impostazione del programma.
app.MapGet("/api/admin/backup", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    var doc = new Dictionary<string, object?>
    {
        ["app"] = "SideDeck",
        ["kind"] = "backup",
        ["format"] = BackupFormat,
        ["created"] = DateTime.UtcNow,
        // Per proprietario ("local" = questo PC, altrimenti l'identificativo del dispositivo). Chi ha la dashboard
        // predefinita qui non c'è, e al ripristino torna a quella.
        ["dashboards"] = dashboards.All(),
        // Le immagini dei pulsanti che le dashboard usano, in base64 per identificativo.
        ["images"] = dashboards.Images().Select(id => (id, bytes: images.Read(id))).Where(i => i.bytes is not null).ToDictionary(i => i.id, i => i.bytes),
        ["prefs"] = prefs.Current,
        ["devices"] = devices.List(),
    };
    return Results.Json(doc, JsonFile.Indented);
});

// Ripristino da un backup: prima si controlla tutto, poi si applica, così un file rovinato non lascia le cose a metà.
app.MapPost("/api/admin/restore", (JsonElement body, ILogger<DashboardStore> log) =>
{
    IResult Bad(string error) => Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);
    if (body.ValueKind != JsonValueKind.Object
        || !body.TryGetProperty("app", out var appName) || appName.ValueKind != JsonValueKind.String || appName.GetString() != "SideDeck"
        || !body.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String || kind.GetString() != "backup")
        return Bad(Texts.T("service.backup.notBackup"));
    if (!body.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.Number || !format.TryGetInt32(out var f))
        return Bad(Texts.T("service.backup.notBackup"));
    if (f > BackupFormat) return Bad(Texts.T("service.backup.newer"));
    if (f < BackupFormat) return Bad(Texts.T("service.backup.older"));

    // Ogni parte vale solo se nel file c'è: una parte che manca resta com'è adesso (un file a cui manca l'elenco
    // dei dispositivi non deve scollegarli tutti). Un proprietario che tra le dashboard non c'è torna a quella predefinita.
    var dashboardsGiven = body.TryGetProperty("dashboards", out var all);
    if (dashboardsGiven)
    {
        if (all.ValueKind != JsonValueKind.Object) return Bad(Texts.T("service.backup.dashboards"));
        foreach (var entry in all.EnumerateObject())
            if (DashboardStore.Validate(entry.Value) is { } invalid) return Bad(Texts.T("service.backup.invalidDashboard", ("why", invalid)));
    }
    // Le immagini dei pulsanti: si rimettono solo se ognuna è quella che il suo identificativo dice.
    var newImages = new List<byte[]>();
    if (body.TryGetProperty("images", out var pictures))
    {
        if (pictures.ValueKind != JsonValueKind.Object) return Bad(Texts.T("service.backup.images"));
        foreach (var entry in pictures.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.String || !entry.Value.TryGetBytesFromBase64(out var png) || png.Length > ImageStore.MaxBytes)
                return Bad(Texts.T("service.backup.images"));
            newImages.Add(png);
        }
    }
    Prefs? newPrefs = null;
    List<PairedDevice>? newDevices = null;
    try
    {
        if (body.TryGetProperty("prefs", out var p))
        {
            if (p.ValueKind != JsonValueKind.Object) throw new JsonException();
            newPrefs = p.Deserialize<Prefs>(SensorHub.Json);
        }
        if (body.TryGetProperty("devices", out var d))
        {
            if (d.ValueKind != JsonValueKind.Array) throw new JsonException();
            newDevices = d.Deserialize<List<PairedDevice>>(SensorHub.Json);
        }
    }
    catch (JsonException)
    {
        return Bad(Texts.T("service.backup.settings"));
    }
    if (!dashboardsGiven && newPrefs is null && newDevices is null) return Bad(Texts.T("service.backup.empty"));

    // Prima i dispositivi: le dashboard valgono solo per questo PC e per chi è abbinato dopo il ripristino.
    foreach (var png in newImages) images.Add(png);
    var count = newDevices is not null ? devices.Replace(newDevices) : devices.List().Count;
    if (dashboardsGiven) dashboards.ReplaceAll(all.EnumerateObject().Where(e => KnownOwner(e.Name)).Select(e => KeyValuePair.Create(e.Name, e.Value)));
    else dashboards.KeepOnly(devices.List().Select(d => d.Id));
    if (newPrefs is not null) prefs.Set(newPrefs);
    log.LogInformation("Backup ripristinato (dashboard {Dashboards}, dispositivi {Devices})", dashboardsGiven ? dashboards.All().Count : "non toccate", count);

    // "applied.dashboards" dice all'editor se le dashboard sono cambiate e quella aperta va ripresa dal servizio.
    return Results.Json(new { prefs = prefs.Current, applied = new { dashboards = dashboardsGiven } });
});

// Il programma di supporto esegue sul PC le azioni dei pulsanti. L'editor mostra se è collegato e, di un pulsante
// che non ha funzionato, il motivo dell'ultima volta (alle dashboard il motivo non va: può contenere un percorso).
var helper = app.Services.GetRequiredService<HelperLink>();
var player = app.Services.GetRequiredService<PlayerHub>();
PressFailure? pressFailure = null;

object AdminState(SensorHub hub) => new
{
    helper = helper.Connected,
    pressFailure,
    lan = lan.IsOpen,
    canChangeLan = hub.Elevated,
    port = settings.Port,
    addresses = LanAccess.LanAddresses(),
    sensors = hub.State,
    fullSensors = hub.FullSensors,
    elevated = hub.Elevated,
    clients = hub.ClientCount,
    displays = hub.Displays,
    devices = DeviceRows(),
};

app.MapGet("/api/admin/state", (SensorHub hub) => Results.Json(AdminState(hub)));

// Cosa stanno vedendo i sensori FPS: chi presenta fotogrammi adesso e quale programma viene seguito come gioco.
app.MapGet("/api/admin/fps", (FpsMonitor fps) => Results.Json(
    new { listening = fps.Listening, game = fps.Game, now = fps.Now, min = fps.Min, avg = fps.Avg, max = fps.Max, events = fps.Events, presenters = fps.Presenters },
    SensorHub.Json));

// Apre o chiude l'accesso dalla rete locale: regola firewall e indirizzo di ascolto insieme.
app.MapPost("/api/admin/lan", (LanRequest req, SensorHub hub, ILogger<LanAccess> log) =>
{
    if (!hub.Elevated)
        return Results.Json(new { error = Texts.T("service.lan.notAdmin") }, statusCode: StatusCodes.Status409Conflict);
    try
    {
        if (req.Enabled) lan.Open(); else lan.Close();
    }
    catch (Exception ex)
    {
        log.LogError(ex, "Cambio accesso rete locale fallito");
        return Results.Json(new { error = Texts.T("service.lan.refused", ("why", ex.Message)) }, statusCode: StatusCodes.Status500InternalServerError);
    }
    log.LogInformation("Accesso dalla rete locale: {State}", req.Enabled ? "aperto" : "chiuso");

    // Il cambio di indirizzo di ascolto chiude i collegamenti in corso: prima parte la risposta.
    var config = (IConfigurationRoot)app.Configuration;
    _ = Task.Run(async () =>
    {
        await Task.Delay(300);
        hub.DropClients();
        config[EndpointKey] = ListenUrl(req.Enabled);
        config.Reload();
    });
    return Results.Json(AdminState(hub));
});

// Arresto pulito, accettato solo da questo PC.
app.MapPost("/api/shutdown", (HttpContext ctx, IHostApplicationLifetime lifetime) =>
{
    if (!IsLocalControl(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    lifetime.StopApplication();
    return Results.Ok(new { stopping = true });
});

app.Map("/ws", async (HttpContext ctx, SensorHub hub, IHostApplicationLifetime lifetime) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    // Solo la nostra pagina può collegarsi: una pagina di un altro sito aperta sullo stesso browser no.
    var origin = ctx.Request.Headers.Origin.ToString();
    if (origin.Length > 0 && !(Uri.TryCreate(origin, UriKind.Absolute, out var o)
            && string.Equals(o.Authority, ctx.Request.Host.Value, StringComparison.OrdinalIgnoreCase)))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, lifetime.ApplicationStopping);
    // Collegamento di un dispositivo abbinato: va annotato, così se viene rimosso dal PC si chiude all'istante.
    var paired = ctx.Items.TryGetValue("device", out var known) ? known as PairedDevice : null;
    var owner = OwnerOf(ctx);
    var (id, reader, writer) = hub.Subscribe(owner);
    // Cosa ha dichiarato di essere questa pagina (dashboard o editor) e quando ha premuto l'ultimo pulsante.
    var role = "";
    var lastPress = 0L;
    if (paired is not null) online.GetOrAdd(paired.Id, _ => new()).TryAdd(id, cts);
    sockets[id] = (paired?.Id, writer);
    writer.TryWrite(SettingsMessage(paired));
    try
    {
        // Un solo scrittore sul socket: tutto passa dalla coda del client.
        var sender = Task.Run(async () =>
        {
            await foreach (var msg in reader.ReadAllAsync(cts.Token))
                await ws.SendAsync(msg, WebSocketMessageType.Text, true, cts.Token);
        });

        var receiver = Task.Run(async () =>
        {
            var buffer = new byte[8 * 1024];
            while (ws.State == WebSocketState.Open)
            {
                var result = await ws.ReceiveAsync(buffer, cts.Token);
                if (result.MessageType == WebSocketMessageType.Close) break;
                if (!result.EndOfMessage || result.MessageType != WebSocketMessageType.Text) continue;
                try
                {
                    using var doc = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
                    var root = doc.RootElement;
                    if (root.TryGetProperty("type", out var type) && type.GetString() == "history"
                        && root.TryGetProperty("idx", out var idx) && idx.ValueKind == JsonValueKind.Array)
                    {
                        // «n»: quanti campioni servono alla pagina (i minuti del suo grafico più lungo). Senza, cinque minuti.
                        var wanted = root.TryGetProperty("n", out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var asked)
                            ? asked : 5 * 60000 / settings.Interval;
                        writer.TryWrite(hub.BuildHistory(idx.EnumerateArray()
                            .Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out _)).Select(e => e.GetInt32()), wanted));
                    }
                    else if (root.TryGetProperty("type", out type) && type.GetString() == "device")
                    {
                        // La pagina dichiara cos'è e quanto è grande il suo schermo: serve all'anteprima dell'editor.
                        int Num(string name) => root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var n) ? Math.Clamp(n, 0, 20000) : 0;
                        role = root.TryGetProperty("role", out var r) && r.GetString() == "editor" ? "editor" : "display";
                        var dpr = root.TryGetProperty("dpr", out var d) && d.ValueKind == JsonValueKind.Number ? Math.Clamp(d.GetDouble(), 0.5, 8) : 1;
                        var kind = root.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString()! : "";
                        var info = new DeviceInfo(role, Num("w"), Num("h"), dpr, kind.Length > 40 ? kind[..40] : kind);
                        hub.SetDevice(id, info);
                        // Lo schermo di un dispositivo abbinato si ricorda: l'editor lo usa anche quando è spento.
                        if (paired is not null && role == "display" && info.W > 0 && info.H > 0) devices.SetScreen(paired.Id, new Screen(info.W, info.H, dpr));
                    }
                    else if (root.TryGetProperty("type", out type) && type.GetString() == "press" && role == "display"
                             && root.TryGetProperty("id", out var pressed) && pressed.ValueKind == JsonValueKind.String)
                    {
                        // Una dashboard dice solo «è stato premuto questo pulsante»: di chi è la dashboard lo dice il
                        // collegamento, e cosa fa il pulsante si legge qui, dal layout salvato. Non dal messaggio.
                        var now = Environment.TickCount64;
                        if (now - lastPress < 60) continue;
                        lastPress = now;
                        var widget = pressed.GetString()!;
                        var action = dashboards.ActionOf(owner, widget);
                        if (action is { Kind: ButtonAction.Show, Device: { } target, Page: { } page })
                        {
                            // Cambia pagina su un altro dispositivo: lo fa il servizio, il programma di supporto non
                            // c'entra. Vale se quel dispositivo è ancora abbinato, la pagina c'è ancora e in questo
                            // momento la sua dashboard è aperta su uno schermo.
                            var error = !KnownOwner(target) ? Texts.T("service.show.unpaired")
                                : !dashboards.HasPage(target, page) ? Texts.T("service.show.noPage")
                                : !hub.ShowPage(target, page) ? Texts.T("service.show.closed")
                                : null;
                            if (error is not null) pressFailure = new PressFailure(owner, widget, error);
                            else if (pressFailure is { } last && last.Owner == owner && last.Id == widget) pressFailure = null;
                            writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "pressed", id = widget, ok = error is null, reason = error is null ? null : "failed" }, SensorHub.Json));
                            continue;
                        }
                        if (action is not { OnPc: true }) continue;
                        _ = Task.Run(async () =>
                        {
                            var error = await helper.Run(action);
                            if (error is null)
                            {
                                if (pressFailure is { } last && last.Owner == owner && last.Id == widget) pressFailure = null;
                            }
                            else
                            {
                                pressFailure = new PressFailure(owner, widget, error);
                                app.Logger.LogWarning("Pulsante {Widget} di {Owner} non eseguito: {Error}", widget, owner, error);
                            }
                            var reason = error is null ? null : error == HelperLink.NoHelper ? "helper" : "failed";
                            writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "pressed", id = widget, ok = error is null, reason }, SensorHub.Json));
                        });
                    }
                    else if (root.TryGetProperty("type", out type) && type.GetString() == "player" && role == "display"
                             && root.TryGetProperty("id", out var from) && from.ValueKind == JsonValueKind.String
                             && root.TryGetProperty("command", out var asked) && asked.ValueKind == JsonValueKind.String)
                    {
                        // Il widget «Spotify» chiede qualcosa al riproduttore: vale solo se quella dashboard ha davvero
                        // quel widget su una pagina, e solo per un comando dell'elenco chiuso. Dal dispositivo arriva
                        // un unico valore, il punto del brano, e lo si tiene nei limiti.
                        var now = Environment.TickCount64;
                        if (now - lastPress < 60) continue;
                        lastPress = now;
                        var widget = from.GetString()!;
                        var command = asked.GetString()!;
                        if (!PlayerCommand.Known(command) || !dashboards.Has(owner, widget, PlayerCommand.Widget)) continue;
                        var position = root.TryGetProperty("position", out var at) && at.ValueKind == JsonValueKind.Number && at.TryGetDouble(out var seconds) && double.IsFinite(seconds)
                            ? Math.Clamp(seconds, 0, PlayerHub.MaxSeconds) : (double?)null;
                        // Uno spostamento senza un punto valido non è uno spostamento all'inizio: non si fa.
                        if (command == PlayerCommand.Seek && position is null) continue;
                        _ = Task.Run(async () =>
                        {
                            if (await helper.Player(command, position ?? 0) is not { } error) return;
                            app.Logger.LogWarning("Comando {Command} al riproduttore da {Owner} non eseguito: {Error}", command, owner, error);
                            writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "pressed", id = widget, ok = false, reason = error == HelperLink.NoHelper ? "helper" : "failed" }, SensorHub.Json));
                            // La pagina aveva già mostrato la pausa o il nuovo punto del brano: le si ridice com'è davvero.
                            writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "player", player = player.Now }, SensorHub.Json));
                        });
                    }
                    else if (root.TryGetProperty("type", out type) && type.GetString() == "pager" && role == "display"
                             && root.TryGetProperty("id", out from) && from.ValueKind == JsonValueKind.String
                             && root.TryGetProperty("command", out asked) && asked.ValueKind == JsonValueKind.String)
                    {
                        // Il widget «Cambio pagina» chiede di sfogliare la dashboard di un altro dispositivo. Dal
                        // messaggio si prendono solo il widget e il verso (elenco chiuso); quale dispositivo si
                        // comanda si legge dal layout salvato, e vale se il widget è davvero su una pagina.
                        var widget = from.GetString()!;
                        if (PagerCommand.Step(asked.GetString()) is not { } step) continue;
                        var now = Environment.TickCount64;
                        if (now - lastPress < 60) continue;
                        lastPress = now;
                        if (!dashboards.Has(owner, widget, PagerCommand.Widget)) continue;
                        var error = dashboards.PagerTarget(owner, widget) is not { } target ? Texts.T("service.pager.noDevice")
                            : !KnownOwner(target) ? Texts.T("service.show.unpaired")
                            : !hub.TurnPage(target, step) ? Texts.T("service.show.closed")
                            : null;
                        if (error is not null) pressFailure = new PressFailure(owner, widget, error);
                        else if (pressFailure is { } last && last.Owner == owner && last.Id == widget) pressFailure = null;
                        writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "pressed", id = widget, ok = error is null, reason = error is null ? null : "failed" }, SensorHub.Json));
                    }
                    else if (root.TryGetProperty("type", out type) && type.GetString() == "volume" && role == "display"
                             && root.TryGetProperty("id", out from) && from.ValueKind == JsonValueKind.String
                             && root.TryGetProperty("command", out asked) && asked.ValueKind == JsonValueKind.String)
                    {
                        // Il widget «Volume» chiede qualcosa all'audio del PC: come per «Spotify», vale solo se quella
                        // dashboard ha davvero quel widget su una pagina, e solo per un comando dell'elenco chiuso.
                        var widget = from.GetString()!;
                        var command = asked.GetString()!;
                        if (!VolumeCommand.Known(command) || !dashboards.Has(owner, widget, VolumeCommand.Widget)) continue;
                        void Failed(string error)
                        {
                            app.Logger.LogWarning("Comando {Command} al volume da {Owner} non eseguito: {Error}", command, owner, error);
                            writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(new { type = "pressed", id = widget, ok = false, reason = error == HelperLink.NoHelper ? "helper" : "failed" }, SensorHub.Json));
                        }
                        if (command == VolumeCommand.Set)
                        {
                            // Dal dispositivo arriva un unico valore, il livello, e lo si tiene tra 0 e 100. Mentre si
                            // trascina la barra ne arrivano molti: non se ne scarta nessuno per la fretta (l'ultimo è
                            // quello che conta), ci pensa HelperLink a mandarne uno alla volta.
                            if (root.TryGetProperty("level", out var to) && VolumeCommand.Level(to) is { } level) helper.Volume(level, Failed);
                            continue;
                        }
                        var now = Environment.TickCount64;
                        if (now - lastPress < 60) continue;
                        lastPress = now;
                        // Gli altri comandi sono quelli di un tasto multimediale, e fanno la stessa strada.
                        _ = Task.Run(async () =>
                        {
                            if (await helper.Run(new ButtonAction(ButtonAction.Media, Key: command)) is { } error) Failed(error);
                        });
                    }
                }
                catch (JsonException) { /* messaggio non valido: ignorato */ }
            }
        });

        await Task.WhenAny(sender, receiver);
    }
    catch (OperationCanceledException) { }
    catch (WebSocketException) { }
    finally
    {
        if (paired is not null && online.TryGetValue(paired.Id, out var mine)) mine.TryRemove(id, out _);
        sockets.TryRemove(id, out _);
        cts.Cancel();
        hub.Unsubscribe(id);
        if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None); } catch { }
        }
    }
});

app.Run();

record LanRequest(bool Enabled);
record PairRequest(string? Secret, string? Name);
record DeviceUpdate(string? Name, string? Motion);
record PrefsUpdate(bool? IdleScreen, string? Language);
record PageRequest(string? Page);
record PressFailure(string Owner, string Id, string Error);
record AppIconRequest(string? Target);
