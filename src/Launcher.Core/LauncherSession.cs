namespace BlackOrbital.Core;

public enum SceneMode { Hidden, Orbit, Horizon }

/// <summary>Une ligne affichée à l'horizon : un résultat de recherche ou un texte copié.</summary>
/// <param name="Share">Part montrée par un trait sous la ligne, de 0 à 1.</param>
/// <param name="Aside">Repère affiché à droite tant que la ligne n'est pas choisie, comme « Masque ». Vide : rien.</param>
/// <param name="Match">Place des lettres tapées dans <paramref name="Name"/>, mises en blanc.</param>
public sealed record SceneRow(string Name, string Description, string Color, string Action, float Share = 0, string Aside = "",
    (int Start, int Length) Match = default);

/// <summary>
/// État de la scène, sans rien dessiner. Saisie vide : orbite. Saisie ou planète ouverte : horizon.
/// </summary>
/// <param name="engine">Recherche et planètes.</param>
/// <param name="usage">Compteur d'usage.</param>
/// <param name="contents">Lignes contenues dans une planète, comme l'historique du presse-papiers. Null si elle n'en contient pas.</param>
/// <param name="machine">Réponses lues sur le PC quand on les demande, comme « ip » ou « pc ». Null pour toute autre saisie.</param>
public sealed class LauncherSession(SearchEngine engine, UsageTracker usage, Func<LauncherCommand, IReadOnlyList<PlanetItem>?>? contents = null,
    Func<string, IReadOnlyList<PlanetItem>?>? machine = null)
{
    public const int MaxRows = 7;

    // Le début d'un nom vaut au moins 80, et un fichier pèse 0,78.
    private const double NamedScore = 80 * .78;
    private bool _visible, _inside;
    private IReadOnlyList<PlanetItem> _items = [];

    public IReadOnlyList<LauncherCommand> Planets => engine.Planets;
    public string Query { get; private set; } = "";

    /// <summary>La saisie telle qu'elle a été comprise : « volume 30 » pour « mets le son à 30 ».</summary>
    public string Meaning { get; private set; } = "";
    public IReadOnlyList<SearchResult> Results { get; private set; } = [];
    public LauncherCommand? Selected { get; private set; } = Favorite(engine, usage);

    /// <summary>Dernière planète choisie. C'est elle qui forme l'horizon, même quand une appli est sélectionnée.</summary>
    public LauncherCommand? SelectedPlanet { get; private set; } = Favorite(engine, usage);
    public decimal? Calculation { get; private set; }

    /// <summary>Calcul complet quand la saisie prolonge le précédent : « 54*2 » pour « *2 ». Null sinon.</summary>
    public string? Continued { get; private set; }

    /// <summary>Dernier résultat affiché, gardé en mémoire seulement.</summary>
    private decimal? _last;

    /// <summary>Réponses à copier, comme un sous-réseau. Elles prennent la place des résultats.</summary>
    private IReadOnlyList<PlanetItem> _answers = [];
    private int _answerIndex;
    private bool _fromClipboard;

    /// <summary>Texte que la touche Entrée doit copier : un calcul ou la réponse choisie. Null s'il n'y en a pas.</summary>
    public string? Answer => !_visible || _inside ? null
        : Calculation is { } value ? Calculator.FormatForCopy(value)
        : _answers.Count > 0 ? _answers[_answerIndex].Value : null;

    /// <summary>Ce que la touche Entrée doit faire de <see cref="Answer"/>.</summary>
    public ItemUse AnswerUse => Answer is not null && Calculation is null ? _answers[_answerIndex].Use : ItemUse.Copy;

    /// <summary>Couleur tapée, comme « #ff8a1f » : l'horizon la prend. Null pour garder celle de la planète.</summary>
    public Rgb? Tint { get; private set; }

    /// <summary>Couleur des boutons. Une couleur trop sombre rendrait leur texte noir illisible.</summary>
    private string Tone => Tint is { } tint && ColorAnswers.Contrast(tint, new(0, 0, 0)) > 4.5 ? ColorAnswers.Hex(tint) : SelectedPlanet?.Color ?? "#FFFFFF";

    /// <summary>
    /// Texte de la ligne choisie à montrer en entier sous la liste, s'il ne tient pas sur sa ligne : une commande, un chemin, un texte à copier. Sinon null.
    /// </summary>
    public string? Whole
    {
        get
        {
            const int longest = 1500; // plus que l'écran ne peut montrer
            var text = IsInside ? SelectedItem?.Full ?? (Selected?.Key == CommandCatalog.ClipboardKey ? SelectedItem?.Value : null)
                : _answers.Count > 0 ? _answers[_answerIndex] is { Use: ItemUse.Copy } answer && (_fromClipboard || answer.Value != answer.Name && answer.Value != $"{answer.Name} {answer.Description}") ? answer.Value : null
                : Results.Count > 0 && Selected is { IsTerminal: true } or { IsPath: true } ? Selected.Name : null;
            return text?.Length > longest ? text[..longest] : text;
        }
    }

    /// <summary>Saisie que la touche Tab met à la place : le dossier choisi, pour voir ce qu'il contient. Null pour plonger dans la planète.</summary>
    public string? Completion => _visible && !_inside && Answer is null && Results.Count > 0 ? Selected?.Completion : null;

    /// <summary>QR code de la réponse choisie, ou null.</summary>
    public QrCode? Qr => _visible && !_inside && _answers.Count > 0 ? _answers[_answerIndex].Qr : null;

    /// <summary>« 9 sur 14 » quand toutes les lignes ne tiennent pas à l'écran, sinon null.</summary>
    public string? Position
    {
        get
        {
            var (index, count) = IsInside ? (_itemIndex, _items.Count) : _answers.Count > 0 ? (_answerIndex, _answers.Count) : (ResultIndex, Results.Count);
            return count > MaxRows ? $"{index + 1} sur {count}" : null;
        }
    }

    /// <summary>Vrai quand on est dans une planète, sans recherche en cours.</summary>
    public bool IsInside => _visible && _inside;

    /// <summary>Ligne choisie dans la planète ouverte, ou null.</summary>
    public PlanetItem? SelectedItem => IsInside && _items.Count > 0 ? _items[_itemIndex] : null;
    private int _itemIndex;

    /// <summary>Lignes visibles, au plus <see cref="MaxRows"/>.</summary>
    public IReadOnlyList<SceneRow> Rows { get; private set; } = [];

    /// <summary>Ligne choisie parmi <see cref="Rows"/>, ou -1.</summary>
    public int SelectedRow { get; private set; } = -1;

    public SceneMode Mode => !_visible ? SceneMode.Hidden : _inside || Query.Trim().Length > 0 ? SceneMode.Horizon : SceneMode.Orbit;

    public void Show()
    {
        _visible = true;
        Reset();
    }

    public void Type(string query)
    {
        Query = query;
        Leave();
        var read = Understand(query);
        (Calculation, Continued, _answers, _fromClipboard, Results) = (read.Calculation, read.Continued, read.Answers, read.FromClipboard, read.Results);
        _answerIndex = 0;
        // De « #ff8 » à « #ff8a1f », deux lettres ne forment pas une couleur : la teinte reste, sinon l'horizon clignoterait.
        Tint = _fromClipboard ? null : ColorAnswers.Read(Meaning) ?? (Tint is { } tint && ColorAnswers.IsUnfinished(query) ? tint : null);
        if (Results.Count > 0) Choose(Results[0].Command);
        else if (Query.Trim().Length == 0) Selected = SelectedPlanet;
        // L'horizon est celui de la planète qu'on règle.
        if (engine.PlanetSetBy(query) is { } planet) SelectedPlanet = planet;
        UpdateRows();
    }

    /// <summary>Ce qu'une saisie donne : un calcul, des réponses, ou des résultats.</summary>
    private readonly record struct Reading(decimal? Calculation, IReadOnlyList<PlanetItem> Answers, bool FromClipboard, IReadOnlyList<SearchResult> Results, string? Continued = null)
    {
        /// <summary>Vrai si la saisie a été comprise telle quelle : il n'y a pas de phrase à traduire.</summary>
        public bool IsDirect => HasAnswer || Results.Count > 0 && Results[0].Score >= SearchEngine.DirectScore;
        public bool HasAnswer => Calculation is not null || Answers.Count > 0;
    }

    private Reading Read(string query, bool search = true)
    {
        if (Continue(query) is { } longer && Calculator.TryEvaluate(longer, out var next)) return new(next, [], false, [], longer);
        if (Calculator.TryEvaluate(query, out var value)) return new(value, [], false, []);
        var copied = InClipboard(query);
        var answers = machine?.Invoke(query) ?? copied ?? QuickAnswers.For(query);
        if (answers.Count == 0 && !search) answers = Glossary.For(query) ?? []; // « c'est quoi un vlan »
        return new(null, answers, copied is not null, search && answers.Count == 0 ? engine.Search(query, MaxRows) : []);
    }

    /// <summary>« *2 » après un résultat de 54 : « 54*2 ». Un « - » reste le signe d'un nombre négatif.</summary>
    private string? Continue(string query) => _last is not { } last || query.TrimStart() is not ['*' or '/' or '+' or '^' or '×' or '÷', _, ..] rest ? null
        : last < 0 ? $"({Calculator.FormatForCopy(last)}){rest.TrimEnd()}" : Calculator.FormatForCopy(last) + rest.TrimEnd();

    /// <summary>Lit la saisie telle quelle, puis comme une phrase si elle ne dit rien de précis. Ce qui a été compris reste dans <see cref="Meaning"/>.</summary>
    private Reading Understand(string query)
    {
        Meaning = query;
        var typed = Read(query);
        if (typed.IsDirect || query.Trim().Length == 0) return typed;
        // Un nom qui commence comme la saisie passe avant toute phrase : « google chr » veut Google Chrome, pas une recherche.
        var named = typed.Results.Where(r => !r.Command.IsWeb && r.Score >= NamedScore).ToList();
        foreach (var (other, web, question) in Phrases.Read(query))
        {
            var read = Read(other, !question);
            if (!web && !read.HasAnswer && (question || !read.Results.Any(r => !r.Command.IsWeb || r.Score > 0))) continue;
            if (read.HasAnswer && named.Count > 0) break;
            Meaning = other;
            if (read.HasAnswer) return read;
            // Une demande de page web garde une seule ligne web. Sinon, la recherche de la phrase entière reste en dernier.
            var found = read.Results.Where(r => !r.Command.IsWeb || r.Score > 0 || web).ToList();
            if (web && found.FindIndex(r => r.Command.IsWeb) is >= 0 and var first) found.RemoveAll(r => r.Command.IsWeb && r != found[first]);
            return read with { Results = named.Concat(found).Concat(web ? [] : typed.Results).DistinctBy(r => r.Command.Id).Take(Math.Max(MaxRows, read.Results.Count)).ToList() };
        }
        // Un mot du métier tapé seul. Une appli, un fichier ou une page de réglages qui porte ce nom passe avant.
        return !typed.Results.Any(r => !r.Command.IsWeb && r.Score >= FuzzyMatcher.WordStart) && (Glossary.For(query) ?? Recipes.For(query)) is { } known ? new(null, known, false, []) : typed;
    }

    /// <summary>Déplace la sélection, en boucle, dans la planète ouverte, les résultats ou autour de l'orbite.</summary>
    public void Move(int step)
    {
        if (_inside && _items.Count > 0)
        {
            _itemIndex = Loop(_itemIndex + step, _items.Count);
            UpdateRows();
            return;
        }
        if (_answers.Count > 0)
        {
            _answerIndex = Loop(_answerIndex + step, _answers.Count);
            UpdateRows();
            return;
        }
        var list = Query.Trim().Length > 0 ? Results.Select(r => r.Command).ToList() : engine.Planets;
        if (list.Count == 0) return;
        var index = 0;
        for (var i = 0; i < list.Count; i++) if (list[i] == Selected) index = i;
        Choose(list[Loop(index + step, list.Count)]);
        if (_inside) Enter();
        UpdateRows();
    }

    /// <summary>Place de la ligne choisie parmi tous les résultats, ou -1.</summary>
    private int ResultIndex
    {
        get
        {
            for (var i = 0; i < Results.Count; i++) if (Results[i].Command == Selected) return i;
            return -1;
        }
    }

    /// <summary>Avance ou recule d'un écran dans une longue liste, et s'arrête au bout. Ailleurs, ne fait rien.</summary>
    public void Page(int direction)
    {
        var (index, count) = _inside ? (_itemIndex, _items.Count) : _answers.Count > 0 ? (_answerIndex, _answers.Count) : (ResultIndex, Results.Count);
        if (count == 0) return;
        index = Math.Clamp(index + direction * MaxRows, 0, count - 1);
        if (_inside) _itemIndex = index;
        else if (_answers.Count > 0) _answerIndex = index;
        else Choose(Results[index].Command);
        UpdateRows();
    }

    /// <summary>Plonge dans la planète choisie. Une appli ou une action n'a rien à explorer.</summary>
    public void Enter()
    {
        if (!_visible || Selected is null || Selected.IsLeaf) return;
        ClearQuery();
        _inside = true;
        _items = contents?.Invoke(Selected) ?? [];
        _itemIndex = 0;
        UpdateRows();
    }

    /// <summary>Relit le contenu de la planète ouverte, ou la recherche en cours, quand une mesure ou une liste vient d'arriver. Faux s'il n'y a rien à relire.</summary>
    public bool Refresh()
    {
        if (_visible && !_inside && Query.Trim().Length > 0 && Calculation is null && _answers.Count == 0) return SearchAgain();
        if (!IsInside || Selected is null) return false;
        var chosen = SelectedItem;
        _items = contents?.Invoke(Selected) ?? [];
        // La ligne choisie reste choisie, même si de nouvelles lignes arrivent avant elle.
        for (var i = 0; i < _items.Count; i++)
            if (chosen is { Value.Length: > 0 } && _items[i].Value == chosen.Value && _items[i].Name == chosen.Name) _itemIndex = i;
        _itemIndex = Math.Clamp(_itemIndex, 0, Math.Max(0, _items.Count - 1));
        UpdateRows();
        return true;
    }

    private bool SearchAgain()
    {
        var before = Results;
        var read = Understand(Query);
        if (read.HasAnswer) return false; // la saisie n'a pas changé : une réponse à la place des lignes surprendrait
        Results = read.Results;
        if (Results.SequenceEqual(before)) return false;
        // La ligne choisie le reste : Entrée ne doit pas lancer autre chose que ce qui était affiché. Sauf la recherche web, faute de mieux.
        if (Results.Count > 0 && (Selected is null or { IsWeb: true } || Results.All(r => r.Command != Selected))) Choose(Results[0].Command);
        UpdateRows();
        return true;
    }

    /// <summary>Choisit une commande précise, comme un clic. Garde la saisie et le mode en cours.</summary>
    public void Select(LauncherCommand command)
    {
        Choose(command);
        UpdateRows();
    }

    /// <summary>Choisit une ligne visible. Retourne vrai si elle l'était déjà : un second clic la valide.</summary>
    public bool SelectRow(int row)
    {
        if (row < 0 || row >= Rows.Count) return false;
        if (row == SelectedRow) return true;
        if (_inside) _itemIndex += row - SelectedRow;
        else if (_answers.Count > 0) _answerIndex += row - SelectedRow;
        else Choose(Results[Math.Max(ResultIndex, 0) - Math.Max(SelectedRow, 0) + row].Command);
        UpdateRows();
        return false;
    }

    /// <summary>Ferme tout de suite, quel que soit le mode : perte de focus ou jeu qui démarre.</summary>
    public void Hide()
    {
        _visible = false;
        Reset();
    }

    /// <summary>Horizon vers orbite, puis orbite vers fermé.</summary>
    public void Escape()
    {
        if (Mode == SceneMode.Horizon) Reset();
        else _visible = false;
    }

    /// <summary>
    /// Valide la sélection et ferme la scène. Retourne null s'il n'y a rien à lancer. Une planète qui contient des textes s'ouvre d'abord.
    /// </summary>
    public LauncherCommand? Launch()
    {
        if (!_visible || Selected is null || Answer is not null) return null;
        if (Query.Trim().Length > 0 && Results.Count == 0) return null;
        if (contents?.Invoke(Selected) is not null)
        {
            if (!_inside)
            {
                Enter();
                return null;
            }
            if (_items.Count == 0 || _items[_itemIndex].Value.Length == 0) return null;
        }
        if (Selected.IsCounted) usage.Record(Selected.Id);
        _visible = false;
        return Selected;
    }

    /// <summary>« clip facture » : les textes copiés qui contiennent tous ces mots. Null si ce n'est pas demandé, ou si rien n'y répond.</summary>
    private List<PlanetItem>? InClipboard(string query)
    {
        const int searched = 2000; // le début d'un très long texte suffit, à chaque lettre tapée
        const string key = CommandCatalog.ClipboardKey + " ";
        if (!query.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return null;
        var words = FuzzyMatcher.Normalize(query[key.Length..]).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || engine.Planets.FirstOrDefault(p => p.Key == CommandCatalog.ClipboardKey) is not { } planet) return null;
        var found = (contents?.Invoke(planet) ?? []).Where(i =>
        {
            var text = FuzzyMatcher.Normalize(i.Value.Length > searched ? i.Value[..searched] : i.Value);
            return words.All(w => text.Contains(w, StringComparison.Ordinal));
        }).Select(i => i with { Description = "" }).ToList();
        return found.Count > 0 ? found : null;
    }

    private void Choose(LauncherCommand command)
    {
        Selected = command;
        if (engine.Planets.Contains(command)) SelectedPlanet = command;
    }

    private void ClearQuery()
    {
        Query = Meaning = "";
        Results = [];
        _answers = [];
        _fromClipboard = false;
        Tint = null;
        _answerIndex = 0;
        _last = Calculation ?? _last;
        (Calculation, Continued) = (null, null);
    }

    private void Leave()
    {
        _inside = false;
        _items = [];
        _itemIndex = 0;
    }

    private void Reset()
    {
        ClearQuery();
        Leave();
        Selected = SelectedPlanet;
        UpdateRows();
    }

    private void UpdateRows()
    {
        if (_inside && Selected is { } planet)
        {
            var first = Math.Max(0, _itemIndex - MaxRows + 1);
            Rows = _items.Skip(first).Take(MaxRows)
                .Select(t => new SceneRow(t.Name, t.Description, planet.Color, t.Action, t.Share, t.Aside)).ToList();
            SelectedRow = _items.Count == 0 ? -1 : _itemIndex - first;
            return;
        }
        if (_answers.Count > 0)
        {
            var top = Math.Max(0, _answerIndex - MaxRows + 1);
            Rows = _answers.Skip(top).Take(MaxRows).Select(a => new SceneRow(a.Name, a.Description, Tone, a.Action, Aside: a.Description)).ToList();
            SelectedRow = _answerIndex - top;
            return;
        }
        var chosen = ResultIndex;
        var above = Math.Max(0, chosen - MaxRows + 1);
        Rows = Results.Skip(above).Take(MaxRows)
            .Select(r => new SceneRow(r.Command.Name, r.Command.Description, r.Command.IsLeaf ? SelectedPlanet?.Color ?? r.Command.Color : r.Command.Color,
                r.Command.Verb,
                Aside: r.Command.IsFile || r.Command.IsWindow || r.Command.IsPath && Results.Count > 1 ? r.Command.Description : r.Command.Aside.Length > 0 ? r.Command.Aside : HiddenName(r.Command),
                Match: r.Command is { IsPrivate: true, IsWindow: false } ? default : Match(r.Command.Name)))
            .ToList();
        SelectedRow = chosen < 0 ? -1 : chosen - above;
    }

    /// <summary>L'autre nom qui a fait trouver cette ligne, comme « mode sombre » pour « Couleurs de Windows ». Vide si le nom affiché suffit.</summary>
    private string HiddenName(LauncherCommand command)
    {
        const int shortest = 3; // comme dans le classement : plus court, un autre nom ne compte pas
        var typed = FuzzyMatcher.Normalize(engine.WantedIn(Meaning) ?? Meaning);
        return typed.Length < shortest || Match(command.Name).Length > 0 || command.Key.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? ""
            : command.Aliases.FirstOrDefault(a => FuzzyMatcher.Normalize(a).StartsWith(typed, StringComparison.Ordinal)) ?? "";
    }

    /// <summary>Lettres à mettre en valeur dans un nom. Pour « lance spotify », ce sont celles de « spotify ».</summary>
    private (int Start, int Length) Match(string name) =>
        FuzzyMatcher.Find(Query, name) is { Length: > 0 } whole ? whole : FuzzyMatcher.Find(engine.WantedIn(Meaning) ?? Meaning, name);

    /// <summary>Au démarrage, la planète la plus utilisée est devant. À égalité, la première.</summary>
    private static LauncherCommand? Favorite(SearchEngine engine, UsageTracker usage) => engine.Planets.MaxBy(p => usage.WeightOf(p.Id));

    private static int Loop(int index, int count) => (index % count + count) % count;
}
