using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

public sealed record SearchResult(LauncherCommand Command, double Score);

/// <summary>Des commandes dont les noms sont déjà simplifiés pour la recherche. Une longue liste se prépare hors du fil d'affichage.</summary>
public sealed class SearchList
{
    public static readonly SearchList Empty = From([]);

    internal readonly record struct Entry(LauncherCommand Command, string Key, string Name, ulong Letters, string[] Aliases);

    internal Entry[] Entries { get; private init; } = [];
    public int Count => Entries.Length;

    public static SearchList From(IEnumerable<LauncherCommand> commands) => new()
    {
        Entries = commands.Select(c =>
        {
            string key = FuzzyMatcher.Normalize(c.Key), name = FuzzyMatcher.Normalize(c.Name);
            string[] aliases = c.Aliases.Count == 0 ? [] : [.. c.Aliases.Select(FuzzyMatcher.Normalize)];
            return new Entry(c, key, name, aliases.Aggregate(FuzzyMatcher.LettersOf(key) | FuzzyMatcher.LettersOf(name), (all, a) => all | FuzzyMatcher.LettersOf(a)), aliases);
        }).ToArray()
    };
}

/// <summary>Cherche dans les planètes, les actions, les applis, les fenêtres ouvertes et les fichiers.</summary>
public sealed partial class SearchEngine(IReadOnlyList<LauncherCommand> planets, UsageTracker usage, IReadOnlyList<LauncherCommand>? extras = null,
    WebSearch? web = null, Func<string?>? copied = null, FolderView? folders = null)
{
    private const double MaxUsageBonus = 12;

    // À nom égal : l'appli, puis la fenêtre, puis le fichier. Sous trois lettres, trop de fichiers répondraient.
    private const double WindowWeight = .95, FileWeight = .78;
    private const int MinFileQuery = 3;

    // « dev » trouve « devmgmt », mais après les noms qui montrent vraiment ces lettres.
    private const double AliasWeight = .85;

    // Sous un nom exact (100), au-dessus d'un simple début de nom (90) : l'appli « Ping Pong » reste accessible.
    internal const double DirectScore = 95;

    // Un dossier et les derniers fichiers se parcourent : ils dépassent l'écran, contrairement à une recherche.
    private const int MaxBrowsed = 500;

    private readonly SearchList _commands = SearchList.From(planets.Concat(extras ?? []));
    private readonly List<LauncherCommand> _known = [.. planets, .. extras ?? []];
    private SearchList _apps = SearchList.Empty, _windows = SearchList.Empty, _files = SearchList.Empty, _closable = SearchList.Empty, _recent = SearchList.Empty;

    /// <summary>Commandes posées sur l'orbite.</summary>
    public IReadOnlyList<LauncherCommand> Planets => planets;

    /// <summary>Remplace la liste des applis, quand le menu Démarrer vient d'être relu.</summary>
    public void SetApps(SearchList apps) => _apps = apps;

    /// <summary>Remplace la liste des fenêtres ouvertes.</summary>
    public void SetWindows(SearchList windows)
    {
        _windows = windows;
        // Pour fermer, le nom de l'appli compte autant que le titre : la fenêtre de Spotify porte celui du morceau.
        _closable = SearchList.From(windows.Entries.Select(e => e.Command with { Key = e.Command.Details?[0] ?? "" }));
    }

    /// <summary>Remplace la liste des fichiers personnels.</summary>
    public void SetFiles(SearchList files) => _files = files;

    /// <summary>Remplace la liste des derniers fichiers modifiés, du plus récent au plus ancien.</summary>
    public void SetRecent(SearchList recent) => _recent = recent;

    /// <summary>Vrai pour « recents » ou « recents pdf ».</summary>
    public static bool AsksRecent(string query) => RecentText().IsMatch(FuzzyMatcher.Normalize(query));

    [GeneratedRegex(@"^(fichiers? )?recents?(\s+(?<what>.*))?$", RegexOptions.CultureInvariant)]
    private static partial Regex RecentText();

    /// <summary>« recents pdf » : les derniers fichiers dont le nom ou le dossier contient tous ces mots. Vide si ce n'est pas demandé.</summary>
    private List<SearchResult> Latest(string typed, int limit)
    {
        var match = RecentText().Match(typed);
        if (!match.Success) return [];
        var words = match.Groups["what"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return _recent.Entries.Where(e => words.All(w => e.Name.Contains(w, StringComparison.Ordinal) || FuzzyMatcher.Normalize(e.Command.Description).Contains(w, StringComparison.Ordinal)))
            .Take(limit).Select(e => new SearchResult(e.Command, 200)).ToList();
    }

    /// <summary>Ce qu'il faut ouvrir dans une demande en toutes lettres : « spotify » pour « lance spotify » ou « ouvre-moi l'appli ». Null sans verbe.</summary>
    public static string? TargetOf(string query) => Request().Match(query) is { Success: true } match ? match.Groups["target"].Value : null;

    [GeneratedRegex(@"^\s*(lancer?|ouvre|ouvrir|d[eé]marrer?)([- ]moi)?\s+((le|la|les|mon|ma|mes)\s+|l['’])?(?<target>\S.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Request();

    /// <summary>Ce qui est cherché dans une saisie : « spotify » pour « lance spotify » comme pour « meta = spotify ». Null si c'est la saisie entière.</summary>
    public string? WantedIn(string query) => AssignmentIn(query)?.Wanted ?? TargetOf(query);

    public IReadOnlyList<SearchResult> Search(string query, int limit = 7)
    {
        if (AssignmentIn(query) is { } assignment) return Offers(assignment, limit);
        var target = TargetOf(query);
        if (LauncherCommand.ForTerminal(query) is { } line) return [new(line, 200)];
        if (DirectCommands.Path(target ?? query) is { } place) return (folders?.Rows(place, MaxBrowsed) ?? [place]).Select(c => new SearchResult(c, 200)).ToList();
        var typed = FuzzyMatcher.Normalize(query);
        if (typed.Length == 0) return [];
        if (Latest(typed, MaxBrowsed) is { Count: > 0 } latest) return latest;
        // La phrase entière compte aussi : un fichier peut s'appeler « Lancer le serveur ».
        var wanted = target is null ? "" : FuzzyMatcher.Normalize(target);
        var direct = DirectCommands.Machine(target ?? query) is { } machine ? [machine] : DirectCommands.Hash(query) is { } hash ? [hash] : DirectCommands.Note(query) is { } note ? [note]
            : web?.OnSite(query) is { } site ? [site] : DirectCommands.Tool(query) is { } tool ? [tool] : DirectCommands.Install(query) is { Count: > 0 } install ? install : DirectCommands.Volume(query);
        if (ToClose(query, limit) is { Count: > 0 } closing) return closing;
        var found = Find(typed, wanted, limit, direct, [(_commands, 1), (_apps, 1), (_windows, WindowWeight), (_files, FileWeight)]);
        // Toujours en dernier, et jamais à la place d'un vrai résultat.
        if (found.Count < limit && web?.For(query, target) is { } onWeb) found.Add(new(onWeb, 0));
        return found;
    }

    /// <summary>La planète que règle « meta = … », ou null.</summary>
    public LauncherCommand? PlanetSetBy(string query) => AssignmentIn(query) is { } change ? planets.FirstOrDefault(p => p.Key.Equals(change.Key, StringComparison.OrdinalIgnoreCase)) : null;

    private Assignment? AssignmentIn(string query) => Assignment.Parse(query, _known);

    /// <summary>Ce qu'une planète peut ouvrir. Sans rien de tapé après le signe : les applis les plus utilisées.</summary>
    private List<SearchResult> Offers(Assignment assignment, int limit)
    {
        var text = assignment.Wanted;
        if (text.Length == 0)
            return _apps.Entries.Select(e => e.Command).OrderByDescending(c => usage.WeightOf(c.Id)).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Take(limit).Select(c => Offer(c, 0)).ToList();
        // Avant le texte entre guillemets : « Copier en tant que chemin » en met aussi.
        if (DirectCommands.Path(text) is { } path) return Places(path);
        if (assignment.Text is { } typed) return [new(assignment.OfferText(typed), 200)];
        // « sign = clip » : le dernier texte copié, seul moyen d'en donner un de plusieurs lignes.
        if (text.Equals(CommandCatalog.ClipboardKey, StringComparison.OrdinalIgnoreCase) && copied?.Invoke() is { } latest) return [new(assignment.OfferText(latest), 200)];
        if (WebSearch.AddressOf(text) is { } address && address.StartsWith("https:", StringComparison.Ordinal)) return [new(assignment.Offer(text, address), 200)];
        return Find(FuzzyMatcher.Normalize(text), "", limit, [], [(_apps, 1), (_files, FileWeight)])
            .SelectMany(r => r.Command.IsFile ? Both(r.Command.Name, r.Command.Id[LauncherCommand.FilePrefix.Length..], r.Score) : [Offer(r.Command, r.Score)]).Take(limit).ToList();

        // L'emplacement tapé, puis ce qu'il contient : Tab entre dans un dossier sans quitter la phrase.
        List<SearchResult> Places(LauncherCommand typed)
        {
            var rows = new List<SearchResult>();
            foreach (var place in folders?.Rows(typed, MaxBrowsed) ?? [typed])
            {
                var target = place.Id[LauncherCommand.PathPrefix.Length..];
                var completion = place.Completion is null ? null : $"{assignment.Start} {place.Completion}";
                // Compiler et ouvrir ne sont proposés tous les deux que pour la première ligne : la liste resterait illisible.
                foreach (var offer in Both(place.Name, target, 200).Take(rows.Count == 0 ? 2 : 1)) rows.Add(new(offer.Command with { Completion = completion }, offer.Score));
            }
            return rows;
        }

        // Un projet se compile ou s'ouvre : les deux sont proposés.
        IEnumerable<SearchResult> Both(string name, string target, double score)
        {
            var open = assignment.Offer(name, target);
            if (assignment.OfferBuild(name, target) is { } build)
            {
                yield return new(build with { Aside = "Compiler" }, score);
                open = open with { Aside = "Ouvrir" };
            }
            yield return new(open, score);
        }

        SearchResult Offer(LauncherCommand c, double score) =>
            new(assignment.Offer(c.Name, c.Id[(c.IsApp ? LauncherCommand.AppPrefix : LauncherCommand.FilePrefix).Length..]), score);
    }

    /// <summary>« ferme spotify » : les fenêtres à fermer, et toutes d'un coup si l'appli en a plusieurs. Vide si rien d'ouvert ne répond.</summary>
    private List<SearchResult> ToClose(string query, int limit)
    {
        var match = ClosingRequest().Match(query);
        if (!match.Success) return [];
        var found = Find(FuzzyMatcher.Normalize(match.Groups["target"].Value), "", limit, [], [(_closable, 1)]);
        if (found.Count == 0) return [];
        var rows = found.Select(r => new SearchResult(Closing(r.Command.Name, r.Command.Description, r.Command.Id[LauncherCommand.WindowPrefix.Length..]), r.Score)).ToList();
        var same = found.Where(r => r.Command.Key.Equals(found[0].Command.Key, StringComparison.OrdinalIgnoreCase)).ToList();
        if (same.Count > 1)
        {
            rows.Insert(0, new(Closing($"Les {same.Count} fenêtres de {found[0].Command.Key}", "Toutes celles de la liste", string.Join(',', same.Select(r => r.Command.Id[LauncherCommand.WindowPrefix.Length..]))), found[0].Score));
            if (rows.Count > limit) rows.RemoveAt(limit);
        }
        return rows;

        static LauncherCommand Closing(string name, string description, string windows) => new(LauncherCommand.ClosePrefix + windows, "", name, description) { Verb = "Fermer" };
    }

    [GeneratedRegex(@"^\s*(ferme|fermer|quitte|quitter)\s+((le|la|les|mon|ma|mes)\s+|l['’])?(?<target>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex ClosingRequest();

    /// <param name="typed">Saisie entière, simplifiée.</param>
    /// <param name="wanted">Ce qui suit un verbe, simplifié, ou vide.</param>
    /// <param name="direct">Commandes déjà comprises, comme « ping srv01 », à classer parmi les autres.</param>
    private List<SearchResult> Find(string typed, string wanted, int limit, IReadOnlyList<LauncherCommand> direct, ReadOnlySpan<(SearchList List, double Weight)> lists)
    {
        ulong letters = FuzzyMatcher.LettersOf(typed), wantedLetters = FuzzyMatcher.LettersOf(wanted);
        var length = wanted.Length > 0 ? wanted.Length : typed.Length;
        List<SearchResult> found = direct.Take(limit).Select(c => new SearchResult(c, DirectScore)).ToList(), loose = [];
        foreach (var (list, weight) in lists)
        {
            if (list == _files && length < MinFileQuery) continue;
            foreach (ref readonly var entry in list.Entries.AsSpan())
            {
                var (text, score) = FuzzyMatcher.MayMatch(typed, letters, entry.Letters) ? Rank(typed, entry) : default;
                if (wanted.Length > 0 && FuzzyMatcher.MayMatch(wanted, wantedLetters, entry.Letters) && Rank(wanted, entry) is var other && other.Score > score)
                    (text, score) = other;
                if (text > 0) Keep(text < FuzzyMatcher.Contained ? loose : found, entry.Command, score * weight, limit);
            }
        }
        // Des lettres éparpillées ne comptent que s'il n'y a rien de mieux : « mode » ne doit pas ramener tous les « module ».
        return found.Count == 0 ? loose : found;

        // Seules les meilleures lignes sont gardées, déjà dans l'ordre : trier des milliers de fichiers pour en montrer sept se verrait à 480 Hz.
        static void Keep(List<SearchResult> best, LauncherCommand command, double score, int limit)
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
        // Un autre nom, comme « eventvwr », ne compte que tapé depuis son début : il ne se voit pas dans la ligne.
        foreach (var alias in entry.Aliases)
            if (alias == typed) return (200, 200);
            else if (typed.Length > 2 && alias.StartsWith(typed, StringComparison.Ordinal)) text = Math.Max(text, FuzzyMatcher.ScoreNormalized(typed, alias) * AliasWeight);
        return (text, text <= 0 ? 0 : text + MaxUsageBonus * (1 - Math.Exp(-usage.WeightOf(entry.Command.Id) / 5)));
    }
}
