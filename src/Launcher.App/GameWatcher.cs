using BlackOrbital.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Diagnostics.ToolHelp;

namespace BlackOrbital.App;

/// <summary>
/// Regarde si un jeu tourne, en lisant la liste des noms de processus tenue par Windows.
/// Aucun processus n'est ouvert : le jeu n'est ni lu, ni touché.
/// </summary>
internal sealed unsafe class GameWatcher(GameGuard guard)
{
    /// <summary>En cas de doute, retourne vrai : le lanceur préfère dormir.</summary>
    public bool IsGameRunning()
    {
        var snapshot = PInvoke.CreateToolhelp32Snapshot(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0);
        if ((nint)snapshot.Value == -1) return true;
        try
        {
            var names = new List<string>(256);
            PROCESSENTRY32W entry = default;
            entry.dwSize = (uint)sizeof(PROCESSENTRY32W);
            for (var found = PInvoke.Process32FirstW(snapshot, &entry); found; found = PInvoke.Process32NextW(snapshot, &entry))
                names.Add(entry.szExeFile.ToString());
            return names.Count == 0 || guard.ShouldSleep(names);
        }
        finally
        {
            PInvoke.CloseHandle(snapshot);
        }
    }
}
