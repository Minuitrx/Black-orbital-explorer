namespace BlackOrbital.Core;

/// <summary>Une ligne contenue dans une planète : un texte copié, un dossier trop lourd.</summary>
/// <param name="Value">Ce que la ligne désigne : le texte entier ou un chemin. Vide : la ligne informe, elle ne se valide pas.</param>
public sealed record PlanetItem(string Name, string Description, string Action, string Value)
{
    public static PlanetItem FromClipboard(string text) =>
        new(ClipboardHistory.Preview(text), "Entrée le copie, puis Ctrl + V pour le coller", "Copier", text);
}
