using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SideDeck.Service;

/// <summary>
/// Cosa sta suonando il riproduttore (Spotify), per il widget «Spotify» delle dashboard. Lo racconta il programma
/// di supporto, che gira nella sessione dell'utente; qui lo si tiene, con le ultime copertine, e lo si passa alle
/// pagine. Quello che arriva viene da un programma dell'utente e non ci si fida: testi accorciati, numeri nei
/// limiti, copertina solo se è davvero un'immagine.
/// </summary>
public sealed class PlayerHub
{
    public sealed record Controls(bool Seek, bool Next, bool Previous, bool Shuffle, bool Repeat);

    /// <summary>
    /// Un brano: i tempi in secondi; <c>Still</c> dice che il riproduttore si dichiara in riproduzione ma il brano
    /// non avanza; <c>Cover</c> è l'identificativo della copertina, se c'è.
    /// </summary>
    public sealed record Song(string Title, string Artist, string Album, bool Playing, bool Still, double Position, double Duration,
        bool Shuffle, string Repeat, Controls Can, string? Cover);

    /// <summary>Un brano non dura più di così: oltre è un numero sbagliato.</summary>
    public const double MaxSeconds = 24 * 3600;

    /// <summary>Una copertina più pesante di così non si accetta.</summary>
    public const int MaxCover = 512 * 1024;

    private const int MaxText = 200;

    /// <summary>Quante copertine si tengono: quella del brano in corso e le ultime, per chi sta ancora cambiando.</summary>
    private const int Covers = 4;

    private readonly object _gate = new();
    private readonly List<(string Id, byte[] Bytes, string Type)> _covers = new();
    private Song? _song;
    private long _at;

    /// <summary>È cambiato qualcosa (o il programma di supporto ha ridetto lo stato): le pagine vanno aggiornate.</summary>
    public event Action? Changed;

    /// <summary>Il brano com'è in questo istante (il minuto avanza da solo mentre suona); null se non c'è niente.</summary>
    public Song? Now
    {
        get
        {
            lock (_gate)
            {
                if (_song is not { Playing: true, Still: false } song) return _song;
                var position = song.Position + (Environment.TickCount64 - _at) / 1000.0;
                if (song.Duration > 0) position = Math.Min(position, song.Duration);
                return song with { Position = Math.Round(position, 2) };
            }
        }
    }

    /// <summary>Lo stato raccontato dal programma di supporto: un brano, oppure null (riproduttore chiuso o vuoto).</summary>
    public void Set(JsonElement told)
    {
        Song? song = null;
        if (told.ValueKind == JsonValueKind.Object)
        {
            string Text(string name) => told.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? Clean(v.GetString()!) : "";
            bool Flag(JsonElement from, string name) => from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
            double Seconds(string name) => told.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d)
                ? Math.Round(Math.Clamp(d, 0, MaxSeconds), 2) : 0;

            var duration = Seconds("duration");
            var position = Seconds("position");
            if (duration > 0) position = Math.Min(position, duration);
            var repeat = Text("repeat") is var mode and ("track" or "list") ? mode : "none";
            var can = told.TryGetProperty("can", out var c) ? c : default;
            var cover = told.TryGetProperty("cover", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
            lock (_gate)
            {
                if (cover is not null && !_covers.Exists(known => known.Id == cover)) cover = null;
            }
            song = new Song(Text("title"), Text("artist"), Text("album"), Flag(told, "playing"), Flag(told, "still"), position, duration,
                Flag(told, "shuffle"), repeat,
                new Controls(Flag(can, "seek"), Flag(can, "next"), Flag(can, "previous"), Flag(can, "shuffle"), Flag(can, "repeat")), cover);
        }
        else if (told.ValueKind != JsonValueKind.Null)
        {
            return;
        }

        lock (_gate)
        {
            _song = song;
            _at = Environment.TickCount64;
        }
        Changed?.Invoke();
    }

    /// <summary>Il programma di supporto non c'è più: non si sa più cosa suona.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            if (_song is null) return;
            _song = null;
        }
        Changed?.Invoke();
    }

    /// <summary>Una copertina arrivata dal programma di supporto; si tiene solo se è un PNG o un JPEG di peso accettabile.</summary>
    public void AddCover(byte[] bytes)
    {
        if (bytes.Length > MaxCover || Sniff(bytes) is not { } type) return;
        var id = Convert.ToHexString(SHA256.HashData(bytes), 0, 8).ToLowerInvariant();
        lock (_gate)
        {
            _covers.RemoveAll(known => known.Id == id);
            _covers.Add((id, bytes, type));
            if (_covers.Count > Covers) _covers.RemoveAt(0);
        }
    }

    public (byte[] Bytes, string Type)? Cover(string id)
    {
        lock (_gate)
        {
            foreach (var known in _covers)
                if (known.Id == id) return (known.Bytes, known.Type);
        }
        return null;
    }

    /// <summary>Di che tipo è l'immagine, guardando com'è fatta e non come si dichiara; null se non è né PNG né JPEG.</summary>
    private static string? Sniff(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : bytes.StartsWith<byte>([0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : null;

    /// <summary>Un testo da mostrare: senza caratteri di controllo e non più lungo del dovuto.</summary>
    private static string Clean(string text)
    {
        var clean = new StringBuilder(Math.Min(text.Length, MaxText));
        foreach (var rune in text.EnumerateRunes())
        {
            if (clean.Length + rune.Utf16SequenceLength > MaxText) break;
            if (!Rune.IsControl(rune)) clean.Append(rune.ToString());
        }
        return clean.ToString().Trim();
    }
}