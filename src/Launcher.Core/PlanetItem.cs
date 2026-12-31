namespace BlackOrbital.Core;

public enum ItemUse
{
    Copy,

    /// <summary>Copie sans laisser de trace dans un historique du presse-papiers.</summary>
    CopySecret,

    /// <summary>Écrit l'exemple dans la saisie.</summary>
    Try
}

/// <summary>Une ligne contenue dans une planète : un texte copié, un dossier trop lourd.</summary>
/// <param name="Value">Ce que la ligne désigne : le texte entier ou un chemin. Vide : la ligne informe, elle ne se valide pas.</param>
/// <param name="Share">Part à montrer par un trait, de 0 à 1. 0 : aucun trait.</param>
/// <param name="Use">Ce que fait Entrée quand la ligne est une réponse à la saisie.</param>
public sealed record PlanetItem(string Name, string Description, string Action, string Value, float Share = 0, ItemUse Use = ItemUse.Copy)
{
    /// <summary>Repère affiché à droite tant que la ligne n'est pas choisie, comme le fichier d'une erreur.</summary>
    public string Aside { get; init; } = "";

    /// <summary>Texte à montrer en entier sous la liste quand la ligne est choisie, comme un message d'erreur. Null : rien.</summary>
    public string? Full { get; init; }

    /// <summary>QR code à dessiner sous la liste quand la ligne est choisie.</summary>
    public QrCode? Qr { get; init; }

    public static PlanetItem FromClipboard(string text) =>
        new(ClipboardHistory.Preview(text), "Entrée le copie, puis Ctrl + V pour le coller", "Copier", text);
}
