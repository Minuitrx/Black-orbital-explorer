using System.Globalization;
using System.IO.Enumeration;

namespace BlackOrbital.Core;

public readonly record struct SizedEntry(string Path, long Bytes);

/// <summary>Mesure un dossier : la taille de ses sous-dossiers directs et ses plus gros fichiers. Ne lit, ne modifie et ne supprime rien.</summary>
public sealed record StorageScan(IReadOnlyList<SizedEntry> Folders, IReadOnlyList<SizedEntry> Files)
{
    // Fichier OneDrive resté en ligne : il n'occupe rien ici, et le toucher le téléchargerait.
    private const FileAttributes OnlineOnly = FileAttributes.Offline | (FileAttributes)0x400000 | (FileAttributes)0x40000;

    public static StorageScan Run(string root, int biggest, CancellationToken stop)
    {
        var files = new PriorityQueue<SizedEntry, long>();
        var folders = new List<SizedEntry>();
        Measure(root, recurse: false, files, biggest, stop);
        foreach (var folder in Subfolders(root))
            folders.Add(new(folder, Measure(folder, recurse: true, files, biggest, stop)));
        return new(
            folders.OrderByDescending(f => f.Bytes).ToList(),
            files.UnorderedItems.Select(f => f.Element).OrderByDescending(f => f.Bytes).ToList());
    }

    /// <summary>Taille lisible, en unités de Windows : 1 Go = 1024 Mo.</summary>
    public static string Format(long bytes)
    {
        string[] units = ["o", "Ko", "Mo", "Go", "To"];
        double size = bytes;
        var unit = 0;
        while (size >= 1000 && unit < units.Length - 1) (size, unit) = (size / 1024, unit + 1);
        return $"{size.ToString(size < 10 && unit > 2 ? "0.0" : "0", CultureInfo.GetCultureInfo("fr-FR"))} {units[unit]}";
    }

    /// <summary>Taille de chaque dossier donné, du plus lourd au plus léger.</summary>
    public static IReadOnlyList<SizedEntry> Weigh(IEnumerable<string> folders, CancellationToken stop) =>
        folders.Select(f => new SizedEntry(f, Measure(f, recurse: true, new(), 0, stop))).OrderByDescending(f => f.Bytes).ToList();

    internal static IEnumerable<string> Subfolders(string root) => new FileSystemEnumerable<string>(root,
        (ref FileSystemEntry e) => e.ToFullPath(), Options(recurse: false)) { ShouldIncludePredicate = (ref FileSystemEntry e) => e.IsDirectory };

    private static long Measure(string folder, bool recurse, PriorityQueue<SizedEntry, long> biggest, int keep, CancellationToken stop)
    {
        long total = 0;
        var files = new FileSystemEnumerable<SizedEntry>(folder, (ref FileSystemEntry e) => new(Heavy(e.Length) ? e.ToFullPath() : "", e.Length), Options(recurse))
        {
            ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory && (e.Attributes & OnlineOnly) == 0
        };
        foreach (var file in files)
        {
            stop.ThrowIfCancellationRequested();
            total += file.Bytes;
            if (!Heavy(file.Bytes)) continue;
            biggest.Enqueue(file, file.Bytes);
            if (biggest.Count > keep) biggest.Dequeue();
        }
        return total;

        bool Heavy(long bytes) => biggest.Count < keep || keep > 0 && biggest.Peek().Bytes < bytes;
    }

    // Les liens sont ignorés : ils compteraient deux fois le même dossier, ou tourneraient en rond.
    private static EnumerationOptions Options(bool recurse) =>
        new() { RecurseSubdirectories = recurse, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
}
