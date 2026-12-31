using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Un site où chercher directement, comme « yt lofi ».</summary>
public sealed record SearchSite(string Key, string Name, string Template);

/// <summary>
/// Propose d'ouvrir une adresse ou de chercher sur le web. Rien ne part tant que la ligne n'est pas validée.
/// </summary>
/// <param name="template">Adresse du moteur, où {0} est remplacé par la saisie. Vide : aucune recherche proposée.</param>
/// <param name="sites">Sites où chercher directement. Null : ceux d'origine.</param>
public sealed partial class WebSearch(string template, IReadOnlyList<SearchSite>? sites = null)
{
    public static readonly IReadOnlyList<SearchSite> DefaultSites =
    [
        new("yt", "YouTube", "https://www.youtube.com/results?search_query={0}"),
        new("gh", "GitHub", "https://github.com/search?type=repositories&q={0}"),
        new("wiki", "Wikipédia", "https://fr.wikipedia.org/w/index.php?search={0}"),
        new("maps", "Google Maps", "https://www.google.com/maps/search/{0}"),
        new("trad", "Google Traduction", "https://translate.google.com/?sl=auto&tl=fr&text={0}"),
        new("learn", "Microsoft Learn", "https://learn.microsoft.com/fr-fr/search/?terms={0}"),
        new("so", "Stack Overflow", "https://stackoverflow.com/search?q={0}")
    ];

    public const string DefaultTemplate = "https://www.google.com/search?q={0}";
    private const int MinLength = 2;

    /// <summary>Vrai si l'adresse est utilisable : chiffrée, et avec un emplacement pour la saisie.</summary>
    public static bool IsValid(string template) =>
        template.Length == 0 || template.Contains("{0}", StringComparison.Ordinal)
        && Uri.TryCreate(template.Replace("{0}", "a", StringComparison.Ordinal), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>« yt lofi » : la recherche sur ce site. Null si la saisie ne commence pas par un site connu.</summary>
    public LauncherCommand? OnSite(string query)
    {
        query = query.Trim();
        var space = query.IndexOf(' ');
        if (space < 1 || template.Length == 0 || QueryEditor.IsFull(query)) return null;
        if ((sites ?? DefaultSites).FirstOrDefault(s => s.Key.Equals(query[..space], StringComparison.OrdinalIgnoreCase)) is not { } site) return null;
        var wanted = query[space..].Trim();
        if (site.Key == "trad" && ToLanguage().Match(wanted) is { Success: true } to && Languages.TryGetValue(FuzzyMatcher.Normalize(to.Groups["to"].Value), out var code))
        {
            var text = wanted[..to.Index];
            return new(LauncherCommand.WebPrefix + site.Template.Replace("tl=fr", "tl=" + code, StringComparison.Ordinal).Replace("{0}", Uri.EscapeDataString(text), StringComparison.Ordinal),
                "", $"Traduire « {text} » en {to.Groups["to"].Value}", $"{site.Name}, dans ton navigateur");
        }
        return new(LauncherCommand.WebPrefix + site.Template.Replace("{0}", Uri.EscapeDataString(wanted), StringComparison.Ordinal), "", $"Chercher « {wanted} » sur {site.Name}", "Dans ton navigateur");
    }

    /// <param name="query">Saisie entière, celle qui part au moteur de recherche.</param>
    /// <param name="target">Ce qui suit le verbe dans « ouvre github.com », ou null.</param>
    public LauncherCommand? For(string query, string? target = null)
    {
        if (QueryEditor.IsFull(query)) return null; // un très long texte collé n'est pas une recherche, et une adresse coupée ne mène à rien
        query = query.Trim();
        var place = (target ?? query).Trim();
        if (AddressOf(place) is { } address) return new(LauncherCommand.WebPrefix + address, "", $"Ouvrir {place}", "Dans ton navigateur");
        if (template.Length == 0 || query.Length < MinLength) return null;
        var url = template.Replace("{0}", Uri.EscapeDataString(query), StringComparison.Ordinal);
        return new(LauncherCommand.WebPrefix + url, "", $"Chercher « {query} »", "Sur le web, dans ton navigateur");
    }

    /// <summary>« github.com/Minuitrx » ou « https://… », mais pas « rapport.txt » ni « 1.5 ».</summary>
    public static string? AddressOf(string query)
    {
        if (query.Contains(' ')) return null;
        if (query.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || query.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(query, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.AbsoluteUri : null;
        // La page d'une box ou d'un switch. Presque toujours sans chiffrement, sauf sur les ports réservés à cela.
        if (Machine().Match(query) is { Success: true } machine && machine.Groups["part"].Captures.All(p => int.Parse(p.Value) <= 255))
            return Uri.TryCreate($"{(machine.Groups["port"].Value is "443" or "8443" ? "https" : "http")}://{query}", UriKind.Absolute, out var page) ? page.AbsoluteUri : null;
        return Domain().IsMatch(query) && Uri.TryCreate("https://" + query, UriKind.Absolute, out var guess) ? guess.AbsoluteUri : null;
    }

    /// <summary>« trad bonjour en anglais » : le français reste la langue d'arrivée quand rien n'est précisé.</summary>
    private static readonly Dictionary<string, string> Languages = new()
    {
        ["anglais"] = "en", ["espagnol"] = "es", ["allemand"] = "de", ["italien"] = "it", ["portugais"] = "pt", ["neerlandais"] = "nl", ["russe"] = "ru",
        ["japonais"] = "ja", ["chinois"] = "zh-CN", ["coreen"] = "ko", ["arabe"] = "ar", ["polonais"] = "pl", ["turc"] = "tr", ["roumain"] = "ro", ["latin"] = "la"
    };

    [GeneratedRegex(@"\s+en\s+(?<to>\p{L}+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ToLanguage();

    [GeneratedRegex(@"^(?<part>\d{1,3})(\.(?<part>\d{1,3})){3}(:(?<port>\d{2,5}))?(/\S*[^\d\s]\S*|/)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Machine();

    [GeneratedRegex(@"^([a-z0-9-]+\.)+(fr|com|net|org|io|dev|gg|tv|eu|be|ch|ca|uk|de|app|ai|me|info|gouv\.fr)(:\d{2,5})?(/\S*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Domain();
}
