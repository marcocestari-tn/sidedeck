using System.Text.Json;

namespace SideDeck.Service;

/// <summary>
/// Gli stati del PC che i tasti delle dashboard seguono (audio muto, microfono muto: l'elenco è
/// <see cref="PcState"/>) e il volume, per il widget «Volume». Li racconta il programma di supporto, che gira nella
/// sessione dell'utente; qui si tengono e si passano alle pagine. Quello che arriva viene da un programma
/// dell'utente e non ci si fida: degli stati valgono solo i nomi dell'elenco, e solo «vero» o «falso»; del volume
/// solo un numero, tenuto tra 0 e 100. Tutto il resto è «non si sa».
/// </summary>
public sealed class StateHub
{
    private readonly object _gate = new();
    private Dictionary<string, bool?> _now = Unknown();
    private int? _volume;

    /// <summary>Uno stato o il volume è cambiato davvero: le pagine vanno aggiornate.</summary>
    public event Action? Changed;

    /// <summary>Gli stati di adesso, per nome: vero, falso, oppure null se non si sa (o non c'è niente da mutare).</summary>
    public IReadOnlyDictionary<string, bool?> Now
    {
        get { lock (_gate) return _now; }
    }

    /// <summary>Il volume di adesso, da 0 a 100; null se non si sa (o non c'è un'uscita audio).</summary>
    public int? Volume
    {
        get { lock (_gate) return _volume; }
    }

    /// <summary>Quello che ha raccontato il programma di supporto: gli stati (un oggetto con i nomi dell'elenco) e il volume.</summary>
    public void Set(JsonElement told, JsonElement volume)
    {
        if (told.ValueKind != JsonValueKind.Object) return;
        var next = Unknown();
        foreach (var name in PcState.Names)
        {
            if (!told.TryGetProperty(name, out var value)) continue;
            next[name] = value.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
        }
        Replace(next, VolumeCommand.Level(volume));
    }

    /// <summary>Il programma di supporto non c'è più: non si sa più niente.</summary>
    public void Clear() => Replace(Unknown(), null);

    private void Replace(Dictionary<string, bool?> next, int? volume)
    {
        lock (_gate)
        {
            // Il programma di supporto ridice tutto ogni tanto: le pagine si svegliano solo se è cambiato qualcosa.
            if (_volume == volume && PcState.Names.All(name => _now[name] == next[name])) return;
            (_now, _volume) = (next, volume);
        }
        Changed?.Invoke();
    }

    private static Dictionary<string, bool?> Unknown() => PcState.Names.ToDictionary(name => name, _ => (bool?)null);
}
