using System.IO.Enumeration;

namespace BlackOrbital.Core;

/// <summary>Noms des fichiers et dossiers personnels, gardés en mémoire seulement. Le contenu n'est jamais ouvert.</summary>
public static class FileIndex
{
    public const int MaxEntries = 20_000;
    private const int MaxDepth = 8;

    // Dossiers fabriqués par des outils : des milliers de noms que personne ne cherche.
    private static readonly HashSet<string> s_noise = new(StringComparer.OrdinalIgnoreCase) { "node_modules", "bin", "obj", "__pycache__", "venv" };

    public static IReadOnlyList<LauncherCommand> Read(IEnumerable<string> roots, CancellationToken stop)
    {
        var found = new List<LauncherCommand>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = MaxDepth,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
        };
        foreach (var root in roots.Where(r => r.Length > 0 && Directory.Exists(r)))
        {
            var paths = new FileSystemEnumerable<string>(root, (ref FileSystemEntry e) => e.ToFullPath(), options)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => !IsNoise(e.FileName),
                ShouldRecursePredicate = (ref FileSystemEntry e) => !IsNoise(e.FileName)
            };
            // « Documents\Factures » se lit mieux que le chemin entier, coupé avant sa fin utile.
            var above = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(root)) ?? root;
            foreach (var path in paths)
            {
                stop.ThrowIfCancellationRequested();
                if (!seen.Add(path)) continue;
                found.Add(new(LauncherCommand.FilePrefix + path, "", Path.GetFileName(path), Path.GetRelativePath(above, Path.GetDirectoryName(path) ?? root)));
                if (found.Count == MaxEntries) return found;
            }
        }
        return found;
    }

    private static bool IsNoise(ReadOnlySpan<char> name) =>
        name.StartsWith(".") || name.StartsWith("~$") || s_noise.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name);
}
