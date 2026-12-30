namespace BlackOrbital.Core;

/// <summary>Un raccourci trouvé dans le menu Démarrer. <paramref name="Target"/> est ce qu'il faut ouvrir.</summary>
public readonly record struct StartMenuEntry(string Name, string Target);

/// <summary>Trie le menu Démarrer : retire les désinstallateurs, les doublons et Valorant, qui a déjà sa planète.</summary>
public static class AppCatalog
{
    private static readonly string[] Noise =
        ["uninstall", "desinstaller", "desinstallation", "readme", "lisez-moi", "release notes", "notes de version"];

    public static IReadOnlyList<LauncherCommand> Build(IEnumerable<StartMenuEntry> entries)
    {
        var apps = new List<LauncherCommand>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { "valorant" };
        foreach (var (name, target) in entries)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(target)) continue;
            var normal = FuzzyMatcher.Normalize(name);
            if (Noise.Any(n => normal.Contains(n, StringComparison.Ordinal)) || !seen.Add(normal)) continue;
            apps.Add(new(LauncherCommand.AppPrefix + target, "", name.Trim(), "Application"));
        }
        return apps;
    }
}
