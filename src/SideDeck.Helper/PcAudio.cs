using NAudio.CoreAudioApi;

/// <summary>
/// L'audio di Windows, per i tasti che mostrano uno stato e per il widget «Volume»: se l'uscita predefinita è muta
/// e a che volume è, se il microfono è muto, e i comandi che cambiano il volume e il muto del microfono. Si usa la
/// libreria NAudio, che parla con l'audio di Windows (Core Audio).
/// «Il microfono» sono gli ingressi predefiniti di Windows: quello generale e quello per le comunicazioni, che
/// possono essere due dispositivi diversi. Si trattano insieme: muto vuol dire tutti muti, e il comando li porta
/// tutti allo stesso valore. Si può chiamare da qualunque thread. Nessun metodo lancia eccezioni.
/// </summary>
static class PcAudio
{
    /// <summary>I ruoli con cui Windows indica un dispositivo predefinito: possono essere dispositivi diversi.</summary>
    private static readonly Role[] Roles = [Role.Console, Role.Multimedia, Role.Communications];

    /// <summary>
    /// Ogni quanto si richiede a Windows quali sono i dispositivi predefiniti. Cercarli costa una decina di
    /// millisecondi, leggerne il muto quasi niente: si cercano ogni tanto e nel mezzo si legge soltanto. Chi cambia
    /// dispositivo predefinito vede il tasto giusto entro questo tempo.
    /// </summary>
    private const int FindEveryMs = 5000;

    private static readonly object Gate = new();

    /// <summary>Chi tiene l'elenco dei dispositivi audio: si chiede a Windows una volta sola.</summary>
    private static MMDeviceEnumerator? _devices;

    // I dispositivi predefiniti trovati l'ultima volta, e quando.
    private static MMDevice? _output;
    private static readonly List<MMDevice> _mics = [];
    private static long _foundAt = long.MinValue;

    /// <summary>L'uscita audio predefinita è muta; null se non c'è un'uscita.</summary>
    public static bool? Muted()
    {
        lock (Gate)
        {
            try
            {
                Find(fresh: false);
                return _output?.AudioEndpointVolume.Mute;
            }
            catch (Exception)
            {
                Forget();
                return null;
            }
        }
    }

    /// <summary>Il volume dell'uscita audio predefinita, da 0 a 100 come lo mostra Windows; null se non c'è un'uscita.</summary>
    public static int? Level()
    {
        lock (Gate)
        {
            try
            {
                Find(fresh: false);
                return _output is null ? null : Percent(_output.AudioEndpointVolume.MasterVolumeLevelScalar);
            }
            catch (Exception)
            {
                Forget();
                return null;
            }
        }
    }

    /// <summary>
    /// Porta il volume dell'uscita predefinita a un livello da 0 a 100. Non tocca il muto: se l'audio è muto resta
    /// muto, al livello nuovo. Mentre si trascina la barra ne arrivano molti di fila: si usa l'uscita già trovata,
    /// senza cercarla ogni volta. Restituisce null se è andata, altrimenti il motivo.
    /// </summary>
    public static string? SetLevel(int level)
    {
        lock (Gate)
        {
            try
            {
                Find(fresh: false);
                if (_output is null) return "Windows non ha un'uscita audio predefinita.";
                _output.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(level, 0, 100) / 100f;
                return null;
            }
            catch (Exception ex)
            {
                Forget();
                return $"Windows non ha cambiato il volume: {ex.Message}";
            }
        }
    }

    private static int Percent(float scalar) => (int)Math.Round(Math.Clamp(scalar, 0f, 1f) * 100);

    /// <summary>Il microfono è muto (tutti gli ingressi predefiniti lo sono); null se non c'è un microfono.</summary>
    public static bool? MicMuted()
    {
        lock (Gate)
        {
            try
            {
                Find(fresh: false);
                return _mics.Count == 0 ? null : _mics.TrueForAll(mic => mic.AudioEndpointVolume.Mute);
            }
            catch (Exception)
            {
                Forget();
                return null;
            }
        }
    }

    /// <summary>
    /// Mette il muto al microfono, o lo toglie se è già muto. Si decide un valore solo e lo si dà a tutti gli
    /// ingressi predefiniti: invertendoli uno per uno, due microfoni in stati diversi resterebbero diversi.
    /// Restituisce null se è andata, altrimenti il motivo.
    /// </summary>
    public static string? ToggleMic()
    {
        lock (Gate)
        {
            try
            {
                // Un comando agisce sui microfoni di adesso, non su quelli di qualche secondo fa.
                Find(fresh: true);
                if (_mics.Count == 0) return "Windows non ha un microfono predefinito.";
                var mute = !_mics.TrueForAll(mic => mic.AudioEndpointVolume.Mute);
                foreach (var mic in _mics) mic.AudioEndpointVolume.Mute = mute;
                return null;
            }
            catch (Exception ex)
            {
                Forget();
                return $"Windows non ha cambiato il muto del microfono: {ex.Message}";
            }
        }
    }

    /// <summary>Cerca i dispositivi predefiniti, se è ora di farlo (o comunque, con <paramref name="fresh"/>).</summary>
    private static void Find(bool fresh)
    {
        var now = Environment.TickCount64;
        if (!fresh && _foundAt != long.MinValue && now - _foundAt < FindEveryMs) return;

        Release();
        _devices ??= new MMDeviceEnumerator();
        // L'uscita è quella su cui agiscono i tasti del volume e del muto.
        _output = Default(DataFlow.Render, Role.Multimedia);
        foreach (var role in Roles)
        {
            if (Default(DataFlow.Capture, role) is not { } mic) continue;
            // Lo stesso dispositivo può avere più ruoli: conta una volta sola.
            if (_mics.Exists(known => known.ID == mic.ID)) mic.Dispose();
            else _mics.Add(mic);
        }
        _foundAt = now;
    }

    private static MMDevice? Default(DataFlow flow, Role role) =>
        _devices!.HasDefaultAudioEndpoint(flow, role) ? _devices.GetDefaultAudioEndpoint(flow, role) : null;

    /// <summary>Lascia i dispositivi trovati: alla prossima lettura si cercano di nuovo.</summary>
    private static void Release()
    {
        foreach (var device in _mics.Append(_output))
        {
            try
            {
                device?.Dispose();
            }
            catch (Exception)
            {
                // Era già inservibile (scollegato).
            }
        }
        _mics.Clear();
        _output = null;
        _foundAt = long.MinValue;
    }

    /// <summary>Qualcosa è andato storto (un dispositivo scollegato): si riparte da capo, anche con l'elenco dei dispositivi.</summary>
    private static void Forget()
    {
        Release();
        try
        {
            _devices?.Dispose();
        }
        catch (Exception)
        {
            // Era già inservibile.
        }
        _devices = null;
    }
}
