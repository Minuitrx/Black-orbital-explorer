namespace BlackOrbital.Core;

/// <summary>
/// Une commande : une planète, un scénario ou une appli. <paramref name="Key"/> est le raccourci tapé, comme « dev ».
/// <paramref name="Details"/> décrit ses étapes, affichées quand on plonge dedans.
/// </summary>
public sealed record LauncherCommand(
    string Id,
    string Key,
    string Name,
    string Description = "",
    string Color = "#3D9BFF",
    string Glow = "#4A22E0",
    IReadOnlyList<string>? Details = null)
{
    public const string AppPrefix = "app:", SystemPrefix = "sys:", WebPrefix = "web:", FilePrefix = "file:", WindowPrefix = "win:", TerminalPrefix = "run:",
        PathPrefix = "path:", RemotePrefix = "rdp:", AssignPrefix = "set:", ScenarioPrefix = "scenario:";

    private readonly string? _verb;

    /// <summary>Ce que fait la touche Entrée, en un mot. C'est le texte du bouton.</summary>
    public string Verb
    {
        get => _verb ?? (IsWindow ? "Afficher" : IsTerminal ? "Exécuter" : IsLeaf && !IsApp ? "Ouvrir" : "Lancer");
        init => _verb = value;
    }

    /// <summary>Vrai pour une appli du menu Démarrer.</summary>
    public bool IsApp => Id.StartsWith(AppPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour un fichier ou un dossier personnel.</summary>
    public bool IsFile => Id.StartsWith(FilePrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour une adresse ou une recherche web. Elle contient la saisie : ne jamais l'écrire sur le disque.</summary>
    public bool IsWeb => Id.StartsWith(WebPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour une fenêtre déjà ouverte.</summary>
    public bool IsWindow => Id.StartsWith(WindowPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour une ligne à lancer dans un terminal.</summary>
    public bool IsTerminal => Id.StartsWith(TerminalPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour un emplacement tapé, comme « C:\Windows ».</summary>
    public bool IsPath => Id.StartsWith(PathPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour un bureau à distance.</summary>
    public bool IsRemote => Id.StartsWith(RemotePrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour « meta = spotify » : la ligne règle une planète, elle ne lance rien.</summary>
    public bool IsAssignment => Id.StartsWith(AssignPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour un scénario du fichier de l'utilisateur.</summary>
    public bool IsScenario => Id.StartsWith(ScenarioPrefix, StringComparison.Ordinal);

    /// <summary>Vrai si la commande contient la saisie ou un titre de fenêtre : ne jamais l'écrire sur le disque.</summary>
    public bool IsPrivate => IsWeb || IsWindow || IsTerminal || IsPath || IsRemote;

    /// <summary>« > ipconfig /all ». Null si la saisie n'est pas une ligne de commande, ou si elle a pu être coupée.</summary>
    public static LauncherCommand? ForTerminal(string query)
    {
        if (QueryEditor.IsFull(query)) return null; // une commande coupée pourrait viser autre chose
        query = query.Trim();
        if (query.Length < 2 || query[0] != '>') return null;
        var line = query[1..].Trim();
        return line.Length == 0 ? null : new(TerminalPrefix + line, "", line, "Dans un terminal PowerShell, avec tes droits habituels");
    }

    public static LauncherCommand ForWindow(nint window, string title, string process) =>
        new($"{WindowPrefix}{window}", "", title, $"Fenêtre ouverte · {process}");

    /// <summary>Vrai pour une commande sans planète : rien à explorer, et la couleur de la planète choisie.</summary>
    public bool IsLeaf => IsApp || IsFile || IsPrivate || IsAssignment || Id.StartsWith(SystemPrefix, StringComparison.Ordinal);
}
