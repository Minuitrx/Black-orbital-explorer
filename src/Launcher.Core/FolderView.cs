using System.Globalization;
using System.IO.Enumeration;

namespace BlackOrbital.Core;

/// <summary>Un élément d'un dossier : seulement ce que Windows en dit, jamais son contenu.</summary>
public readonly record struct FolderEntry(string Name, bool IsFolder, bool IsHidden, long Bytes, DateTime Changed);

/// <summary>
/// Contenu d'un dossier de ce PC pendant qu'on tape son chemin : « C:\Users\ » montre ce qu'il y a dedans, « C:\Users\pu » ce qui commence ainsi.
/// Un partage réseau n'est jamais lu : chaque lettre enverrait des requêtes à un serveur.
/// </summary>
/// <param name="read">Lit un dossier, ou retourne null s'il n'existe pas, s'il est refusé ou s'il n'est pas sur ce PC.</param>
/// <param name="time">Horloge, pour relire un dossier qui a pu changer.</param>
public sealed class FolderView(Func<string, IReadOnlyList<FolderEntry>?> read, TimeProvider time)
{
    public const int MaxEntries = 20_000;
    private const string Publisher = "Riot"; // le lanceur n'approche pas Valorant, même pour une liste de noms
    private static readonly TimeSpan s_lifetime = TimeSpan.FromSeconds(5);
    private string? _folder;
    private IReadOnlyList<FolderEntry>? _entries;
    private DateTimeOffset _until;

    /// <summary>Les lignes à proposer pour un emplacement tapé : lui-même, puis ce qu'il contient.</summary>
    public IReadOnlyList<LauncherCommand> Rows(LauncherCommand typed, int limit)
    {
        var path = typed.Id[LauncherCommand.PathPrefix.Length..];
        if (path[0] == '%' && !path.Contains('\\')) return [typed with { Completion = path + '\\' }]; // « %temp% » s'ouvre tel quel, et Tab y entre
        path = Environment.ExpandEnvironmentVariables(path);
        var cut = path.LastIndexOf('\\') + 1;
        if (cut < 3 || path[1] != ':' || path.Split('\\').Any(part => part.StartsWith(Publisher, StringComparison.OrdinalIgnoreCase))) return [typed];
        string folder = path[..cut], start = path[cut..];
        if (Entries(folder) is not { } entries) return [typed];

        var inside = entries.Where(e => start.Length > 0 && e.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase) || !e.IsHidden && e.Name.Contains(start, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.Name.Equals(start, StringComparison.OrdinalIgnoreCase)).ThenByDescending(e => e.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(e => e.IsFolder).ThenBy(e => e.Name, StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), ignoreCase: true))
            .Take(limit).Select(e => Describe(folder, e)).ToList();
        if (start.Length == 0)
        {
            var count = entries.Count(e => !e.IsHidden);
            inside.Insert(0, typed with { Description = count switch { 0 => "Dossier vide", 1 => "Dossier · 1 élément", >= MaxEntries => $"Dossier · plus de {MaxEntries:0} éléments", _ => $"Dossier · {count:0} éléments" } });
        }
        else if (inside.Count == 0 || !inside[0].Name.Equals(start, StringComparison.OrdinalIgnoreCase)) inside.Insert(inside.Count < limit ? inside.Count : limit - 1, typed);
        return inside.Take(limit).ToList();
    }

    private IReadOnlyList<FolderEntry>? Entries(string folder)
    {
        if (folder.Equals(_folder, StringComparison.OrdinalIgnoreCase) && time.GetUtcNow() < _until) return _entries;
        (_folder, _entries, _until) = (folder, read(folder), time.GetUtcNow() + s_lifetime);
        return _entries;
    }

    /// <summary>Oublie le dernier dossier lu, quand la scène se ferme.</summary>
    public void Forget() => (_folder, _entries) = (null, null);

    private static LauncherCommand Describe(string folder, FolderEntry entry)
    {
        var kind = System.IO.Path.GetExtension(entry.Name) is { Length: > 1 and < 6 } extension ? extension[1..].ToUpperInvariant() : "Fichier";
        return new(LauncherCommand.PathPrefix + folder + entry.Name, "", entry.Name, entry.IsFolder ? "Dossier" : $"{kind} · {StorageScan.Format(entry.Bytes)} · {entry.Changed:dd/MM/yyyy}")
        {
            Completion = entry.IsFolder ? $"{folder}{entry.Name}\\" : null
        };
    }

    /// <summary>Lit un dossier d'un disque de ce PC. Null pour un lecteur réseau, un dossier absent ou refusé.</summary>
    public static IReadOnlyList<FolderEntry>? ReadLocal(string folder)
    {
        try
        {
            if (new DriveInfo(folder[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram)) return null;
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };
            return new FileSystemEnumerable<FolderEntry>(folder, (ref FileSystemEntry e) =>
                    new(e.FileName.ToString(), e.IsDirectory, (e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0, e.Length, e.LastWriteTimeUtc.LocalDateTime), options)
                .Take(MaxEntries).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
