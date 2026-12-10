using System.Buffers.Binary;
using System.Security.Cryptography;

namespace SideDeck.Service;

/// <summary>
/// Le immagini dei pulsanti (l'icona di un programma, o un'immagine scelta dall'utente): file PNG nella cartella
/// dei dati, ognuno con un identificativo ricavato dal suo contenuto. Nel layout c'è solo l'identificativo
/// ("image" del widget), così le dashboard restano piccole anche con molte immagini e la stessa immagine usata
/// due volte è un file solo. Entrano solo PNG piccoli: è tutto quello che un tasto può mostrare.
/// </summary>
public sealed class ImageStore
{
    public const int MaxBytes = 512 * 1024;
    private const int MaxSide = 1024;
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly string _dir;
    private readonly ILogger<ImageStore> _log;

    public ImageStore(SideDeckSettings settings, ILogger<ImageStore> log)
    {
        _dir = Path.Combine(settings.DataDir!, "images");
        _log = log;
    }

    /// <summary>Un identificativo è fatto così e in nessun altro modo: è anche il nome del file.</summary>
    public static bool ValidId(string? id) => id is { Length: 16 } && id.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private string PathOf(string id) => Path.Combine(_dir, id + ".png");

    /// <summary>Mette da parte un'immagine e ne restituisce l'identificativo; null se non è un PNG che si può accettare.</summary>
    public string? Add(ReadOnlySpan<byte> png)
    {
        if (!Acceptable(png)) return null;
        var id = Convert.ToHexString(SHA256.HashData(png), 0, 8).ToLowerInvariant();
        var path = PathOf(id);
        if (File.Exists(path)) return id;
        Directory.CreateDirectory(_dir);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, png.ToArray());
        File.Move(tmp, path, overwrite: true);
        return id;
    }

    /// <summary>Il file di un'immagine, o null se non c'è.</summary>
    public string? Find(string id) => ValidId(id) && File.Exists(PathOf(id)) ? PathOf(id) : null;

    public byte[]? Read(string id) => Find(id) is { } path ? File.ReadAllBytes(path) : null;

    /// <summary>Toglie le immagini che nessuna dashboard usa più.</summary>
    public void KeepOnly(IEnumerable<string> used)
    {
        if (!Directory.Exists(_dir)) return;
        var keep = used.ToHashSet();
        foreach (var file in Directory.EnumerateFiles(_dir))
        {
            if (keep.Contains(Path.GetFileNameWithoutExtension(file)) && file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _log.LogWarning(ex, "Immagine non più usata non cancellata: {File}", file); }
        }
    }

    /// <summary>Un PNG vero (firma e intestazione), non troppo pesante e non troppo grande.</summary>
    private static bool Acceptable(ReadOnlySpan<byte> png)
    {
        if (png.Length is < 33 or > MaxBytes || !png[..8].SequenceEqual(Signature)) return false;
        if (!png.Slice(12, 4).SequenceEqual("IHDR"u8)) return false;
        var width = BinaryPrimitives.ReadUInt32BigEndian(png.Slice(16, 4));
        var height = BinaryPrimitives.ReadUInt32BigEndian(png.Slice(20, 4));
        return width is >= 1 and <= MaxSide && height is >= 1 and <= MaxSide;
    }
}
