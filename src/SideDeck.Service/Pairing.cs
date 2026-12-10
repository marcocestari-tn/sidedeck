using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SideDeck.Service;

/// <summary>Un dispositivo abbinato. Del suo segreto si conserva solo l'impronta.</summary>
/// <param name="Motion">Animazioni dei widget su questo dispositivo: "on", "off" oppure niente (decide la pagina).</param>
/// <param name="Screen">Lo schermo dichiarato l'ultima volta che si è collegato: l'editor mostra la sua dashboard a questa misura anche quando è spento.</param>
public sealed record PairedDevice(string Id, string Name, string TokenHash, DateTime Created, DateTime LastSeen, string? Motion = null, Screen? Screen = null);

/// <summary>Le misure di uno schermo, in pixel della pagina.</summary>
public sealed record Screen(int W, int H, double Dpr);

/// <summary>Invito ad abbinarsi: un codice corto da scrivere a mano e uno lungo dentro il QR. Dura pochi minuti e vale una volta.</summary>
public sealed record PairingOffer(string Code, string Token, DateTime Expires);

/// <summary>
/// Chi può vedere la dashboard da fuori di questo PC. Un dispositivo entra una volta sola, con il codice
/// mostrato dall'editor (o il QR); da lì in poi si presenta con un cookie che solo lui possiede.
/// Se l'elenco non si riesce a leggere, nessuno risulta abbinato: si resta chiusi, non aperti.
/// </summary>
public sealed class DeviceStore
{
    public const string CookieName = "sidedeck_device";

    private static readonly TimeSpan OfferLife = TimeSpan.FromMinutes(5);
    private const int MaxWrongTries = 5;
    private const int MaxDevices = 50;

    private readonly string _path;
    private readonly ILogger<DeviceStore> _log;
    private readonly object _gate = new();
    private List<PairedDevice> _devices = new();
    private PairingOffer? _offer;
    private int _wrong;

    /// <summary>Scatta quando un dispositivo viene rimosso: chi tiene i suoi collegamenti li chiude.</summary>
    public event Action<string>? Revoked;

    /// <summary>Scatta quando cambiano nome o impostazioni di un dispositivo: le sue pagine aperte vanno avvisate.</summary>
    public event Action<PairedDevice>? Changed;

    public DeviceStore(SideDeckSettings settings, ILogger<DeviceStore> log)
    {
        _log = log;
        _path = Path.Combine(settings.DataDir!, "devices.json");
        try
        {
            if (File.Exists(_path))
                _devices = JsonSerializer.Deserialize<List<PairedDevice>>(File.ReadAllText(_path), SensorHub.Json) ?? new();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Elenco dei dispositivi abbinati illeggibile: vanno abbinati di nuovo");
            _devices = new();
        }
    }

    public List<PairedDevice> List()
    {
        lock (_gate) return _devices.ToList();
    }

    /// <summary>L'invito in corso, se c'è e non è scaduto.</summary>
    public PairingOffer? Offer
    {
        get
        {
            lock (_gate)
            {
                if (_offer is not null && _offer.Expires <= DateTime.UtcNow) _offer = null;
                return _offer;
            }
        }
    }

    public PairingOffer NewOffer()
    {
        var offer = new PairingOffer(
            RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"),
            Base64Url(RandomNumberGenerator.GetBytes(16)),
            DateTime.UtcNow + OfferLife);
        lock (_gate)
        {
            _offer = offer;
            _wrong = 0;
        }
        return offer;
    }

    public void CancelOffer()
    {
        lock (_gate) _offer = null;
    }

    /// <summary>
    /// Scambia il codice (o il segreto del QR) con un dispositivo abbinato. Restituisce il valore del cookie
    /// da consegnare al dispositivo, oppure il motivo del rifiuto.
    /// </summary>
    public (PairedDevice? Device, string? Cookie, string? Error) Redeem(string secret, string? name)
    {
        secret = new string((secret ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        PairedDevice device;
        string token;
        lock (_gate)
        {
            if (_offer is null || _offer.Expires <= DateTime.UtcNow)
            {
                _offer = null;
                return (null, null, "Codice scaduto: generane uno nuovo dal PC.");
            }
            // Si confrontano sempre entrambi, in tempo costante: da fuori non si capisce quale dei due era vicino.
            var ok = Same(secret, _offer.Code) | Same(secret, _offer.Token);
            if (!ok)
            {
                if (++_wrong >= MaxWrongTries)
                {
                    _offer = null;
                    return (null, null, "Troppi tentativi sbagliati: genera un nuovo codice dal PC.");
                }
                return (null, null, "Codice non valido.");
            }
            _offer = null; // vale una volta sola
            if (_devices.Count >= MaxDevices) return (null, null, "Troppi dispositivi abbinati: rimuovine qualcuno dal PC.");

            token = Base64Url(RandomNumberGenerator.GetBytes(32));
            var now = DateTime.UtcNow;
            device = new PairedDevice(Base64Url(RandomNumberGenerator.GetBytes(9)), UniqueName(CleanName(name)), Hash(token), now, now);
            _devices.Add(device);
            Save();
        }
        _log.LogInformation("Dispositivo abbinato: {Name}", device.Name);
        return (device, $"{device.Id}.{token}", null);
    }

    /// <summary>Riconosce un dispositivo dal suo cookie.</summary>
    public PairedDevice? Authenticate(string? cookie)
    {
        if (string.IsNullOrEmpty(cookie) || cookie.Length > 200) return null;
        var dot = cookie.IndexOf('.');
        if (dot <= 0) return null;
        var id = cookie[..dot];
        var hash = Hash(cookie[(dot + 1)..]);
        lock (_gate)
        {
            var i = _devices.FindIndex(d => d.Id == id);
            if (i < 0 || !Same(hash, _devices[i].TokenHash)) return null;
            // "Visto l'ultima volta" va su disco al massimo una volta l'ora: non serve più precisione.
            var now = DateTime.UtcNow;
            if (now - _devices[i].LastSeen > TimeSpan.FromHours(1))
            {
                _devices[i] = _devices[i] with { LastSeen = now };
                Save();
            }
            return _devices[i];
        }
    }

    /// <summary>
    /// Cambia nome e/o animazioni di un dispositivo (null = lascia com'è). Restituisce il dispositivo
    /// aggiornato, oppure null se non esiste. Per le animazioni vale "on", "off" o "auto".
    /// </summary>
    public PairedDevice? Update(string id, string? name, string? motion)
    {
        PairedDevice updated;
        lock (_gate)
        {
            var i = _devices.FindIndex(d => d.Id == id);
            if (i < 0) return null;
            var d = _devices[i];
            if (name is not null)
            {
                var clean = CleanName(name);
                if (clean != d.Name) d = d with { Name = UniqueName(clean, except: id) };
            }
            if (motion is not null) d = d with { Motion = motion is "on" or "off" ? motion : null };
            if (d == _devices[i]) return d;
            _devices[i] = updated = d;
            Save();
        }
        Changed?.Invoke(updated);
        return updated;
    }

    /// <summary>Annota lo schermo che un dispositivo ha appena dichiarato. Su disco va solo se è cambiato.</summary>
    public void SetScreen(string id, Screen screen)
    {
        lock (_gate)
        {
            var i = _devices.FindIndex(d => d.Id == id);
            if (i < 0 || _devices[i].Screen == screen) return;
            _devices[i] = _devices[i] with { Screen = screen };
            Save();
        }
    }

    /// <summary>
    /// Sostituisce l'elenco con quello di un backup. Le voci malformate si scartano. Chi non è più in elenco
    /// (o ci è con un'altra impronta) viene scollegato; chi resta riceve le sue impostazioni aggiornate.
    /// Restituisce quanti dispositivi sono in elenco alla fine.
    /// </summary>
    public int Replace(IEnumerable<PairedDevice> incoming)
    {
        List<PairedDevice> next = new();
        List<string> gone;
        lock (_gate)
        {
            foreach (var d in incoming)
            {
                if (next.Count >= MaxDevices) break;
                if (d is null || string.IsNullOrWhiteSpace(d.Id) || d.Id.Length > 40 || next.Any(x => x.Id == d.Id)) continue;
                if (d.TokenHash is not { Length: 64 } hash || !hash.All(Uri.IsHexDigit)) continue;
                var name = CleanName(d.Name);
                var unique = name;
                for (var n = 2; next.Any(x => x.Name == unique); n++) unique = $"{name} {n}";
                var screen = d.Screen is { W: > 0 and <= 20000, H: > 0 and <= 20000, Dpr: >= 0.5 and <= 8 } ? d.Screen : null;
                next.Add(d with { Name = unique, TokenHash = hash.ToUpperInvariant(), Motion = d.Motion is "on" or "off" ? d.Motion : null, Screen = screen });
            }
            gone = _devices.Where(old => !next.Any(x => x.Id == old.Id && x.TokenHash == old.TokenHash)).Select(old => old.Id).ToList();
            _devices = next.ToList();
            Save();
        }
        foreach (var id in gone) Revoked?.Invoke(id);
        foreach (var d in next) Changed?.Invoke(d);
        _log.LogInformation("Dispositivi ripristinati da un backup: {Count}", next.Count);
        return next.Count;
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            if (_devices.RemoveAll(d => d.Id == id) == 0) return false;
            Save();
        }
        Revoked?.Invoke(id);
        return true;
    }

    // ---------- interni ----------

    private void Save()
    {
        try
        {
            JsonFile.Write(_path, _devices);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Salvataggio dei dispositivi abbinati fallito");
        }
    }

    private static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length > 40) clean = clean[..40];
        return clean.Length == 0 ? "Dispositivo" : clean;
    }

    private string UniqueName(string name, string? except = null)
    {
        bool Free(string candidate) => _devices.All(d => d.Id == except || d.Name != candidate);
        if (Free(name)) return name;
        for (var n = 2; ; n++)
        {
            var candidate = $"{name} {n}";
            if (Free(candidate)) return candidate;
        }
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static bool Same(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
