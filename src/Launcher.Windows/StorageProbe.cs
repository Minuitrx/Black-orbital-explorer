using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.UI.Shell;

namespace BlackOrbital.Windows;

/// <summary>Mesure le disque et la corbeille de l'utilisateur, en lecture seule.</summary>
public static unsafe class StorageProbe
{
    private const int BiggestFiles = 12;

    /// <summary>Donne d'abord le dossier de l'utilisateur, puis le rapport complet : peser tous les programmes est plus long.</summary>
    public static IEnumerable<StorageReport> Measure(CancellationToken stop)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var drive = new DriveInfo(Path.GetPathRoot(profile)!);
        var report = new StorageReport(drive.Name.TrimEnd('\\'), drive.AvailableFreeSpace, drive.TotalSize, TrashSize(),
            StorageScan.Run(profile, BiggestFiles, stop), null);
        yield return report;
        yield return report with { Programs = StorageScan.Weigh(ProgramFolders.Find(drive.Name), stop) };
    }

    private static long TrashSize()
    {
        SHQUERYRBINFO trash = default;
        trash.cbSize = (uint)sizeof(SHQUERYRBINFO);
        return PInvoke.SHQueryRecycleBin(default(PCWSTR), &trash).Succeeded ? trash.i64Size : 0;
    }

    /// <summary>Vide la corbeille. Windows demande lui-même confirmation.</summary>
    public static void EmptyTrash() => PInvoke.SHEmptyRecycleBin(default, default(PCWSTR), 0);
}
