using System.Security.Cryptography;
using SideDeck;

/// <summary>
/// Tiene d'occhio il riproduttore (Spotify) e racconta al servizio cosa sta suonando, per il widget della dashboard.
/// Guarda una volta al secondo e parla solo quando c'è qualcosa da dire: brano cambiato, pausa, un salto in avanti
/// o indietro, la copertina nuova. Mentre il brano scorre il minuto lo fa avanzare la dashboard da sola; ogni
/// tanto qui si ridice tutto, così chi è rimasto indietro si rimette in pari.
/// </summary>
static class PlayerWatch
{
    /// <summary>Ogni quanto si ridice lo stato anche se non è cambiato niente.</summary>
    private const int RepeatMs = 10_000;

    /// <summary>Oltre questo scarto tra il minuto atteso e quello vero, qualcuno ha spostato il brano.</summary>
    private const double Jump = 1.5;

    /// <summary>Una copertina più pesante di così non si manda (il servizio non la accetterebbe).</summary>
    private const int CoverBytes = 512 * 1024;

    /// <summary>Dopo un cambio di brano la copertina può arrivare un attimo dopo il titolo: la si richiede per qualche giro.</summary>
    private const int CoverChecks = 5;

    private static readonly AutoResetEvent Wake = new(false);

    private static long _link = -1;
    private static bool _told;
    private static NowPlaying.Song? _sent;
    private static long _sentAt;
    private static string? _cover;
    private static int _coverChecks;

    public static void Start() => new Thread(Run) { IsBackground = true, Name = "PlayerWatch" }.Start();

    /// <summary>Guarda subito, senza aspettare il prossimo giro: è appena stato dato un comando.</summary>
    public static void Look() => Wake.Set();

    private static void Run()
    {
        while (true)
        {
            try
            {
                Pass();
            }
            catch (Exception)
            {
                // Qualunque cosa vada storta qui non deve fermare il programma: al prossimo giro si riprova.
            }
            Wake.WaitOne(1000);
        }
    }

    private static void Pass()
    {
        if (!Link.Connected) return;

        // Un collegamento nuovo con il servizio: non sa ancora niente, gli si ridice tutto.
        var link = Link.Generation;
        if (link != _link)
        {
            (_link, _told, _sent, _cover, _coverChecks) = (link, false, null, null, 0);
        }

        var now = Environment.TickCount64;
        var song = NowPlaying.Read(PlayerCommand.App);
        if (song is null)
        {
            if (_told && _sent is null && now - _sentAt < RepeatMs) return;
            if (!Link.Push(new { player = (object?)null })) return;
            (_told, _sent, _sentAt, _cover, _coverChecks) = (true, null, now, null, 0);
            return;
        }

        var track = _sent is null || (song.Title, song.Artist, song.Album) != (_sent.Title, _sent.Artist, _sent.Album);
        if (track) _coverChecks = CoverChecks;

        var cover = _cover;
        if (_coverChecks > 0)
        {
            _coverChecks--;
            var bytes = NowPlaying.Cover(PlayerCommand.App);
            cover = bytes is { Length: <= CoverBytes } ? Convert.ToHexString(SHA256.HashData(bytes), 0, 8).ToLowerInvariant() : null;
            // La copertina parte prima dello stato che la nomina.
            if (cover is not null && cover != _cover && !Link.Push(new { cover = Convert.ToBase64String(bytes!) })) return;
        }

        // Dove dovrebbe essere il brano se nessuno lo ha toccato (a fine brano il riproduttore resta fermo lì).
        var expected = _sent is null ? song.Position : _sent.Position + (_sent.Playing && !_sent.Still ? (now - _sentAt) / 1000.0 : 0);
        if (song.Duration > 0) expected = Math.Min(expected, song.Duration);
        var same = _sent is not null && cover == _cover && song with { Position = 0 } == _sent with { Position = 0 }
                   && Math.Abs(song.Position - expected) <= Jump && now - _sentAt < RepeatMs;
        if (same) return;

        var sent = Link.Push(new
        {
            player = new
            {
                title = song.Title,
                artist = song.Artist,
                album = song.Album,
                playing = song.Playing,
                still = song.Still,
                position = song.Position,
                duration = song.Duration,
                shuffle = song.Shuffle,
                repeat = song.Repeat,
                can = new { seek = song.CanSeek, next = song.CanNext, previous = song.CanPrevious, shuffle = song.CanShuffle, repeat = song.CanRepeat },
                cover,
            },
        });
        if (sent) (_told, _sent, _sentAt, _cover) = (true, song, now, cover);
    }
}
