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
        PathPrefix = "path:", RemotePrefix = "rdp:", AssignPrefix = "set:", VolumePrefix = "vol:", ClosePrefix = "close:", NotePrefix = "note:", ScenarioPrefix = "scenario:";

    /// <summary>Suite de <see cref="VolumePrefix"/> qui coupe ou remet le son.</summary>
    public const string Mute = "muet";

    private readonly string? _verb;

    /// <summary>Ce que fait la touche Entrée, en un mot. C'est le texte du bouton.</summary>
    public string Verb
    {
        get => _verb ?? (IsWindow ? "Afficher" : IsTerminal ? "Exécuter" : IsLeaf && !IsApp ? "Ouvrir" : "Lancer");
        init => _verb = value;
    }

    /// <summary>Autres noms qui trouvent la commande sans être affichés, comme « eventvwr ».</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>Repère affiché à droite tant que la ligne n'est pas choisie, pour distinguer deux lignes du même nom.</summary>
    public string Aside { get; init; } = "";

    /// <summary>Vrai si rien ne peut s'ajouter à ses étapes : un projet à compiler.</summary>
    public bool IsAlone { get; init; }

    /// <summary>Saisie que la touche Tab met à la place, comme « C:\Users\ » pour entrer dans ce dossier. Null s'il n'y a rien à compléter.</summary>
    public string? Completion { get; init; }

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

    /// <summary>Vrai pour « volume 30 » ou « muet ».</summary>
    public bool IsVolume => Id.StartsWith(VolumePrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour « ferme spotify » : la ligne demande à des fenêtres de se fermer.</summary>
    public bool IsClosing => Id.StartsWith(ClosePrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour « note rappeler Paul ».</summary>
    public bool IsNote => Id.StartsWith(NotePrefix, StringComparison.Ordinal);

    /// <summary>Vrai si l'usage de la commande peut être compté sur le disque : elle ne contient rien de privé et servira encore.</summary>
    public bool IsCounted => !(IsPrivate || IsAssignment || IsVolume);

    /// <summary>Vrai pour un scénario du fichier de l'utilisateur.</summary>
    public bool IsScenario => Id.StartsWith(ScenarioPrefix, StringComparison.Ordinal);

    /// <summary>Vrai si la commande contient la saisie ou un titre de fenêtre : ne jamais l'écrire sur le disque.</summary>
    public bool IsPrivate => IsWeb || IsWindow || IsClosing || IsNote || IsTerminal || IsPath || IsRemote;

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
        new($"{WindowPrefix}{window}", "", title, $"Fenêtre ouverte · {process}", Details: [process]);

    /// <summary>Vrai pour une commande sans planète : rien à explorer, et la couleur de la planète choisie.</summary>
    public bool IsLeaf => IsApp || IsFile || IsPrivate || IsAssignment || IsVolume || Id.StartsWith(SystemPrefix, StringComparison.Ordinal);
}
