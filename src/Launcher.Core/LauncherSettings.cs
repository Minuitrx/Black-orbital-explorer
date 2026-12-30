using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackOrbital.Core;

/// <summary>Réglages lus au démarrage, puis à chaque changement du fichier. Les jeux ajoutés complètent la liste d'origine : Valorant ne peut pas en être retiré.</summary>
public sealed record LauncherSettings(Hotkey Hotkey, IReadOnlyList<string> Games, string? Warning, string Search = WebSearch.DefaultTemplate,
    bool Files = true)
{
    public const string DefaultJson = """
        {
          // Exemples : "Ctrl+Alt+Espace", "Alt+F2". Pris en compte dès que tu enregistres et changes de fenêtre.
          "raccourci": "Alt+Espace",

          // Autres jeux qui doivent mettre le lanceur en veille, par le nom de leur .exe, comme "cs2.exe". Valorant y est toujours.
          "jeux": [],

          // Moteur de recherche, {0} est remplacé par ce que tu tapes. "" pour ne jamais proposer le web.
          "recherche": "https://www.google.com/search?q={0}",

          // Cherche aussi dans Bureau, Documents, Téléchargements, Images, Vidéos et Musique. Seuls les noms sont lus.
          "fichiers": true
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
            return new(Hotkey.Default, GameGuard.Defaults, $"Réglages illisibles : {JsonProblem.InFile(e)}.");
        }

        var games = GameGuard.Defaults.Concat((file?.Jeux ?? []).Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g!)).ToList();
        var files = file?.Fichiers ?? true;
        var search = file?.Recherche?.Trim() ?? WebSearch.DefaultTemplate;
        if (!WebSearch.IsValid(search)) return new(Hotkey.Default, games, "« recherche » doit commencer par https:// et contenir {0}.", Files: files);
        if (file?.Raccourci is null) return new(Hotkey.Default, games, null, search, files);
        return Hotkey.TryParse(file.Raccourci, out var hotkey)
            ? new(hotkey, games, null, search, files)
            : new(Hotkey.Default, games, $"Raccourci « {file.Raccourci} » incompris.", search, files);
    }

    /// <summary>
    /// Relit un fichier modifié pendant que le lanceur tourne. S'il contient une erreur, le raccourci en cours est gardé et
    /// aucun jeu ne quitte la liste : une faute de frappe ne doit jamais désactiver la veille.
    /// </summary>
    public LauncherSettings Update(string json)
    {
        var next = Parse(json);
        return next.Warning is null ? next : next with { Hotkey = Hotkey, Search = Search, Files = Files, Games = Games.Union(next.Games, StringComparer.OrdinalIgnoreCase).ToList() };
    }
}

internal sealed record SettingsFile(string? Raccourci, List<string?>? Jeux, string? Recherche, bool? Fichiers);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SettingsFile))]
internal sealed partial class SettingsJson : JsonSerializerContext;
