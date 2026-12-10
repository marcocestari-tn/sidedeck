namespace SideDeck;

/// <summary>
/// Cosa può chiedere al PC il widget «Volume» di una dashboard. Elenco chiuso: dal dispositivo arriva solo uno di
/// questi nomi e, per «set», il livello da 0 a 100. I primi quattro hanno il nome del comando multimediale
/// corrispondente (<see cref="ButtonAction.MediaCommand"/>) e fanno la stessa strada di un tasto con quel comando.
/// </summary>
public static class VolumeCommand
{
    public const string Up = "volUp", Down = "volDown", Mute = PcState.Mute, MicMute = PcState.MicMute, Set = "set";

    /// <summary>Il tipo del widget nel layout.</summary>
    public const string Widget = "volume";

    public static bool Known(string? command) => command is Up or Down or Mute or MicMute or Set;

    /// <summary>Un livello come lo si accetta: un numero intero da 0 a 100; null se non è un numero.</summary>
    public static int? Level(System.Text.Json.JsonElement told) =>
        told.ValueKind == System.Text.Json.JsonValueKind.Number && told.TryGetDouble(out var level) && double.IsFinite(level)
            ? (int)Math.Round(Math.Clamp(level, 0, 100))
            : null;
}
