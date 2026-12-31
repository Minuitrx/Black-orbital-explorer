using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackOrbital.Core;

/// <summary>Réglages lus au démarrage, puis à chaque changement du fichier. Les jeux ajoutés complètent la liste d'origine : Valorant ne peut pas en être retiré.</summary>
public sealed record LauncherSettings(Hotkey Hotkey, IReadOnlyList<string> Games, string? Warning, string Search = WebSearch.DefaultTemplate,
    bool Files = true, IReadOnlyList<SearchSite>? Sites = null)
{
    public const string DefaultJson = """
        {
          // Exemples : "Ctrl+Alt+Espace", "Alt+F2". Pris en compte dès que tu enregistres et changes de fenêtre.
          "raccourci": "Alt+Espace",

          // Autres jeux qui doivent mettre le lanceur en veille, par le nom de leur .exe, comme "cs2.exe". Valorant y est toujours.
          "jeux": [],

          // Moteur de recherche, {0} est remplacé par ce que tu tapes. "" pour ne jamais proposer le web.
          "recherche": "https://www.google.com/search?q={0}",

          // Sites où chercher directement : "yt lofi" cherche sur YouTube. D'origine : yt, gh, wiki, maps, trad, learn, so.
          // Pour en ajouter : { "mdn": "https://developer.mozilla.org/fr/search?q={0}" }. "" retire un site.
          "sites": {},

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
        var (sites, wrong) = ReadSites(file?.Sites);
        if (!WebSearch.IsValid(search)) return new(Hotkey.Default, games, "« recherche » doit commencer par https:// et contenir {0}.", Files: files, Sites: sites);
        if (file?.Raccourci is null) return new(Hotkey.Default, games, wrong, search, files, sites);
        return Hotkey.TryParse(file.Raccourci, out var hotkey)
            ? new(hotkey, games, wrong, search, files, sites)
            : new(Hotkey.Default, games, $"Raccourci « {file.Raccourci} » incompris.", search, files, sites);
    }

    /// <summary>Complète les sites d'origine. Un site mal écrit est ignoré et signalé.</summary>
    private static (IReadOnlyList<SearchSite> Sites, string? Warning) ReadSites(Dictionary<string, string?>? typed)
    {
        var sites = WebSearch.DefaultSites.ToList();
        string? warning = null;
        foreach (var (key, template) in typed ?? [])
        {
            sites.RemoveAll(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(template)) continue;
            if (key.Length == 0 || key.Any(char.IsWhiteSpace) || !WebSearch.IsValid(template.Trim())) warning = $"« sites » : « {key} » doit être un mot, et son adresse commencer par https:// et contenir {{0}}.";
            else sites.Add(new(key, new Uri(template.Trim().Replace("{0}", "a", StringComparison.Ordinal)).Host, template.Trim()));
        }
        return (sites, warning);
    }

    /// <summary>
    /// Relit un fichier modifié pendant que le lanceur tourne. S'il contient une erreur, le raccourci en cours est gardé et
    /// aucun jeu ne quitte la liste : une faute de frappe ne doit jamais désactiver la veille.
    /// </summary>
    public LauncherSettings Update(string json)
    {
        var next = Parse(json);
        return next.Warning is null ? next : next with { Hotkey = Hotkey, Search = Search, Files = Files, Sites = Sites, Games = Games.Union(next.Games, StringComparer.OrdinalIgnoreCase).ToList() };
    }
}

internal sealed record SettingsFile(string? Raccourci, List<string?>? Jeux, string? Recherche, bool? Fichiers, Dictionary<string, string?>? Sites);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SettingsFile))]
internal sealed partial class SettingsJson : JsonSerializerContext;
