namespace BlackOrbital.Core;

/// <summary>Une ligne contenue dans une planète : un texte copié, un dossier trop lourd.</summary>
/// <param name="Value">Ce que la ligne désigne : le texte entier ou un chemin. Vide : la ligne informe, elle ne se valide pas.</param>
/// <param name="Share">Part à montrer par un trait, de 0 à 1. 0 : aucun trait.</param>
/// <param name="IsExample">Vrai si Entrée doit écrire <paramref name="Value"/> dans la saisie, au lieu de le copier.</param>
public sealed record PlanetItem(string Name, string Description, string Action, string Value, float Share = 0, bool IsExample = false)
{
    public static PlanetItem FromClipboard(string text) =>
        new(ClipboardHistory.Preview(text), "Entrée le copie, puis Ctrl + V pour le coller", "Copier", text);
}
