using System.Runtime.InteropServices;
using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Storage.FileSystem;
using global::Windows.Win32.UI.Shell;

namespace BlackOrbital.Windows;

/// <summary>Lit le menu Démarrer : les raccourcis des deux dossiers Windows, puis les applis du Microsoft Store.</summary>
public static unsafe class StartMenu
{
    private const string RiotShortcutName = "VALORANT.lnk";
    private static readonly string[] Extensions = [".lnk", ".url", ".appref-ms"];

    /// <summary>À appeler depuis un fil STA : Windows l'exige pour lire ses noms d'applis.</summary>
    public static IReadOnlyList<LauncherCommand> Read() => AppCatalog.Build(Shortcuts().Concat(StoreApps()));

    /// <summary>Chemin du raccourci officiel créé par Riot, ou null s'il est absent.</summary>
    public static string? FindValorant() =>
        Files().FirstOrDefault(f => Path.GetFileName(f).Equals(RiotShortcutName, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Files()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var folder in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
        {
            var path = Environment.GetFolderPath(folder);
            if (path.Length == 0 || !Directory.Exists(path)) continue;
            foreach (var file in Directory.EnumerateFiles(path, "*", options))
                if (Extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)) yield return file;
        }
    }

    private static IEnumerable<StartMenuEntry> Shortcuts() => Files().Select(f => new StartMenuEntry(DisplayName(f), f));

    /// <summary>Nom affiché par Windows, donc en français quand il est traduit.</summary>
    private static string DisplayName(string file)
    {
        SHFILEINFOW info = default;
        nuint found;
        fixed (char* path = file)
            found = PInvoke.SHGetFileInfo(path, default(FILE_FLAGS_AND_ATTRIBUTES), &info, (uint)sizeof(SHFILEINFOW), SHGFI_FLAGS.SHGFI_DISPLAYNAME);
        var name = found == 0 ? "" : info.szDisplayName.ToString();
        if (name.Length == 0) name = Path.GetFileName(file);
        return Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(name) : name;
    }

    private static List<StartMenuEntry> StoreApps()
    {
        var apps = new List<StartMenuEntry>();
        IShellItem* folder = null;
        IEnumShellItems* items = null;
        try
        {
            fixed (Guid* id = &PInvoke.FOLDERID_AppsFolder, type = &IShellItem.IID_Guid)
                if (PInvoke.SHGetKnownFolderItem(id, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, default, type, (void**)&folder).Failed) return apps;
            fixed (Guid* handler = &PInvoke.BHID_EnumItems, type = &IEnumShellItems.IID_Guid)
                folder->BindToHandler(null, handler, type, (void**)&items);

            while (true)
            {
                IShellItem* item = null;
                uint fetched = 0;
                items->Next(1, &item, &fetched);
                if (fetched == 0 || item == null) return apps;
                try
                {
                    // Un « ! » marque une appli du Store. Les autres sont déjà connues par leur raccourci.
                    var id = Name(item, SIGDN.SIGDN_PARENTRELATIVEPARSING);
                    if (id.Contains('!')) apps.Add(new(Name(item, SIGDN.SIGDN_NORMALDISPLAY), $@"shell:AppsFolder\{id}"));
                }
                catch (Exception e) when (e is COMException or ArgumentException or NotImplementedException)
                {
                    // Une appli abîmée ou en cours de mise à jour ne doit pas cacher toutes les suivantes.
                }
                finally
                {
                    item->Release();
                }
            }
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or ArgumentException or NotImplementedException)
        {
            return apps; // Sans les applis du Store, les raccourcis restent utilisables.
        }
        finally
        {
            if (items != null) items->Release();
            if (folder != null) folder->Release();
        }
    }

    private static string Name(IShellItem* item, SIGDN kind)
    {
        global::Windows.Win32.Foundation.PWSTR text;
        item->GetDisplayName(kind, &text);
        try
        {
            return text.ToString();
        }
        finally
        {
            PInvoke.CoTaskMemFree(text.Value);
        }
    }
}
