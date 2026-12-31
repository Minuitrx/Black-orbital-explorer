using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackOrbital.Core;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "action")]
[JsonDerivedType(typeof(OpenStep), "open")]
[JsonDerivedType(typeof(CloseStep), "close")]
[JsonDerivedType(typeof(ScriptStep), "script")]
[JsonDerivedType(typeof(CopyStep), "copy")]
[JsonDerivedType(typeof(BuildStep), "build")]
public abstract record ScenarioStep;

/// <summary>Ouvre une appli, un dossier, un fichier ou une adresse https.</summary>
/// <param name="Target">Ce qu'il faut ouvrir.</param>
/// <param name="Args">Arguments donnés à l'appli, comme un dossier pour l'éditeur.</param>
public sealed record OpenStep(string Target, string? Args = null) : ScenarioStep;

/// <summary>Demande à une appli de se fermer proprement, sans la tuer.</summary>
public sealed record CloseStep(string Process) : ScenarioStep;

/// <summary>Lance un script PowerShell. La confirmation est demandée sauf si elle est désactivée explicitement.</summary>
public sealed record ScriptStep(string Path, bool Confirm = true) : ScenarioStep;

/// <summary>Copie un texte tout prêt, comme une signature. Il se colle ensuite avec Ctrl + V.</summary>
public sealed record CopyStep(string Text) : ScenarioStep;

/// <summary>Compile un projet et montre ses erreurs dans la planète. C'est alors la seule étape du scénario.</summary>
/// <param name="Target">Dossier du projet, projet .NET ou script.</param>
/// <param name="Command">Commande à lancer dans ce dossier. Null : devinée d'après ses fichiers.</param>
public sealed record BuildStep(string Target, string? Command = null) : ScenarioStep;

public sealed record Scenario(string Key, string Name, string? Description, string Color, string Glow, List<ScenarioStep> Steps)
{
    /// <summary>Vrai si le scénario ne fait que copier du texte.</summary>
    [JsonIgnore]
    public bool IsText => Steps.All(s => s is CopyStep);

    /// <summary>Texte à copier, une ligne par étape « copy ». Null s'il n'y en a aucune.</summary>
    [JsonIgnore]
    public string? TextToCopy => Steps.OfType<CopyStep>().ToList() is { Count: > 0 } texts ? string.Join('\n', texts.Select(t => t.Text)).ReplaceLineEndings("\r\n") : null;

    public LauncherCommand ToCommand()
    {
        var command = new LauncherCommand($"{LauncherCommand.ScenarioPrefix}{Key}", Key, Name, Description ?? "", Color, Glow);
        return IsText ? command with { Verb = "Copier" } : command;
    }
}

public sealed record ScenarioLoadResult(IReadOnlyList<Scenario> Scenarios, IReadOnlyList<string> Errors);

public static class ScenarioFile
{
    /// <summary>Garde les scénarios valides et explique chaque scénario refusé.</summary>
    public static ScenarioLoadResult Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            return new([], [$"Fichier de scénarios illisible : {JsonProblem.InFile(e)}."]);
        }

        using (document)
        {
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? ParseAll(document.RootElement)
                : new([], ["Fichier de scénarios illisible : il doit contenir une liste entre crochets."]);
        }
    }

    private static ScenarioLoadResult ParseAll(JsonElement list)
    {
        var valid = new List<Scenario>();
        var errors = new List<string>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (element, index) in list.EnumerateArray().Select((e, i) => (e, i)))
        {
            // Chaque scénario est lu séparément : une faute dans l'un ne doit pas supprimer les autres.
            Scenario? scenario = null;
            string? error;
            try
            {
                scenario = element.Deserialize(ScenarioJson.Default.Scenario);
                error = scenario is null ? "entrée vide" : Check(scenario);
            }
            catch (Exception e) when (e is JsonException or NotSupportedException)
            {
                error = JsonProblem.InElement(e);
            }
            if (error is null && !keys.Add(scenario!.Key)) error = $"le raccourci « {scenario.Key} » existe déjà";
            if (error is null) valid.Add(scenario!);
            else errors.Add($"Scénario {index + 1} ignoré : {error}.");
        }
        return new(valid, errors);
    }

    private static string? Check(Scenario s)
    {
        if (string.IsNullOrWhiteSpace(s.Key) || s.Key.Any(char.IsWhiteSpace)) return "« key » doit être un mot sans espace";
        if (string.IsNullOrWhiteSpace(s.Name)) return "« name » est vide";
        if (!IsColor(s.Color) || !IsColor(s.Glow)) return "« color » et « glow » doivent ressembler à #19FF8C";
        if (s.Steps is null || s.Steps.Count == 0) return "aucune étape";
        if (s.Steps.Count > 1 && s.Steps.Exists(t => t is BuildStep)) return "« build » doit être la seule étape";
        return s.Steps.Select(CheckStep).FirstOrDefault(e => e is not null);
    }

    private static string? CheckStep(ScenarioStep? step) => step switch
    {
        OpenStep o when string.IsNullOrWhiteSpace(o.Target) => "« target » est vide",
        OpenStep o when o.Target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) => "utilise une adresse https",
        CloseStep c when string.IsNullOrWhiteSpace(c.Process) => "« process » est vide",
        ScriptStep p when string.IsNullOrWhiteSpace(p.Path) || !p.Path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) => "« path » doit finir par .ps1",
        CopyStep t when string.IsNullOrEmpty(t.Text) => "« text » est vide",
        BuildStep b when string.IsNullOrWhiteSpace(b.Target) => "« target » est vide",
        null => "étape vide",
        _ => null
    };

    private static bool IsColor(string? c) => c is { Length: 7 } && c[0] == '#' && c.Skip(1).All(char.IsAsciiHexDigit);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, AllowOutOfOrderMetadataProperties = true)]
[JsonSerializable(typeof(Scenario))]
internal sealed partial class ScenarioJson : JsonSerializerContext;
