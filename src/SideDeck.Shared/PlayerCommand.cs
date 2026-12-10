namespace SideDeck;

/// <summary>
/// Cosa può chiedere al riproduttore (Spotify) il widget «Spotify» di una dashboard. Elenco chiuso, lo stesso per
/// il servizio e per il programma di supporto: dal dispositivo arriva solo uno di questi nomi e, per «seek», il
/// punto del brano in secondi.
/// </summary>
public static class PlayerCommand
{
    public const string Toggle = "toggle", Next = "next", Previous = "previous", Shuffle = "shuffle", Repeat = "repeat", Seek = "seek", Open = "open";

    /// <summary>Il tipo del widget nel layout.</summary>
    public const string Widget = "spotify";

    /// <summary>Come si riconosce il riproduttore tra i programmi che dicono a Windows cosa stanno suonando.</summary>
    public const string App = "spotify";

    /// <summary>Cosa si apre quando il riproduttore è chiuso.</summary>
    public const string OpenAddress = "spotify:";

    public static bool Known(string? command) => command is Toggle or Next or Previous or Shuffle or Repeat or Seek or Open;
}