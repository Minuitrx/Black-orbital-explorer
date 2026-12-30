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
    public const string AppPrefix = "app:", SystemPrefix = "sys:", WebPrefix = "web:", FilePrefix = "file:";

    /// <summary>Vrai pour une appli du menu Démarrer.</summary>
    public bool IsApp => Id.StartsWith(AppPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour un fichier ou un dossier personnel.</summary>
    public bool IsFile => Id.StartsWith(FilePrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour une adresse ou une recherche web. Elle contient la saisie : ne jamais l'écrire sur le disque.</summary>
    public bool IsWeb => Id.StartsWith(WebPrefix, StringComparison.Ordinal);

    /// <summary>Vrai pour une commande sans planète : rien à explorer, et la couleur de la planète choisie.</summary>
    public bool IsLeaf => IsApp || IsFile || IsWeb || Id.StartsWith(SystemPrefix, StringComparison.Ordinal);
}
