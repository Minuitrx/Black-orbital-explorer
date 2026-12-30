namespace BlackOrbital.Core;

/// <summary>Les sept planètes d'origine du brief.</summary>
public static class BuiltInCommands
{
    public static readonly IReadOnlyList<LauncherCommand> All =
    [
        new("meta", "meta", "METACRAFT", "Ouvre ton launcher et le serveur", "#19FF8C", "#0077B3"),
        new("val", "val", "Valorant", "Ferme le superflu, puis lance le jeu", "#FF3355", "#B0007D"),
        new("dev", "dev", "Mode dev", "Éditeur, terminal et GitHub d’un coup", "#3D9BFF", "#4A22E0"),
        new("build", "build", "Compiler", "Lance le build, montre les erreurs ici", "#FF8A1F", "#D01545"),
        new("clip", CommandCatalog.ClipboardKey, "Presse-papiers", "Tes derniers copiés, prêts à recoller", "#B47AFF", "#C015A8"),
        new("clean", "clean", "Libérer de l’espace", "Montre ce qui pèse, supprime après ton accord", "#FFE224", "#E06000"),
        new("focus", "focus", "Mode focus", "Discord fermé, musique lancée", "#1FF0FF", "#0A55E0")
    ];
}
