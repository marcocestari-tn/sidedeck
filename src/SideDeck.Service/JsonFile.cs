using System.Text.Json;

namespace SideDeck.Service;

/// <summary>I file dei dati dell'utente (layout, dispositivi, impostazioni): JSON leggibile, scritto senza rischi.</summary>
internal static class JsonFile
{
    public static readonly JsonSerializerOptions Indented = new(SensorHub.Json) { WriteIndented = true };

    /// <summary>Scrittura in due tempi: un'interruzione a metà non lascia un file troncato.</summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Indented));
        File.Move(tmp, path, overwrite: true);
    }
}