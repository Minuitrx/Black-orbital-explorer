using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

public sealed record SearchResult(LauncherCommand Command, double Score);

/// <summary>Des commandes dont les noms sont déjà simplifiés pour la recherche. Une longue liste se prépare hors du fil d'affichage.</summary>
public sealed class SearchList
{
    public static readonly SearchList Empty = From([]);

    internal readonly record struct Entry(LauncherCommand Command, string Key, string Name, ulong Letters);

    internal Entry[] Entries { get; private init; } = [];
    public int Count => Entries.Length;

    public static SearchList From(IEnumerable<LauncherCommand> commands) => new()
    {
        Entries = commands.Select(c =>
        {
            string key = FuzzyMatcher.Normalize(c.Key), name = FuzzyMatcher.Normalize(c.Name);
            return new Entry(c, key, name, FuzzyMatcher.LettersOf(key) | FuzzyMatcher.LettersOf(name));
        }).ToArray()
    };
}

/// <summary>Cherche dans les planètes, les actions, les applis, les fenêtres ouvertes et les fichiers.</summary>
public sealed partial class SearchEngine(IReadOnlyList<LauncherCommand> planets, UsageTracker usage, IReadOnlyList<LauncherCommand>? extras = null,
    WebSearch? web = null)
{
    private const double MaxUsageBonus = 12;

    // À nom égal : l'appli, puis la fenêtre, puis le fichier. Sous trois lettres, trop de fichiers répondraient.
    private const double WindowWeight = .95, FileWeight = .78;
    private const int MinFileQuery = 3;

    // Sous un nom exact (100), au-dessus d'un simple début de nom (90) : l'appli « Ping Pong » reste accessible.
    private const double MachineScore = 95;

    private readonly SearchList _commands = SearchList.From(planets.Concat(extras ?? []));
    private SearchList _apps = SearchList.Empty, _windows = SearchList.Empty, _files = SearchList.Empty;

    /// <summary>Commandes posées sur l'orbite.</summary>
    public IReadOnlyList<LauncherCommand> Planets => planets;

    /// <summary>Remplace la liste des applis, quand le menu Démarrer vient d'être relu.</summary>
    public void SetApps(SearchList apps) => _apps = apps;

    /// <summary>Remplace la liste des fenêtres ouvertes.</summary>
    public void SetWindows(SearchList windows) => _windows = windows;

    /// <summary>Remplace la liste des fichiers personnels.</summary>
    public void SetFiles(SearchList files) => _files = files;

    /// <summary>Ce qu'il faut ouvrir dans une demande en toutes lettres : « spotify » pour « lance spotify » ou « ouvre-moi l'appli ». Null sans verbe.</summary>
    public static string? TargetOf(string query) => Request().Match(query) is { Success: true } match ? match.Groups["target"].Value : null;

    [GeneratedRegex(@"^\s*(lancer?|ouvre|ouvrir|d[eé]marrer?)([- ]moi)?\s+((le|la|les|mon|ma|mes)\s+|l['’])?(?<target>\S.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Request();

    public IReadOnlyList<SearchResult> Search(string query, int limit = 7)
    {
        var target = TargetOf(query);
        if ((LauncherCommand.ForTerminal(query) ?? DirectCommands.Path(target ?? query)) is { } line) return [new(line, 200)];
        var typed = FuzzyMatcher.Normalize(query);
        if (typed.Length == 0) return [];
        var letters = FuzzyMatcher.LettersOf(typed);
        // La phrase entière compte aussi : un fichier peut s'appeler « Lancer le serveur ».
        var wanted = target is null ? "" : FuzzyMatcher.Normalize(target);
        var wantedLetters = FuzzyMatcher.LettersOf(wanted);
        List<SearchResult> found = [], loose = [];
        if (DirectCommands.Machine(target ?? query) is { } machine) found.Add(new(machine, MachineScore));
        Add(_commands, 1);
        Add(_apps, 1);
        Add(_windows, WindowWeight);
        if ((target is null ? typed : wanted).Length >= MinFileQuery) Add(_files, FileWeight);

        // Des lettres éparpillées ne comptent que s'il n'y a rien de mieux : « mode » ne doit pas ramener tous les « module ».
        if (found.Count == 0) found = loose;
        // Toujours en dernier, et jamais à la place d'un vrai résultat.
        if (found.Count < limit && web?.For(query, target) is { } onWeb) found.Add(new(onWeb, 0));
        return found;

        void Add(SearchList list, double weight)
        {
            foreach (ref readonly var entry in list.Entries.AsSpan())
            {
                var (text, score) = FuzzyMatcher.MayMatch(typed, letters, entry.Letters) ? Rank(typed, entry) : default;
                if (wanted.Length > 0 && FuzzyMatcher.MayMatch(wanted, wantedLetters, entry.Letters) && Rank(wanted, entry) is var other && other.Score > score)
                    (text, score) = other;
                if (text > 0) Keep(text < FuzzyMatcher.Contained ? loose : found, entry.Command, score * weight);
            }
        }

        // Seules les meilleures lignes sont gardées, déjà dans l'ordre : trier des milliers de fichiers pour en montrer sept se verrait à 480 Hz.
        void Keep(List<SearchResult> best, LauncherCommand command, double score)
        {
            var place = best.Count;
            while (place > 0 && Before(command, score, best[place - 1])) place--;
            if (place >= limit) return;
            if (best.Count == limit) best.RemoveAt(limit - 1);
            best.Insert(place, new(command, score));
        }

        static bool Before(LauncherCommand command, double score, SearchResult other) => score != other.Score ? score > other.Score
            : string.Compare(command.Name, other.Command.Name, StringComparison.OrdinalIgnoreCase) < 0;
    }

    private (double Text, double Score) Rank(string typed, in SearchList.Entry entry)
    {
        // Le raccourci exact gagne toujours, même contre une appli très utilisée.
        if (entry.Key.Length > 0 && typed == entry.Key) return (200, 200);
        var text = Math.Max(FuzzyMatcher.ScoreNormalized(typed, entry.Key), FuzzyMatcher.ScoreNormalized(typed, entry.Name));
        return (text, text <= 0 ? 0 : text + MaxUsageBonus * (1 - Math.Exp(-usage.WeightOf(entry.Command.Id) / 5)));
    }
}
