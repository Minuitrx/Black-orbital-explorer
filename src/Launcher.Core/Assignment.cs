using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>
/// « meta = spotify » : ce que la planète METACRAFT doit ouvrir. « meta + code » ajoute une étape. Une clé nouvelle crée une commande à soi.
/// </summary>
/// <param name="Key">Raccourci de la planète ou de la commande.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Add">Vrai pour ajouter une étape, faux pour remplacer celles qui existent.</param>
/// <param name="Steps">Nombre d'étapes actuelles.</param>
/// <param name="Wanted">Ce qui est cherché après le signe, vide si rien n'est encore tapé.</param>
public sealed partial record Assignment(string Key, string Name, bool Add, int Steps, string Wanted)
{
    /// <summary>Devant un texte à copier, dans une ligne proposée. Aucun chemin ni aucune adresse ne commence par un guillemet.</summary>
    public const char TextMark = '"';

    /// <summary>Devant un projet à compiler. Windows interdit ce signe dans un nom de fichier.</summary>
    public const char BuildMark = '*';

    /// <summary>La planète qui compile.</summary>
    public const string BuildKey = "build";

    // Valorant et le presse-papiers ont un comportement fixe. « clean » mesure le disque : le remplacer reste possible, mais dans le fichier.
    private static readonly string[] s_reserved = ["val", CommandCatalog.ClipboardKey, "clean"];

    /// <param name="query">Saisie.</param>
    /// <param name="known">Planètes et commandes personnelles.</param>
    public static Assignment? Parse(string query, IEnumerable<LauncherCommand> known)
    {
        var match = Sentence().Match(query);
        if (!match.Success || QueryEditor.IsFull(query)) return null;
        var key = match.Groups["key"].Value.ToLowerInvariant();
        if (s_reserved.Contains(key)) return null;
        var add = match.Groups["sign"].Value == "+";
        var current = known.FirstOrDefault(c => c.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && !c.IsLeaf);
        if (add && current is null or { IsAlone: true }) return null; // rien à compléter
        var steps = current is { IsScenario: true } ? current.Details?.Count ?? 0 : 0;
        return new(key, current?.Name ?? char.ToUpperInvariant(key[0]) + key[1..], add, steps, match.Groups["wanted"].Value.Trim());
    }

    /// <summary>Le début de la phrase, comme « meta = ».</summary>
    public string Start => $"{Key} {(Add ? '+' : '=')}";

    /// <summary>La ligne proposée pour une appli, un fichier, un dossier ou une adresse.</summary>
    public LauncherCommand Offer(string name, string target) => new($"{LauncherCommand.AssignPrefix}{(Add ? '+' : '=')}{Key}:{target}", "", name,
        Add ? $"Ajouté aux étapes de {Name}" : Steps > 0 ? $"Remplace {(Steps > 1 ? $"les {Steps} étapes" : "l’étape")} de {Name}, après confirmation" : $"« {Key} » l’ouvrira")
        { Verb = Add ? "Ajouter" : "Associer" };

    /// <summary>La ligne qui propose de compiler ce projet, pour la planète « build ». Null pour une autre planète, ou si ce chemin ne se compile pas.</summary>
    public LauncherCommand? OfferBuild(string name, string path)
    {
        if (Key != BuildKey || Add || !BuildReport.CanBuild(path)) return null;
        var offer = Offer(name, BuildMark + path);
        return Steps > 0 ? offer with { Description = $"Le compile · {offer.Description}" } : offer with { Description = "Le compile, et montre les erreurs ici" };
    }

    /// <summary>Le texte à copier dans « sign = "Cordialement" ». Null si ce n'est pas un texte entre guillemets.</summary>
    public string? Text => Wanted.Length > 1 && Wanted[0] is '"' or '«' or '“' && Wanted.Trim('"', '«', '»', '“', '”', ' ', '\u00a0') is { Length: > 0 } text ? text : null;

    /// <summary>La ligne proposée pour un texte à copier.</summary>
    public LauncherCommand OfferText(string text)
    {
        var offer = Offer(ClipboardHistory.Preview(text), TextMark + text);
        return Add || Steps > 0 ? offer : offer with { Description = $"« {Key} » copiera ce texte" };
    }

    /// <summary>
    /// Écrit une étape « open » ou « copy » dans le texte du fichier de scénarios. Les autres scénarios ne changent pas. Null si le fichier est illisible :
    /// l'écraser perdrait le travail de l'utilisateur.
    /// </summary>
    public static string? Write(string json, CommandAction.Assign change)
    {
        JsonArray list;
        try
        {
            if (JsonNode.Parse(json, documentOptions: new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) is not JsonArray array) return null;
            list = array;
            var step = change.Kind switch
            {
                AssignKind.Text => new JsonObject { ["action"] = "copy", ["text"] = change.Target },
                AssignKind.Build => new JsonObject { ["action"] = "build", ["target"] = change.Target },
                _ => new JsonObject { ["action"] = "open", ["target"] = change.Target }
            };
            var description = $"{change.Kind switch { AssignKind.Text => "Copie", AssignKind.Build => "Compile", _ => "Ouvre" }} {change.Name}";
            var scenario = list.OfType<JsonObject>().FirstOrDefault(s => s["key"] is JsonValue v && v.TryGetValue(out string? k) && change.Key.Equals(k, StringComparison.OrdinalIgnoreCase));
            if (scenario is null)
            {
                var planet = BuiltInCommands.All.FirstOrDefault(p => p.Key == change.Key);
                scenario = new JsonObject
                {
                    ["key"] = change.Key,
                    ["name"] = planet?.Name ?? char.ToUpperInvariant(change.Key[0]) + change.Key[1..],
                    ["description"] = description,
                    ["color"] = planet?.Color ?? "#3D9BFF",
                    ["glow"] = planet?.Glow ?? "#4A22E0"
                };
                list.Add((JsonNode)scenario);
            }
            if (change.Add && scenario["steps"] is JsonArray steps) steps.Add((JsonNode)step);
            else
            {
                scenario["steps"] = new JsonArray(step);
                scenario["description"] = description;
            }
        }
        catch (Exception e) when (e is JsonException or ArgumentException) // ArgumentException : une propriété écrite deux fois
        {
            return null;
        }

        using var stream = new MemoryStream();
        // Les accents restent lisibles : ce fichier est fait pour être ouvert à la main.
        using (var writer = new Utf8JsonWriter(stream, new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) list.WriteTo(writer);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [GeneratedRegex(@"^\s*(?<key>\p{L}[\p{L}\d_-]{1,23})\s*(?<sign>[=+])(?<wanted>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Sentence();
}
