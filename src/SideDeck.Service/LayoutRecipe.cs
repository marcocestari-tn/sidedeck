using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SideDeck.Service;

/// <summary>
/// Le ricette: il layout predefinito e i contenuti di esempio dei widget nuovi (cartella Layouts).
/// Devono andare bene su qualunque PC, quindi indicano i sensori con regole (espressioni regolari su componente
/// e nome) al posto degli identificativi, che cambiano da un PC all'altro. Qui diventano widget veri: in un layout
/// ci sono solo identificativi, uno per uno, perché quello che c'è nel file è quello che l'editor mostra.
///
/// In una ricetta "sensor" è una regola (o un identificativo già noto) e diventa "sensors": tutti i sensori trovati
/// se il widget è a barre o se c'è un'operazione ("agg"), altrimenti il primo. "down", "up", "of" e "free" indicano
/// un sensore solo: il primo trovato. Una riga la cui regola non trova niente su questo PC non entra nel widget.
///
/// I testi di una ricetta (titoli, etichette, il nome della dashboard) sono chiavi dei file di lingua, scritte con
/// una chiocciola davanti ("@recipe.processor"): qui diventano testo nella lingua in uso. Una volta che una
/// dashboard è di qualcuno, quei testi sono suoi e non cambiano più con la lingua.
/// </summary>
public static class LayoutRecipe
{
    /// <summary>Legge una ricetta (un layout con le sue pagine di widget, oppure un elenco di widget) e la adatta a questo PC.</summary>
    public static JsonElement Resolve(string path, IReadOnlyList<SensorDto> catalog)
    {
        var recipe = JsonNode.Parse(File.ReadAllBytes(path))!;
        var widgets = recipe is JsonArray list ? list : recipe["pages"]!.AsArray().SelectMany(page => page!["widgets"]!.AsArray());
        foreach (var w in widgets.OfType<JsonObject>()) Widget(w, catalog);
        Translate(recipe);
        return recipe.Deserialize<JsonElement>();
    }

    /// <summary>Ogni testo che comincia con la chiocciola è una chiave dei file di lingua.</summary>
    private static void Translate(JsonNode node)
    {
        if (node is JsonArray list)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (Key(list[i]) is { } key) list[i] = Texts.T(key);
                else if (list[i] is { } child) Translate(child);
            }
        }
        else if (node is JsonObject o)
        {
            foreach (var name in o.Select(p => p.Key).ToList())
            {
                if (Key(o[name]) is { } key) o[name] = Texts.T(key);
                else if (o[name] is { } child) Translate(child);
            }
        }
    }

    private static string? Key(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var text) && text.StartsWith('@') ? text[1..] : null;

    private static void Widget(JsonObject w, IReadOnlyList<SensorDto> catalog)
    {
        var bars = w["type"]?.GetValue<string>() == "bars";
        Sensors(w, catalog, all: bars || w.ContainsKey("agg"));
        One(w, "down", catalog);
        One(w, "up", catalog);

        if (w["items"] is not JsonArray items) return;
        for (var i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i]!.AsObject();
            if (!Sensors(item, catalog, all: item.ContainsKey("agg")))
            {
                items.RemoveAt(i);
                continue;
            }
            One(item, "of", catalog);
            One(item, "free", catalog);
        }
    }

    /// <summary>
    /// "sensor" diventa "sensors"; l'operazione resta solo se i sensori sono più di uno, così il file dice sempre
    /// come si arriva al numero. Restituisce false se c'era una regola e non ha trovato niente.
    /// </summary>
    private static bool Sensors(JsonObject o, IReadOnlyList<SensorDto> catalog, bool all)
    {
        if (!o.TryGetPropertyValue("sensor", out var binding)) return true;
        var ids = Find(binding, catalog, all);
        o.Remove("sensor");
        o["sensors"] = new JsonArray(ids.Select(id => (JsonNode?)id).ToArray());
        if (ids.Count <= 1) o.Remove("agg");
        return ids.Count > 0 || binding is not JsonObject;
    }

    /// <summary>Collegamento a un sensore solo (rete, totale, parte libera): una regola diventa il primo sensore trovato.</summary>
    private static void One(JsonObject o, string key, IReadOnlyList<SensorDto> catalog)
    {
        if (o[key] is not JsonObject rule) return;
        var ids = Find(rule, catalog, all: false);
        if (ids.Count == 0) o.Remove(key);
        else o[key] = ids[0];
    }

    private static List<string> Find(JsonNode? binding, IReadOnlyList<SensorDto> catalog, bool all)
    {
        var ids = new List<string>();
        switch (binding)
        {
            // Identificativo scritto a mano: resta com'è, anche se su questo PC quel sensore non c'è.
            case JsonValue v when v.TryGetValue<string>(out var id):
                if (id.Length > 0) ids.Add(id);
                break;
            case JsonObject rule:
                var hwType = Rx(rule["hwType"]);
                var hw = Rx(rule["hw"]);
                var name = Rx(rule["name"]);
                var type = rule["type"]?.GetValue<string>();
                foreach (var s in catalog)
                {
                    if (type is not null && s.Type != type) continue;
                    if (hwType?.IsMatch(s.HwType) == false || hw?.IsMatch(s.Hw) == false || name?.IsMatch(s.Name) == false) continue;
                    ids.Add(s.Id);
                    if (!all) break;
                }
                break;
        }
        return ids;
    }

    private static Regex? Rx(JsonNode? pattern) => pattern is null ? null : new Regex(pattern.GetValue<string>(), RegexOptions.IgnoreCase);
}
