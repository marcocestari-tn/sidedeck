using System.Text.Json;

namespace SideDeck.Service;

/// <summary>Impostazioni scelte dall'utente dalla finestra «Impostazioni» dell'editor, uguali per tutti i dispositivi.</summary>
/// <param name="IdleScreen">Quando il PC non risponde, sul dispositivo compare un orologio al posto dei widget fermi.</param>
/// <param name="Language">La lingua dei testi, uno dei file di <c>locales</c>; senza, quella di Windows (vedi <see cref="Texts.Default"/>).</param>
public sealed record Prefs(bool IdleScreen = true, string? Language = null);

/// <summary>Conserva le impostazioni in prefs.json nella cartella dati. Se il file manca o è rovinato valgono quelle di fabbrica.</summary>
public sealed class PrefsStore
{
    private readonly string _path;
    private readonly ILogger<PrefsStore> _log;
    private readonly object _gate = new();
    private Prefs _current = new();

    /// <summary>Scatta a ogni cambio: le pagine aperte vanno avvisate.</summary>
    public event Action? Changed;

    public PrefsStore(SideDeckSettings settings, ILogger<PrefsStore> log)
    {
        _log = log;
        _path = Path.Combine(settings.DataDir!, "prefs.json");
        try
        {
            if (File.Exists(_path))
                _current = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(_path), SensorHub.Json) ?? new();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Impostazioni illeggibili: si usano quelle di fabbrica");
        }
    }

    public Prefs Current
    {
        get { lock (_gate) return _current; }
    }

    public Prefs Set(Prefs next)
    {
        lock (_gate)
        {
            if (next == _current) return _current;
            _current = next;
            try
            {
                JsonFile.Write(_path, next);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Salvataggio delle impostazioni fallito");
            }
        }
        Changed?.Invoke();
        return next;
    }
}
