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
    public const string AppPrefix = "app:";

    /// <summary>Vrai pour une appli du menu Démarrer : elle n'a pas de planète à elle.</summary>
    public bool IsApp => Id.StartsWith(AppPrefix, StringComparison.Ordinal);
}
