using System.Buffers.Binary;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// L'icona di un sito (la «favicon»), in formato PNG, per metterla sul tasto che lo apre. La si chiede al sito
/// stesso, come fa il browser: la pagina dice dove sono le sue icone, e in mancanza c'è <c>/favicon.ico</c>.
/// Nessun servizio di terzi: si parla solo con l'indirizzo scritto dall'utente e con gli indirizzi delle icone che
/// la sua pagina dichiara (spesso su un altro nome dello stesso sito). Senza cookie e senza credenziali.
/// </summary>
static class SiteIcon
{
    /// <summary>Il tempo per tutto quanto (pagina, icone, conversione): chi chiede aspetta poco di più.</summary>
    private const int PatienceMs = 9_000;

    /// <summary>Della pagina basta l'inizio: le icone sono dichiarate nell'intestazione.</summary>
    private const int PageBytes = 512 * 1024;

    /// <summary>Un'icona più pesante di così non si scarica.</summary>
    private const int IconBytes = 1024 * 1024;

    /// <summary>I limiti con cui il servizio accetta un PNG (vedi ImageStore).</summary>
    private const int PngBytes = 512 * 1024, PngSide = 1024;

    /// <summary>Da questo lato in su l'icona va bene così; una più piccola si usa solo se il sito non ha altro.</summary>
    private const int GoodSide = 48;

    /// <summary>Quante icone dichiarate dalla pagina si provano, dalla più adatta, prima di <c>/favicon.ico</c>.</summary>
    private const int Tries = 4;

    private static readonly HttpClient Web = MakeClient();

    private static HttpClient MakeClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(4),
        };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        // Molti siti rispondono solo a qualcosa che somiglia a un browser. Niente che dica chi è l'utente.
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "text/html,image/png,image/x-icon,*/*;q=0.8");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "it,en;q=0.8");
        return client;
    }

    /// <summary>Quello che si apre è un indirizzo web (http o https), scritto come lo si scrive per «apri».</summary>
    public static bool IsSite(string target) => Address(target) is not null;

    private static Uri? Address(string target) =>
        Uri.TryCreate(target.Trim().Trim('"').Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) ? uri : null;

    /// <summary>
    /// L'icona del sito a quell'indirizzo come PNG, oppure null se non se ne trova una che si possa usare (sito che
    /// non risponde, solo icone vettoriali, tempo scaduto). Non lancia eccezioni.
    /// </summary>
    public static async Task<byte[]?> Png(string target)
    {
        if (Address(target) is not { } site) return null;
        using var patience = new CancellationTokenSource(PatienceMs);
        try
        {
            return await Find(site, patience.Token);
        }
        catch (Exception)
        {
            // Rete, tempo scaduto, risposte fatte male: qualunque cosa vada storta, nessuna icona.
            return null;
        }
    }

    private static async Task<byte[]?> Find(Uri site, CancellationToken stop)
    {
        // La pagina può mancare o rifiutarsi (403, pagine di controllo): /favicon.ico si prova lo stesso.
        var where = site;
        var declared = new List<Uri>();
        if (await Fetch(site, PageBytes, whole: false, stop) is (var html, var landed))
        {
            // Gli indirizzi delle icone valgono rispetto a dove si è arrivati dopo i rinvii (amazon.it → www.amazon.it).
            where = landed;
            declared = Declared(Encoding.UTF8.GetString(html), landed);
        }

        byte[]? small = null;
        foreach (var address in declared.Take(Tries).Append(new Uri(where, "/favicon.ico")).Distinct())
        {
            try
            {
                if (await Fetch(address, IconBytes, whole: true, stop) is not (var bytes, _)) continue;
                if (ToPng(bytes) is not { } png) continue;
                if (Side(png) >= GoodSide) return png;
                small ??= png;
            }
            catch (OperationCanceledException)
            {
                // Tempo scaduto: se intanto se n'era trovata una piccola, va bene quella.
                break;
            }
        }
        return small;
    }

    /// <summary>
    /// Scarica un indirizzo, al massimo <paramref name="limit"/> byte: con <paramref name="whole"/> un contenuto più
    /// lungo è rifiutato, senza ne viene tenuto l'inizio. Restituisce anche l'indirizzo a cui si è arrivati.
    /// </summary>
    private static async Task<(byte[] Bytes, Uri Landed)?> Fetch(Uri address, int limit, bool whole, CancellationToken stop)
    {
        try
        {
            using var response = await Web.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, stop);
            if (!response.IsSuccessStatusCode) return null;
            await using var body = await response.Content.ReadAsStreamAsync(stop);
            var bytes = new byte[limit + 1];
            var read = 0;
            while (read < bytes.Length)
            {
                var n = await body.ReadAsync(bytes.AsMemory(read), stop);
                if (n == 0) break;
                read += n;
            }
            if (read > limit && whole) return null;
            return (bytes[..Math.Min(read, limit)], response.RequestMessage?.RequestUri ?? address);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or InvalidDataException)
        {
            // Questo indirizzo non risponde come dovrebbe: si passa al prossimo. (Il tempo scaduto invece ferma tutto.)
            return null;
        }
    }

    private static readonly Regex LinkTag = new(@"<link\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromSeconds(1));
    private static readonly Regex Attribute = new(@"\b(rel|href|sizes|type)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    /// <summary>Le icone che la pagina dichiara (<c>&lt;link rel="icon" …&gt;</c>), dalla più adatta a un tasto.</summary>
    private static List<Uri> Declared(string html, Uri page)
    {
        var found = new List<(Uri Address, int Score)>();
        foreach (Match tag in LinkTag.Matches(html))
        {
            var said = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match a in Attribute.Matches(tag.Value))
                said[a.Groups[1].Value] = WebUtility.HtmlDecode(a.Groups[2].Success ? a.Groups[2].Value : a.Groups[3].Success ? a.Groups[3].Value : a.Groups[4].Value).Trim();

            if (!said.TryGetValue("rel", out var rel) || !said.TryGetValue("href", out var href) || href.Length == 0) continue;
            var kinds = rel.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var touch = kinds.Any(k => k.StartsWith("apple-touch-icon"));
            if (!touch && !kinds.Contains("icon")) continue;

            // Le icone vettoriali qui non si sanno disegnare; un'icona scritta dentro la pagina (data:) non si segue.
            if (said.GetValueOrDefault("type", "").Contains("svg", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Uri.TryCreate(page, href, out var address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps)) continue;
            if (address.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;

            // Il lato dichiarato; quelle per la schermata del telefono sono di solito da 180, le altre piccole.
            var side = said.GetValueOrDefault("sizes", "").Split('x', 'X', ' ').Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty().Max();
            if (side == 0) side = touch ? 180 : 32;
            // Meglio grande, ma non enorme: oltre un certo peso il PNG non entrerebbe.
            found.Add((address, side > 512 ? 64 : side));
        }
        return found.OrderByDescending(f => f.Score).Select(f => f.Address).Distinct().ToList();
    }

    /// <summary>
    /// Quello che si è scaricato, come PNG. Si guarda il contenuto e non il nome: molti <c>favicon.ico</c> sono PNG.
    /// Un PNG entro i limiti passa com'è; un'icona di Windows (.ico) la disegna la shell, come per i programmi.
    /// </summary>
    private static byte[]? ToPng(byte[] bytes)
    {
        if (Side(bytes) is > 0 and var side) return side <= PngSide && bytes.Length <= PngBytes ? bytes : null;
        if (bytes.Length < 22 || bytes[0] != 0 || bytes[1] != 0 || bytes[2] != 1 || bytes[3] != 0) return null;

        // Un nome nuovo ogni volta: la shell ricorda le icone per percorso.
        var file = Path.Combine(Path.GetTempPath(), $"sidedeck-{Guid.NewGuid():N}.ico");
        try
        {
            File.WriteAllBytes(file, bytes);
            return AppIcon.Png(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Resta un file temporaneo: lo toglierà Windows.
            }
        }
    }

    /// <summary>Il lato più lungo di un PNG, letto dalla sua intestazione; 0 se non è un PNG.</summary>
    private static int Side(byte[] png)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(signature)) return 0;
        var width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
        var height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
        return width > 0 && height > 0 ? Math.Max(width, height) : 0;
    }
}
