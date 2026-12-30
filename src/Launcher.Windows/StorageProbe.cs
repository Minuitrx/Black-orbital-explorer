using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.UI.Shell;

namespace BlackOrbital.Windows;

/// <summary>Mesure le disque et la corbeille de l'utilisateur, en lecture seule.</summary>
public static unsafe class StorageProbe
{
    private const int BiggestFiles = 12;

    public static StorageReport Measure(CancellationToken stop)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var drive = new DriveInfo(Path.GetPathRoot(profile)!);
        SHQUERYRBINFO trash = default;
        trash.cbSize = (uint)sizeof(SHQUERYRBINFO);
        var known = PInvoke.SHQueryRecycleBin(default(PCWSTR), &trash).Succeeded;
        return new(drive.Name.TrimEnd('\\'), drive.AvailableFreeSpace, drive.TotalSize, known ? trash.i64Size : 0,
            StorageScan.Run(profile, BiggestFiles, stop));
    }

    /// <summary>Vide la corbeille. Windows demande lui-même confirmation.</summary>
    public static void EmptyTrash() => PInvoke.SHEmptyRecycleBin(default, default(PCWSTR), 0);
}
