namespace BlackOrbital.Core;

/// <summary>Dossiers d'applis et de jeux d'un disque, un par programme. Ceux de Riot sont laissés de côté : le lanceur n'approche pas Valorant.</summary>
public static class ProgramFolders
{
    private const string Publisher = "Riot";
    private static readonly HashSet<string> s_shared = new(StringComparer.OrdinalIgnoreCase) { "Program Files", "Program Files (x86)", "SteamLibrary", "Steam", "XboxGames", "Epic Games" };
    private static readonly HashSet<string> s_system = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "Users", "ProgramData", "Recovery", "PerfLogs", "$Recycle.Bin", "System Volume Information", "Documents and Settings", "Common Files", "WindowsApps"
    };

    public static IReadOnlyList<string> Find(string drive)
    {
        var found = new List<string>();
        Explore(drive, found);
        return found;
    }

    private static void Explore(string folder, List<string> found)
    {
        foreach (var child in StorageScan.Subfolders(folder))
        {
            var name = Path.GetFileName(child);
            if (s_system.Contains(name) || name.StartsWith(Publisher, StringComparison.OrdinalIgnoreCase)) continue;
            var steamGames = Path.Combine(child, "steamapps", "common");
            // Un dossier commun à plusieurs programmes est ouvert, pour donner la taille de chacun.
            if (Directory.Exists(steamGames)) found.AddRange(StorageScan.Subfolders(steamGames));
            else if (s_shared.Contains(name)) Explore(child, found);
            else found.Add(child);
        }
    }
}
