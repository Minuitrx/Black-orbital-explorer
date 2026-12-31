using System.IO.Enumeration;

namespace BlackOrbital.Core;

/// <summary>Noms des fichiers et dossiers personnels, gardés en mémoire seulement. Le contenu n'est jamais ouvert.</summary>
public static class FileIndex
{
    public const int MaxEntries = 20_000;
    private const int MaxDepth = 8, MaxRecent = 200;

    // Dossiers fabriqués par des outils : des milliers de noms que personne ne cherche.
    private static readonly HashSet<string> s_noise = new(StringComparer.OrdinalIgnoreCase) { "node_modules", "bin", "obj", "__pycache__", "venv" };

    /// <param name="roots">Dossiers à lire.</param>
    /// <param name="stop">Arrête la lecture, par exemple quand un jeu démarre.</param>
    /// <param name="recent">Si présent, reçoit les derniers fichiers modifiés ou téléchargés, du plus récent au plus ancien.</param>
    public static IReadOnlyList<LauncherCommand> Read(IEnumerable<string> roots, CancellationToken stop, List<LauncherCommand>? recent = null)
    {
        var latest = new PriorityQueue<(LauncherCommand Command, DateTimeOffset Date), DateTimeOffset>();
        var found = ReadAll(roots, stop, latest);
        if (recent is null) return found;
        while (latest.TryDequeue(out var file, out _))
            recent.Add(file.Command with { Description = $"{file.Date.ToLocalTime():dd/MM HH:mm} · {file.Command.Description}" });
        recent.Reverse();
        return found;
    }

    private static List<LauncherCommand> ReadAll(IEnumerable<string> roots, CancellationToken stop, PriorityQueue<(LauncherCommand, DateTimeOffset), DateTimeOffset> latest)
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
            var paths = new FileSystemEnumerable<(string, DateTimeOffset)>(root, (ref FileSystemEntry e) => (e.ToFullPath(), e.IsDirectory ? default
                // Un fichier téléchargé ou copié garde parfois sa vieille date de modification : celle de sa création compte aussi.
                : e.LastWriteTimeUtc > e.CreationTimeUtc ? e.LastWriteTimeUtc : e.CreationTimeUtc), options)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => !IsNoise(e.FileName),
                ShouldRecursePredicate = (ref FileSystemEntry e) => !IsNoise(e.FileName)
            };
            // « Documents\Factures » se lit mieux que le chemin entier, coupé avant sa fin utile.
            var above = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(root)) ?? root;
            foreach (var (path, date) in paths)
            {
                stop.ThrowIfCancellationRequested();
                if (!seen.Add(path)) continue;
                var command = new LauncherCommand(LauncherCommand.FilePrefix + path, "", Path.GetFileName(path), Path.GetRelativePath(above, Path.GetDirectoryName(path) ?? root));
                found.Add(command);
                if (date != default && (latest.Count < MaxRecent || latest.TryPeek(out _, out var oldest) && date > oldest))
                {
                    if (latest.Count == MaxRecent) latest.Dequeue();
                    latest.Enqueue((command, date), date);
                }
                if (found.Count == MaxEntries) return found;
            }
        }
        return found;
    }

    private static bool IsNoise(ReadOnlySpan<char> name) =>
        name.StartsWith(".") || name.StartsWith("~$") || s_noise.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name);
}
