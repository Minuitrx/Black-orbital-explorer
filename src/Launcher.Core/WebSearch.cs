using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>
/// Propose d'ouvrir une adresse ou de chercher sur le web. Rien ne part tant que la ligne n'est pas validée.
/// </summary>
/// <param name="template">Adresse du moteur, où {0} est remplacé par la saisie. Vide : aucune recherche proposée.</param>
public sealed partial class WebSearch(string template)
{
    public const string DefaultTemplate = "https://www.google.com/search?q={0}";
    private const int MinLength = 2;

    /// <summary>Vrai si l'adresse est utilisable : chiffrée, et avec un emplacement pour la saisie.</summary>
    public static bool IsValid(string template) =>
        template.Length == 0 || template.Contains("{0}", StringComparison.Ordinal)
        && Uri.TryCreate(template.Replace("{0}", "a", StringComparison.Ordinal), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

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
    internal static string? AddressOf(string query)
    {
        if (query.Contains(' ')) return null;
        if (query.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || query.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(query, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.AbsoluteUri : null;
        return Domain().IsMatch(query) && Uri.TryCreate("https://" + query, UriKind.Absolute, out var guess) ? guess.AbsoluteUri : null;
    }

    [GeneratedRegex(@"^([a-z0-9-]+\.)+(fr|com|net|org|io|dev|gg|tv|eu|be|ch|ca|uk|de|app|ai|me|info|gouv\.fr)(:\d{2,5})?(/\S*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Domain();
}
