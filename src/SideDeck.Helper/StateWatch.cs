using SideDeck;

/// <summary>
/// Tiene d'occhio gli stati del PC che i tasti della dashboard seguono (audio muto, microfono muto: l'elenco è
/// <see cref="PcState"/>) e il volume, per il widget «Volume», e li racconta al servizio. Guarda due volte al
/// secondo, così si vede anche un muto o un volume cambiato dalla tastiera o da Windows, e parla solo quando
/// cambia qualcosa; ogni tanto ridice tutto, per chi è rimasto indietro.
/// </summary>
static class StateWatch
{
    private const int EveryMs = 500;

    /// <summary>Ogni quanto si ridice lo stato anche se non è cambiato niente.</summary>
    private const int RepeatMs = 10_000;

    private static readonly AutoResetEvent Wake = new(false);

    private static long _link = -1;
    private static (bool? Mute, bool? Mic, int? Volume)? _sent;
    private static long _sentAt;

    public static void Start() => new Thread(Run) { IsBackground = true, Name = "StateWatch" }.Start();

    /// <summary>Guarda subito, senza aspettare il prossimo giro: è appena stato premuto un tasto che può averli cambiati.</summary>
    public static void Look() => Wake.Set();

    /// <summary>Guarda adesso e ancora un paio di volte a breve: Windows può metterci un attimo a registrare il cambio.</summary>
    public static async Task LookSoon()
    {
        foreach (var wait in new[] { 60, 140, 300 })
        {
            await Task.Delay(wait);
            Look();
        }
    }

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
            Wake.WaitOne(EveryMs);
        }
    }

    private static void Pass()
    {
        if (!Link.Connected) return;

        // Un collegamento nuovo con il servizio: non sa ancora niente, gli si ridice tutto.
        var link = Link.Generation;
        if (link != _link) (_link, _sent) = (link, null);

        var now = Environment.TickCount64;
        var seen = (PcAudio.Muted(), PcAudio.MicMuted(), PcAudio.Level());
        if (_sent == seen && now - _sentAt < RepeatMs) return;

        var told = Link.Push(new { states = new Dictionary<string, bool?> { [PcState.Mute] = seen.Item1, [PcState.MicMute] = seen.Item2 }, volume = seen.Item3 });
        if (told) (_sent, _sentAt) = (seen, now);
    }
}
