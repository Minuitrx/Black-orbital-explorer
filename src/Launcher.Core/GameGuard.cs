namespace BlackOrbital.Core;

/// <summary>
/// Décide quand le lanceur se met en veille. Il compare seulement des noms de processus :
/// il n'ouvre, ne lit et ne modifie jamais un jeu.
/// </summary>
public sealed class GameGuard(IEnumerable<string> gameProcesses)
{
    public static readonly IReadOnlyList<string> Defaults = ["VALORANT", "VALORANT-Win64-Shipping"];

    private readonly HashSet<string> _games = gameProcesses.Select(Clean).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool ShouldSleep(IEnumerable<string> runningProcesses) => runningProcesses.Any(p => _games.Contains(Clean(p)));

    private static string Clean(string name)
    {
        name = name.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
