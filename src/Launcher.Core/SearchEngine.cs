namespace BlackOrbital.Core;

public sealed record SearchResult(LauncherCommand Command, double Score);

/// <summary>Cherche dans les planètes, les actions, les applis, les fenêtres ouvertes et les fichiers.</summary>
public sealed class SearchEngine(IReadOnlyList<LauncherCommand> planets, UsageTracker usage, IReadOnlyList<LauncherCommand>? extras = null,
    WebSearch? web = null)
{
    private const double MaxUsageBonus = 12;

    // À nom égal : l'appli, puis la fenêtre, puis le fichier. Sous trois lettres, trop de fichiers répondraient.
    private const double WindowWeight = .95, FileWeight = .78;
    private const int MinFileQuery = 3;

    private readonly record struct Entry(LauncherCommand Command, string Key, string Name);

    private readonly Entry[] _commands = Prepare(planets.Concat(extras ?? []));
    private Entry[] _apps = [], _windows = [], _files = [];

    /// <summary>Commandes posées sur l'orbite.</summary>
    public IReadOnlyList<LauncherCommand> Planets => planets;

    /// <summary>Remplace la liste des applis, quand le menu Démarrer vient d'être relu.</summary>
    public void SetApps(IReadOnlyList<LauncherCommand> apps) => _apps = Prepare(apps);

    /// <summary>Remplace la liste des fenêtres ouvertes.</summary>
    public void SetWindows(IReadOnlyList<LauncherCommand> windows) => _windows = Prepare(windows);

    /// <summary>Remplace la liste des fichiers personnels.</summary>
    public void SetFiles(IReadOnlyList<LauncherCommand> files) => _files = Prepare(files);

    public IReadOnlyList<SearchResult> Search(string query, int limit = 7)
    {
        if (LauncherCommand.ForTerminal(query) is { } line) return [new(line, 200)];
        var typed = FuzzyMatcher.Normalize(query);
        if (typed.Length == 0) return [];
        List<SearchResult> found = [], loose = [];
        foreach (var entry in _commands) Add(entry, 1);
        foreach (var entry in _apps) Add(entry, 1);
        foreach (var entry in _windows) Add(entry, WindowWeight);
        if (typed.Length >= MinFileQuery) foreach (var entry in _files) Add(entry, FileWeight);

        // Des lettres éparpillées ne comptent que s'il n'y a rien de mieux : « mode » ne doit pas ramener tous les « module ».
        if (found.Count == 0) found = loose;
        found.Sort(static (a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score)
            : string.Compare(a.Command.Name, b.Command.Name, StringComparison.OrdinalIgnoreCase));
        if (found.Count > limit) found.RemoveRange(limit, found.Count - limit);
        // Toujours en dernier, et jamais à la place d'un vrai résultat.
        if (found.Count < limit && web?.For(query) is { } onWeb) found.Add(new(onWeb, 0));
        return found;

        void Add(Entry entry, double weight)
        {
            var (text, score) = Rank(typed, entry);
            if (text > 0) (text < FuzzyMatcher.Contained ? loose : found).Add(new(entry.Command, score * weight));
        }
    }

    private (double Text, double Score) Rank(string typed, Entry entry)
    {
        // Le raccourci exact gagne toujours, même contre une appli très utilisée.
        if (entry.Key.Length > 0 && typed == entry.Key) return (200, 200);
        var text = Math.Max(FuzzyMatcher.ScoreNormalized(typed, entry.Key), FuzzyMatcher.ScoreNormalized(typed, entry.Name));
        return (text, text <= 0 ? 0 : text + MaxUsageBonus * (1 - Math.Exp(-usage.WeightOf(entry.Command.Id) / 5)));
    }

    private static Entry[] Prepare(IEnumerable<LauncherCommand> commands) =>
        commands.Select(c => new Entry(c, FuzzyMatcher.Normalize(c.Key), FuzzyMatcher.Normalize(c.Name))).ToArray();
}
