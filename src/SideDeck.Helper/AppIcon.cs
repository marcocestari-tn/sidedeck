using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

/// <summary>
/// L'icona di un programma, di un file, di una cartella o di un collegamento, così come la mostra Esplora file,
/// in formato PNG. Solo chiamate a Windows: l'immagine la dà la shell, il PNG si scrive qui a mano.
/// </summary>
static class AppIcon
{
    /// <summary>Oltre questo tempo si rinuncia: un disco di rete che non risponde non deve fermare chi chiama.</summary>
    private const int PatienceMs = 10_000;

    /// <summary>Le estensioni che Windows prova da solo quando si scrive un nome senza estensione, nel suo ordine.</summary>
    private static readonly string[] Extensions = [".com", ".exe", ".bat", ".lnk", ".cmd"];

    /// <summary>Le misure in cui si disegnano le icone: a una di queste si ritaglia un'icona piccola (vedi <see cref="ToPng"/>).</summary>
    private static readonly int[] IconSizes = [16, 20, 24, 32, 40, 48, 64, 72, 96, 128, 256, 512];

    /// <summary>
    /// Restituisce l'icona di <paramref name="target"/> come PNG quadrato RGBA <paramref name="size"/>×<paramref name="size"/>
    /// (più piccolo se il programma ha solo icone piccole), oppure null se non c'è niente da cui prenderla.
    /// <paramref name="target"/> è quello che si scrive per «apri programma»: un percorso (anche tra virgolette o con
    /// variabili d'ambiente) o un nome da cercare come fa «Esegui» di Windows. Per un indirizzo web è null.
    /// Si può chiamare da qualunque thread e non lancia eccezioni.
    /// </summary>
    public static byte[]? Png(string target, int size = 256)
    {
        if (string.IsNullOrWhiteSpace(target)) return null;

        // La shell di Windows va usata da un thread con COM in modalità STA: se ne dedica uno a ogni richiesta,
        // così chi chiama può stare su un thread qualunque.
        byte[]? png = null;
        var worker = new Thread(() =>
        {
            try
            {
                if (Locate(target) is { } path) png = Render(path, Math.Clamp(size, 16, 1024));
            }
            catch (Exception)
            {
                // Un'eccezione su questo thread chiuderebbe il programma: qualunque cosa vada storta, nessuna icona.
            }
        });
        worker.IsBackground = true;
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return worker.Join(PatienceMs) ? png : null;
    }

    /// <summary>
    /// Il percorso completo di quello che <paramref name="target"/> indica, se esiste. Un nome senza percorso si
    /// cerca come fa «Esegui»: cartelle di Windows, PATH, poi la chiave «App Paths» del registro.
    /// </summary>
    private static string? Locate(string target)
    {
        // «Copia come percorso» di Esplora file mette le virgolette.
        var name = Environment.ExpandEnvironmentVariables(target.Trim().Trim('"').Trim());
        if (name.Length == 0) return null;

        // Un'app dello Store non ha un percorso: la shell la conosce per nome, e ne sa l'icona.
        if (name.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase)) return name;

        // Con un percorso dentro, vale solo se è completo: così restano fuori anche gli indirizzi (http:, mailto:…).
        if (name.IndexOfAny(['\\', '/', ':']) >= 0)
            return Path.IsPathFullyQualified(name) ? Existing(name) ?? Executable(name) : null;

        // In ogni cartella prima il programma con quel nome, poi il file o la cartella che si chiama proprio così.
        foreach (var folder in SearchFolders())
            if ((Executable(Path.Combine(folder, name)) ?? Existing(Path.Combine(folder, name))) is { } found) return found;

        var exe = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe";
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = hive.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\App Paths\{exe}");
            if (key?.GetValue(null) is string registered && Existing(Environment.ExpandEnvironmentVariables(registered.Trim().Trim('"'))) is { } found)
                return found;
        }
        return null;
    }

    private static IEnumerable<string> SearchFolders()
    {
        yield return Environment.SystemDirectory;
        yield return Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var folder in path.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (folder.Trim('"') is { Length: > 0 } clean) yield return clean;
    }

    /// <summary>Il file o la cartella che c'è a quel percorso.</summary>
    private static string? Existing(string path) => File.Exists(path) || Directory.Exists(path) ? Path.GetFullPath(path) : null;

    /// <summary>Il programma che c'è a quel percorso, scritto senza estensione.</summary>
    private static string? Executable(string path)
    {
        if (Path.HasExtension(path)) return null;
        foreach (var extension in Extensions)
            if (File.Exists(path + extension)) return Path.GetFullPath(path + extension);
        return null;
    }

    /// <summary>L'icona che la shell mostra per quel percorso, già in PNG. Di un collegamento dà l'icona senza la freccetta.</summary>
    private static byte[]? Render(string path, int size)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item) != 0 || item is null) return null;

        var bitmap = IntPtr.Zero;
        try
        {
            if (item.GetImage(new SIZE { cx = size, cy = size }, IconOnly, out bitmap) != 0 || bitmap == IntPtr.Zero) return null;
            return ReadPixels(bitmap, out var width, out var height) is { } bgra ? ToPng(bgra, width, height) : null;
        }
        finally
        {
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            Marshal.ReleaseComObject(item);
        }
    }

    /// <summary>I pixel della bitmap: 4 byte l'uno (blu, verde, rosso, alfa), righe dall'alto in basso.</summary>
    private static byte[]? ReadPixels(IntPtr bitmap, out int width, out int height)
    {
        width = height = 0;
        if (GetObject(bitmap, Marshal.SizeOf<BITMAP>(), out var info) == 0 || info.bmWidth <= 0 || info.bmHeight == 0) return null;
        width = info.bmWidth;
        height = Math.Abs(info.bmHeight);

        // Altezza negativa: le righe si chiedono dall'alto in basso, comunque sia fatta la bitmap.
        var format = new BITMAPINFO { biSize = 40, biWidth = width, biHeight = -height, biPlanes = 1, biBitCount = 32 };
        var bgra = new byte[width * height * 4];
        var dc = CreateCompatibleDC(IntPtr.Zero);
        try
        {
            return GetDIBits(dc, bitmap, 0, (uint)height, bgra, ref format, 0) == height ? bgra : null;
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    /// <summary>
    /// Dai pixel della shell al PNG. L'alfa delle icone arriva già non premoltiplicato, come lo vuole il PNG.
    /// Se il programma ha solo icone piccole la shell non le ingrandisce: le lascia piccole al centro di una
    /// cornice grigia (o, da altre strade, nell'angolo in alto a sinistra di un'immagine vuota). In quei casi si
    /// ritaglia alla misura dell'icona e il PNG è più piccolo. Null se l'immagine è tutta trasparente.
    /// </summary>
    private static byte[]? ToPng(byte[] bgra, int width, int height)
    {
        // Fin dove arriva il disegno: dall'angolo in alto a sinistra, e dal centro senza contare la fascia lungo i
        // bordi, dove sta la cornice (sottile, bianca e grigia).
        var edge = Math.Max(2, width / 32);
        int corner = 0, middle = 0, colored = 0;
        bool framed = false, gray = true;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = (y * width + x) * 4;
                if (bgra[i + 3] == 0)
                {
                    colored |= bgra[i] | bgra[i + 1] | bgra[i + 2];
                    continue;
                }
                corner = Math.Max(corner, Math.Max(x, y) + 1);
                // Il lato del quadrato al centro dell'immagine che arriva fino a questo pixel.
                var reach = Math.Max(Math.Abs(2 * x + 1 - width), Math.Abs(2 * y + 1 - height)) + 1;
                if (reach <= width - 2 * edge) middle = Math.Max(middle, reach);
                else
                {
                    framed = true;
                    gray &= bgra[i] == bgra[i + 1] && bgra[i + 1] == bgra[i + 2];
                }
            }

        // Alfa tutto a zero ma con dei colori: è un'immagine senza trasparenza, tutta piena.
        var opaque = corner == 0 && colored != 0;
        if (corner == 0 && !opaque) return null;

        // Il pezzo da tenere: tutto, oppure il quadrato dell'icona piccola.
        int w = width, h = height, left = 0, top = 0;
        if (width == height && !opaque)
        {
            if (corner * 2 <= width) w = h = Math.Min(IconSize(corner), width);
            else if (framed && gray && middle > 0 && IconSize(middle) * 4 <= width * 3)
            {
                w = h = IconSize(middle);
                left = top = (width - w) / 2;
            }
        }

        // Le righe del PNG: un byte di filtro (0, nessuno) e poi rosso, verde, blu, alfa di ogni pixel.
        var lines = new byte[h * (1 + w * 4)];
        for (var y = 0; y < h; y++)
        {
            var o = y * (1 + w * 4) + 1;
            for (var x = 0; x < w; x++, o += 4)
            {
                var i = ((top + y) * width + left + x) * 4;
                var a = opaque ? (byte)255 : bgra[i + 3];
                if (a == 0) continue;
                lines[o] = bgra[i + 2];
                lines[o + 1] = bgra[i + 1];
                lines[o + 2] = bgra[i];
                lines[o + 3] = a;
            }
        }

        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(lines);

        // Larghezza, altezza, 8 bit per canale, colore di tipo 6 (RGBA); compressione, filtro e interlacciamento a 0.
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, w);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), h);
        header[8] = 8;
        header[9] = 6;

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", packed.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>La più piccola misura da icona che contiene un disegno largo <paramref name="extent"/>.</summary>
    private static int IconSize(int extent) => IconSizes.FirstOrDefault(s => s >= extent, extent);

    /// <summary>Un blocco del PNG: lunghezza, tipo, dati e CRC di tipo e dati.</summary>
    private static void Chunk(Stream png, string type, byte[] data)
    {
        var body = new byte[4 + data.Length];
        Encoding.ASCII.GetBytes(type, body);
        data.CopyTo(body, 4);

        var number = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)data.Length);
        png.Write(number);
        png.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc(body));
        png.Write(number);
    }

    private static readonly uint[] CrcTable = MakeCrcTable();

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    /// <summary>Il CRC-32 che il PNG mette in coda a ogni blocco.</summary>
    private static uint Crc(byte[] bytes)
    {
        var c = 0xFFFFFFFF;
        foreach (var b in bytes) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return ~c;
    }

    // ---- Windows ----

    /// <summary>SIIGBF_ICONONLY: l'icona, mai l'anteprima del contenuto; alla misura chiesta.</summary>
    private const int IconOnly = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAP
    {
        public int bmType;
        public int bmWidth;
        public int bmHeight;
        public int bmWidthBytes;
        public ushort bmPlanes;
        public ushort bmBitsPixel;
        public IntPtr bmBits;
    }

    /// <summary>BITMAPINFOHEADER, con in coda il posto per le tre maschere di colore che Windows può scriverci.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
        public uint mask0;
        public uint mask1;
        public uint mask2;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, int flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
    private static extern int GetObject(IntPtr handle, int size, out BITMAP info);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFO info, uint usage);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
