using SideDeck;
using Windows.Foundation;
using Windows.Media;
using Windows.Media.Control;

/// <summary>
/// Quello che un riproduttore (Spotify) sta suonando, come lo sa Windows: è la stessa fonte del riquadro che compare
/// accanto al volume. Niente account e niente rete: il riproduttore lo dichiara a Windows, e qui lo si legge.
/// Da qui passano anche i comandi (pausa, avanti, indietro, casuale, ripeti, salto a un punto), diretti a quel
/// riproduttore e non «a chi sta suonando in questo momento» come i tasti multimediali.
/// Si usa la libreria di Microsoft che descrive a .NET le interfacce di Windows (Windows.Media.Control).
/// Si può chiamare da qualunque thread che non abbia finestre. Nessun metodo lancia eccezioni.
/// </summary>
static class NowPlaying
{
    /// <summary>
    /// Quello che c'è in riproduzione in un certo momento. I tempi sono in secondi. <c>Still</c>: il programma dice
    /// «sto suonando» ma il brano non avanza (vedi <see cref="Stalled"/>).
    /// </summary>
    public sealed record Song(
        string Title, string Artist, string Album, bool Playing, bool Still, double Position, double Duration,
        bool Shuffle, string Repeat, bool CanSeek, bool CanNext, bool CanPrevious, bool CanShuffle, bool CanRepeat);

    // L'ultimo aggiornamento del tempo visto mentre suonava, per accorgersi di un brano fermo. Legge un thread solo.
    private static long _seenUpdated;
    private static double _seenPosition;
    private static bool _seenPlaying, _still;

    /// <summary>Una copertina più pesante di così non si legge.</summary>
    private const int CoverBytes = 2 * 1024 * 1024;

    /// <summary>Quanto si aspetta una risposta di Windows prima di rinunciare.</summary>
    private const int PatienceMs = 2000;

    private const int DaySeconds = 24 * 3600;

    /// <summary>
    /// Quello che sta riproducendo il programma il cui nome contiene <paramref name="app"/>; null se quel programma
    /// non è aperto o non ha niente da dire. La posizione è quella di adesso (Windows la aggiorna ogni tanto: mentre
    /// suona si aggiunge il tempo passato dall'ultimo aggiornamento).
    /// </summary>
    public static Song? Read(string app)
    {
        try
        {
            if (Session(app) is not { } session) return null;
            var properties = Wait(session.TryGetMediaPropertiesAsync());
            var timeline = session.GetTimelineProperties();
            var info = session.GetPlaybackInfo();
            if (properties is null || timeline is null || info is null) return null;

            var playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var duration = Math.Max(0, (timeline.EndTime - timeline.StartTime).TotalSeconds);
            var position = (timeline.Position - timeline.StartTime).TotalSeconds;
            var updated = timeline.LastUpdatedTime;
            var still = Stalled(playing, position, updated.UtcTicks);
            if (playing && !still)
            {
                var since = (DateTimeOffset.UtcNow - updated).TotalSeconds;
                if (since is > 0 and < DaySeconds) position += since;
            }
            if (duration > 0) position = Math.Min(position, duration);

            var can = info.Controls;
            return new Song(
                Title: properties.Title ?? "",
                Artist: properties.Artist ?? "",
                Album: properties.AlbumTitle ?? "",
                Playing: playing,
                Still: still,
                Position: Math.Max(0, position),
                Duration: duration,
                Shuffle: info.IsShuffleActive == true,
                Repeat: info.AutoRepeatMode switch
                {
                    MediaPlaybackAutoRepeatMode.Track => "track",
                    MediaPlaybackAutoRepeatMode.List => "list",
                    _ => "none",
                },
                CanSeek: can?.IsPlaybackPositionEnabled == true, CanNext: can?.IsNextEnabled == true,
                CanPrevious: can?.IsPreviousEnabled == true, CanShuffle: can?.IsShuffleEnabled == true,
                CanRepeat: can?.IsRepeatEnabled == true);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>La copertina del brano di quel programma, così come la dà (PNG o JPEG); null se non c'è.</summary>
    public static byte[]? Cover(string app)
    {
        try
        {
            if (Session(app) is not { } session) return null;
            if (Wait(session.TryGetMediaPropertiesAsync())?.Thumbnail is not { } thumbnail) return null;
            using var opened = Wait(thumbnail.OpenReadAsync());
            if (opened is null) return null;

            using var reader = opened.AsStreamForRead();
            using var bytes = new MemoryStream();
            var chunk = new byte[64 * 1024];
            while (bytes.Length <= CoverBytes)
            {
                var read = reader.Read(chunk, 0, chunk.Length);
                if (read <= 0) break;
                bytes.Write(chunk, 0, read);
            }
            return bytes.Length is > 0 and <= CoverBytes ? bytes.ToArray() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Dà un comando a quel programma (uno di <see cref="PlayerCommand"/>, tranne «apri» che non passa da qui).
    /// <paramref name="position"/> (secondi) vale solo per il salto a un punto. «Casuale» e «ripeti» passano allo
    /// stato successivo a quello di adesso. True se il programma lo ha accettato.
    /// </summary>
    public static bool Send(string app, string command, double position = 0)
    {
        try
        {
            if (Session(app) is not { } session) return false;
            switch (command)
            {
                case PlayerCommand.Toggle: return Wait(session.TryTogglePlayPauseAsync());
                case PlayerCommand.Next: return Wait(session.TrySkipNextAsync());
                case PlayerCommand.Previous: return Wait(session.TrySkipPreviousAsync());
                case PlayerCommand.Shuffle:
                    if (session.GetPlaybackInfo() is not { } shuffle) return false;
                    return Wait(session.TryChangeShuffleActiveAsync(shuffle.IsShuffleActive != true));
                case PlayerCommand.Repeat:
                    if (session.GetPlaybackInfo() is not { } repeat) return false;
                    // Niente → tutta la lista → il brano → niente: l'ordine del pulsante di Spotify.
                    return Wait(session.TryChangeAutoRepeatModeAsync(repeat.AutoRepeatMode switch
                    {
                        MediaPlaybackAutoRepeatMode.List => MediaPlaybackAutoRepeatMode.Track,
                        MediaPlaybackAutoRepeatMode.Track => MediaPlaybackAutoRepeatMode.None,
                        _ => MediaPlaybackAutoRepeatMode.List,
                    }));
                case PlayerCommand.Seek:
                    if (session.GetTimelineProperties() is not { } timeline || !double.IsFinite(position)) return false;
                    var ticks = (long)(Math.Clamp(position, 0, DaySeconds) * TimeSpan.TicksPerSecond);
                    return Wait(session.TryChangePlaybackPositionAsync(Math.Clamp(ticks, 0, Math.Max(0, timeline.EndTime.Ticks))));
                default: return false;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>I nomi dei programmi che in questo momento dichiarano qualcosa a Windows (per le prove).</summary>
    public static List<string> Apps()
    {
        try
        {
            return Sessions().Select(s => s.SourceAppUserModelId).ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary>
    /// Il programma dice «sto suonando», ma da un aggiornamento all'altro il punto del brano è rimasto lo stesso: è
    /// fermo (capita a Spotify a fine coda, o quando non riesce a far partire il brano). Finché è così il tempo non
    /// va fatto avanzare a mano, altrimenti andrebbe avanti e tornerebbe indietro a ogni aggiornamento. Si giudica
    /// solo tra due aggiornamenti presi mentre suonava: una ripresa dopo la pausa riparte dallo stesso punto.
    /// </summary>
    private static bool Stalled(bool playing, double position, long updated)
    {
        if (!playing)
        {
            (_seenPlaying, _still) = (false, false);
            return false;
        }
        if (updated != _seenUpdated || !_seenPlaying)
        {
            if (_seenPlaying) _still = Math.Abs(position - _seenPosition) < 0.05 && updated - _seenUpdated > TimeSpan.TicksPerSecond;
            (_seenPlaying, _seenUpdated, _seenPosition) = (true, updated, position);
        }
        return _still;
    }

    /// <summary>La sessione del programma il cui nome contiene <paramref name="app"/>, o null.</summary>
    private static GlobalSystemMediaTransportControlsSession? Session(string app) =>
        Sessions().FirstOrDefault(s => s.SourceAppUserModelId.Contains(app, StringComparison.OrdinalIgnoreCase));

    /// <summary>Le sessioni che i programmi hanno dichiarato a Windows in questo momento.</summary>
    private static IReadOnlyList<GlobalSystemMediaTransportControlsSession> Sessions()
    {
        try
        {
            return (_manager ??= Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()))?.GetSessions() ?? [];
        }
        catch (Exception)
        {
            // Non risponde più: alla prossima lettura lo si chiede di nuovo a Windows.
            _manager = null;
            throw;
        }
    }

    /// <summary>
    /// Chi tiene l'elenco delle sessioni. Si chiede a Windows una volta sola e resta aggiornato da sé: chiederlo a
    /// ogni lettura fa crescere la memoria di qualche kilobyte ogni volta, senza mai restituirla.
    /// </summary>
    private static GlobalSystemMediaTransportControlsSessionManager? _manager;

    /// <summary>Aspetta un'operazione di Windows e ne dà il risultato; se non finisce in tempo la annulla e dà niente.</summary>
    private static T? Wait<T>(IAsyncOperation<T> operation)
    {
        var task = operation.AsTask();
        if (task.Wait(PatienceMs)) return task.Result;
        operation.Cancel();
        return default;
    }
}
