namespace BlackOrbital.Core;

/// <summary>
/// Décide quand le lanceur se met en veille. Il compare seulement des noms de processus :
/// il n'ouvre, ne lit et ne modifie jamais un jeu.
/// </summary>
public sealed class GameGuard(IEnumerable<string> gameProcesses)
{
    public static readonly IReadOnlyList<string> Defaults = ["VALORANT", "VALORANT-Win64-Shipping"];

    private readonly HashSet<string> _games = gameProcesses.Select(Clean).Where(g => g.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool ShouldSleep(IEnumerable<string> runningProcesses) => runningProcesses.Any(p => _games.Contains(Clean(p)));

    /// <summary>Vrai si une ligne d'arguments nomme un jeu, comme « --launch-product=valorant ».</summary>
    public bool Mentions(string arguments) =>
        Words(arguments) is var line && _games.Select(Words).Any(game => game.Trim().Length > 0 && line.Contains(game, StringComparison.OrdinalIgnoreCase));

    /// <summary>« --run "League of Legends.exe" » devient «  --run League of Legends  » : un nom en plusieurs mots se retrouve d'un bloc.</summary>
    private static string Words(string text)
    {
        var words = new string(text.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Clean);
        return $" {string.Join(' ', words)} ";
    }

    /// <summary>Nom d'un processus sans dossier ni « .exe », quelle que soit la façon dont il est écrit dans les réglages.</summary>
    private static string Clean(string name)
    {
        name = name.Trim().Trim('"').TrimEnd('.', ' ');
        name = name[(name.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
