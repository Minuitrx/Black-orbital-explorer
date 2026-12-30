using System.Text.Json;

namespace BlackOrbital.Core;

/// <summary>Dit où se trouve une faute dans un fichier JSON, en français et sans message technique.</summary>
internal static class JsonProblem
{
    /// <summary>Exemple : « erreur ligne 3, champ « raccourci » ».</summary>
    public static string InFile(JsonException e)
    {
        var line = e.LineNumber is { } n ? $"erreur ligne {n + 1}" : "erreur d'écriture";
        return Field(e) is { } field ? $"{line}, champ « {field} »" : line;
    }

    /// <summary>Pour un élément lu à part : son numéro de ligne ne correspondrait pas au fichier.</summary>
    public static string InElement(Exception e) =>
        (e as JsonException) is { } json && Field(json) is { } field
            ? $"champ « {field} » incorrect"
            : "un champ obligatoire manque ou une action est inconnue";

    private static string? Field(JsonException e) => e.Path is { Length: > 2 } path && path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : null;
}
