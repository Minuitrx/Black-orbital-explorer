using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Enumeration;

namespace BlackOrbital.Core;

public readonly record struct SizedEntry(string Path, long Bytes);

/// <summary>Mesure un dossier : la taille de ses sous-dossiers directs et ses plus gros fichiers. Ne lit, ne modifie et ne supprime rien.</summary>
public sealed record StorageScan(IReadOnlyList<SizedEntry> Folders, IReadOnlyList<SizedEntry> Files)
{
    private const int Workers = 4;

    // Fichier OneDrive resté en ligne : il n'occupe rien ici, et le toucher le téléchargerait.
    private const FileAttributes OnlineOnly = FileAttributes.Offline | (FileAttributes)0x400000 | (FileAttributes)0x40000;

    public static StorageScan Run(string root, int biggest, CancellationToken stop)
    {
        var files = new PriorityQueue<SizedEntry, long>();
        var folders = new List<SizedEntry>();
        Measure(root, recurse: false, files, biggest, stop);
        foreach (var folder in Subfolders(root))
        {
            try
            {
                folders.Add(new(folder, Measure(folder, recurse: true, files, biggest, stop)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Dossier supprimé pendant la mesure : les autres comptent toujours.
            }
        }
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

    /// <summary>
    /// Pèse des dossiers sur quelques fils et donne la liste au fur et à mesure, du plus lourd au plus léger : un disque plein de jeux prend du temps.
    /// Les fils n'existent que pendant la mesure.
    /// </summary>
    /// <param name="worth">Taille à partir de laquelle un dossier compte.</param>
    /// <param name="patience">Attente au plus avant de montrer ce qui vient d'être trouvé.</param>
    public static IEnumerable<(IReadOnlyList<SizedEntry> Found, bool Complete)> Weigh(IEnumerable<string> folders, long worth, TimeSpan patience, CancellationToken stop)
    {
        var waiting = new ConcurrentQueue<string>(folders);
        using var weighed = new BlockingCollection<SizedEntry>();
        var workers = Enumerable.Range(0, Workers).Select(_ => new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList();
        workers.ForEach(w => w.Start());
        var found = new List<SizedEntry>();
        var shown = 0;
        try
        {
            while (workers.Exists(w => w.IsAlive) || weighed.Count > 0)
            {
                if (weighed.TryTake(out var entry, patience)) found.Add(entry);
                else if (found.Count > shown)
                {
                    shown = found.Count;
                    yield return (Sorted(), false);
                }
            }
        }
        finally
        {
            workers.ForEach(w => w.Join());
        }
        stop.ThrowIfCancellationRequested();
        yield return (Sorted(), true);

        IReadOnlyList<SizedEntry> Sorted() => found.OrderByDescending(f => f.Bytes).ToList();

        void Work()
        {
            while (!stop.IsCancellationRequested && waiting.TryDequeue(out var folder))
            {
                try
                {
                    var bytes = Measure(folder, recurse: true, new(), 0, stop);
                    if (bytes >= worth) weighed.Add(new(folder, bytes));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException)
                {
                    // Dossier disparu entre-temps, ou mesure arrêtée : il ne compte pas.
                }
            }
        }
    }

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
