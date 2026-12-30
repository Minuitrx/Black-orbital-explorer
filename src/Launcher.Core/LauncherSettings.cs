using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackOrbital.Core;

/// <summary>Réglages lus au démarrage. Les jeux ajoutés complètent la liste d'origine : Valorant ne peut pas en être retiré.</summary>
public sealed record LauncherSettings(Hotkey Hotkey, IReadOnlyList<string> Games, string? Warning)
{
    public const string DefaultJson = """
        {
          // Exemples : "Ctrl+Alt+Espace", "Alt+F2". Relance le lanceur après un changement.
          "raccourci": "Alt+Espace",

          // Noms de processus des autres jeux qui doivent mettre le lanceur en veille. Valorant y est toujours.
          "jeux": []
        }
        """;

    /// <summary>Un fichier absent ou abîmé donne les réglages d'origine et un avertissement.</summary>
    public static LauncherSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(Hotkey.Default, GameGuard.Defaults, null);
        SettingsFile? file;
        try
        {
            file = JsonSerializer.Deserialize(json, SettingsJson.Default.SettingsFile);
        }
        catch (JsonException e)
        {
            return new(Hotkey.Default, GameGuard.Defaults, $"Réglages illisibles, valeurs d'origine utilisées : {e.Message}");
        }

        var games = GameGuard.Defaults.Concat((file?.Jeux ?? []).Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g!)).ToList();
        if (file?.Raccourci is null) return new(Hotkey.Default, games, null);
        return Hotkey.TryParse(file.Raccourci, out var hotkey)
            ? new(hotkey, games, null)
            : new(Hotkey.Default, games, $"Raccourci « {file.Raccourci} » incompris, {Hotkey.Default.Label} utilisé.");
    }
}

internal sealed record SettingsFile(string? Raccourci, List<string?>? Jeux);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SettingsFile))]
internal sealed partial class SettingsJson : JsonSerializerContext;
