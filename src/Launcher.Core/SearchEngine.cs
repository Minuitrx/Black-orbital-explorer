namespace BlackOrbital.Core;

public sealed record SearchResult(LauncherCommand Command, double Score);

/// <summary>Cherche dans les planètes, les autres scénarios et les applis.</summary>
public sealed class SearchEngine(IReadOnlyList<LauncherCommand> planets, UsageTracker usage, IReadOnlyList<LauncherCommand>? extras = null,
    WebSearch? web = null)
{
    private const double MaxUsageBonus = 12;
    private IReadOnlyList<LauncherCommand> _apps = [];

    /// <summary>Commandes posées sur l'orbite.</summary>
    public IReadOnlyList<LauncherCommand> Planets => planets;

    /// <summary>Remplace la liste des applis, quand le menu Démarrer vient d'être relu.</summary>
    public void SetApps(IReadOnlyList<LauncherCommand> apps) => _apps = apps;

    public IReadOnlyList<SearchResult> Search(string query, int limit = 7)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var found = planets.Concat(extras ?? []).Concat(_apps)
            .Select(c => new SearchResult(c, Rank(query, c)))
            .Where(r => r.Score > 0)
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Command.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
        // Toujours en dernier, et jamais à la place d'un vrai résultat.
        if (found.Count < limit && web?.For(query) is { } onWeb) found.Add(new(onWeb, 0));
        return found;
    }

    private double Rank(string query, LauncherCommand command)
    {
        // Le raccourci exact gagne toujours, même contre une appli très utilisée.
        if (command.Key.Length > 0 && FuzzyMatcher.Normalize(query) == FuzzyMatcher.Normalize(command.Key)) return 200;
        var text = Math.Max(FuzzyMatcher.Score(query, command.Key), FuzzyMatcher.Score(query, command.Name));
        if (text <= 0) return 0;
        return text + MaxUsageBonus * (1 - Math.Exp(-usage.WeightOf(command.Id) / 5));
    }
}
