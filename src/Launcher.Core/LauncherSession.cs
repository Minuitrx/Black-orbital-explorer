namespace BlackOrbital.Core;

public enum SceneMode { Hidden, Orbit, Horizon }

/// <summary>
/// État de la scène, sans rien dessiner. Saisie vide : orbite. Saisie ou planète ouverte : horizon.
/// </summary>
public sealed class LauncherSession(SearchEngine engine, UsageTracker usage)
{
    private bool _visible, _inside;

    public IReadOnlyList<LauncherCommand> Commands => engine.Commands;
    public string Query { get; private set; } = "";
    public IReadOnlyList<SearchResult> Results { get; private set; } = [];
    public LauncherCommand? Selected { get; private set; } = engine.Commands.FirstOrDefault();
    public decimal? Calculation { get; private set; }

    public SceneMode Mode => !_visible ? SceneMode.Hidden : _inside || Query.Trim().Length > 0 ? SceneMode.Horizon : SceneMode.Orbit;

    public void Show()
    {
        _visible = true;
        Reset();
    }

    public void Type(string query)
    {
        Query = query;
        _inside = false;
        Calculation = Calculator.TryEvaluate(query, out var value) ? value : null;
        Results = Calculation is null ? engine.Search(query) : [];
        if (Results.Count > 0) Selected = Results[0].Command;
    }

    /// <summary>Déplace la sélection, en boucle, dans les résultats ou autour de l'orbite.</summary>
    public void Move(int step)
    {
        var list = Query.Trim().Length > 0 ? Results.Select(r => r.Command).ToList() : engine.Commands;
        if (list.Count == 0) return;
        var index = 0;
        for (var i = 0; i < list.Count; i++) if (list[i] == Selected) index = i;
        Selected = list[((index + step) % list.Count + list.Count) % list.Count];
    }

    public void Enter() => _inside = _visible && Selected is not null;

    /// <summary>Choisit une commande précise, comme un clic. Garde la saisie et le mode en cours.</summary>
    public void Select(LauncherCommand command) => Selected = command;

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

    /// <summary>Valide la sélection et ferme la scène. Retourne null s'il n'y a rien à lancer.</summary>
    public LauncherCommand? Launch()
    {
        if (!_visible || Selected is null || Calculation is not null) return null;
        if (Query.Trim().Length > 0 && Results.Count == 0) return null;
        usage.Record(Selected.Id);
        _visible = false;
        return Selected;
    }

    private void Reset()
    {
        Query = "";
        Results = [];
        Calculation = null;
        _inside = false;
    }
}
