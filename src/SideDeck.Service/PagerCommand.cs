namespace SideDeck;

/// <summary>
/// Cosa può chiedere il widget «Cambio pagina» di una dashboard: far passare un altro dispositivo alla pagina
/// dopo o a quella prima. Elenco chiuso: dal dispositivo arriva solo uno di questi due nomi. Quale dispositivo
/// si comanda è scritto nel layout salvato (lo sceglie l'editor), mai nel messaggio.
/// </summary>
public static class PagerCommand
{
    public const string Next = "next", Prev = "prev";

    /// <summary>Il tipo del widget nel layout.</summary>
    public const string Widget = "pager";

    /// <summary>Di quante pagine ci si sposta: una avanti, una indietro; null se il comando non è dell'elenco.</summary>
    public static int? Step(string? command) => command switch { Next => 1, Prev => -1, _ => null };
}
