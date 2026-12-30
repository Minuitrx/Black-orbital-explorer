using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackOrbital.Core;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "action")]
[JsonDerivedType(typeof(OpenStep), "open")]
[JsonDerivedType(typeof(CloseStep), "close")]
[JsonDerivedType(typeof(ScriptStep), "script")]
public abstract record ScenarioStep;

/// <summary>Ouvre une appli, un dossier, un fichier ou une adresse https.</summary>
public sealed record OpenStep(string Target) : ScenarioStep;

/// <summary>Demande à une appli de se fermer proprement, sans la tuer.</summary>
public sealed record CloseStep(string Process) : ScenarioStep;

/// <summary>Lance un script PowerShell. La confirmation est demandée sauf si elle est désactivée explicitement.</summary>
public sealed record ScriptStep(string Path, bool Confirm = true) : ScenarioStep;

public sealed record Scenario(string Key, string Name, string Description, string Color, string Glow, List<ScenarioStep> Steps)
{
    public LauncherCommand ToCommand() => new($"scenario:{Key}", Key, Name, Description, Color, Glow);
}

public sealed record ScenarioLoadResult(IReadOnlyList<Scenario> Scenarios, IReadOnlyList<string> Errors);

public static class ScenarioFile
{
    /// <summary>Garde les scénarios valides et explique chaque scénario refusé.</summary>
    public static ScenarioLoadResult Parse(string json)
    {
        List<Scenario?>? raw;
        try
        {
            raw = JsonSerializer.Deserialize(json, ScenarioJson.Default.ListScenario);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return new([], [$"Fichier de scénarios illisible : {e.Message}"]);
        }

        var valid = new List<Scenario>();
        var errors = new List<string>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (scenario, index) in (raw ?? []).Select((s, i) => (s, i)))
        {
            var error = scenario is null ? "entrée vide" : Check(scenario);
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
        return s.Steps.Select(CheckStep).FirstOrDefault(e => e is not null);
    }

    private static string? CheckStep(ScenarioStep? step) => step switch
    {
        OpenStep o when string.IsNullOrWhiteSpace(o.Target) => "« target » est vide",
        OpenStep o when o.Target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) => "utilise une adresse https",
        CloseStep c when string.IsNullOrWhiteSpace(c.Process) => "« process » est vide",
        ScriptStep p when string.IsNullOrWhiteSpace(p.Path) || !p.Path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) => "« path » doit finir par .ps1",
        null => "étape vide",
        _ => null
    };

    private static bool IsColor(string? c) => c is { Length: 7 } && c[0] == '#' && c.Skip(1).All(char.IsAsciiHexDigit);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true, AllowOutOfOrderMetadataProperties = true)]
[JsonSerializable(typeof(List<Scenario>))]
internal sealed partial class ScenarioJson : JsonSerializerContext;
