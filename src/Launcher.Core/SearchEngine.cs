namespace BlackOrbital.Core;

public sealed record SearchResult(LauncherCommand Command, double Score);

public sealed class SearchEngine(IReadOnlyList<LauncherCommand> commands, UsageTracker usage)
{
    private const double MaxUsageBonus = 12;

    public IReadOnlyList<LauncherCommand> Commands => commands;

    public IReadOnlyList<SearchResult> Search(string query, int limit = 7)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        return commands
            .Select(c => new SearchResult(c, Rank(query, c)))
            .Where(r => r.Score > 0)
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Command.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }

    private double Rank(string query, LauncherCommand command)
    {
        // Le raccourci exact gagne toujours, même contre une appli très utilisée.
        if (FuzzyMatcher.Normalize(query) == FuzzyMatcher.Normalize(command.Key)) return 200;
        var text = Math.Max(FuzzyMatcher.Score(query, command.Key), FuzzyMatcher.Score(query, command.Name));
        if (text <= 0) return 0;
        return text + MaxUsageBonus * (1 - Math.Exp(-usage.WeightOf(command.Id) / 5));
    }
}
