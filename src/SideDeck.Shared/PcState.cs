namespace SideDeck;

/// <summary>
/// Gli stati del PC che un tasto della dashboard può seguire, per far vedere se il tocco ha avuto effetto: l'audio
/// è muto, il microfono è muto. Elenco chiuso, lo stesso per il servizio e per il programma di supporto. Ogni
/// stato ha il nome del comando multimediale che lo cambia (vedi <see cref="KeyCodes.Media"/> e
/// <see cref="ButtonAction.MediaCommand"/>): un tasto con quel comando è il tasto che lo mostra.
/// </summary>
public static class PcState
{
    /// <summary>L'audio del PC è muto (l'uscita predefinita di Windows).</summary>
    public const string Mute = "mute";

    /// <summary>Il microfono è muto (gli ingressi predefiniti di Windows).</summary>
    public const string MicMute = "micMute";

    public static readonly string[] Names = [Mute, MicMute];
}
