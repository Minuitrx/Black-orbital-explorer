namespace BlackOrbital.Windows;

/// <summary>Dossiers personnels de l'utilisateur, à leur vrai emplacement même s'ils ont été déplacés.</summary>
public static class PersonalFolders
{
    private const string Downloads = "Downloads";

    public static IReadOnlyList<string> All =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Downloads),
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)
    ];
}
