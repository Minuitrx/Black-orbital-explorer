using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.System.Diagnostics.ToolHelp;

namespace BlackOrbital.Windows;

/// <summary>
/// Regarde si un jeu tourne, en lisant la liste des noms de processus tenue par Windows.
/// Aucun processus n'est ouvert : le jeu n'est ni lu, ni touché.
/// </summary>
/// <param name="guard">Liste des jeux au démarrage.</param>
public sealed unsafe class GameWatcher(GameGuard guard)
{
    private volatile GameGuard _guard = guard;

    /// <summary>Change la liste des jeux. Les scénarios en cours, sur un autre fil, la voient aussitôt.</summary>
    public void Use(GameGuard next) => _guard = next;

    /// <summary>En cas de doute, retourne vrai : le lanceur préfère dormir.</summary>
    public bool IsGameRunning()
    {
        var processes = List();
        return processes.Count == 0 || _guard.ShouldSleep(processes.Select(p => p.Name));
    }

    /// <summary>Vrai si ce nom est celui d'un jeu de la liste.</summary>
    public bool IsGame(string process) => _guard.ShouldSleep([process]);

    /// <summary>Vrai si ces arguments nomment un jeu de la liste.</summary>
    public bool MentionsGame(string arguments) => _guard.Mentions(arguments);

    /// <summary>Numéros et noms des processus, sans en ouvrir aucun.</summary>
    internal static List<(uint Id, string Name)> List()
    {
        var processes = new List<(uint, string)>(256);
        var snapshot = PInvoke.CreateToolhelp32Snapshot(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0);
        if ((nint)snapshot.Value == -1) return processes;
        PROCESSENTRY32W entry = default;
        entry.dwSize = (uint)sizeof(PROCESSENTRY32W);
        for (var found = PInvoke.Process32FirstW(snapshot, &entry); found; found = PInvoke.Process32NextW(snapshot, &entry))
            processes.Add((entry.th32ProcessID, entry.szExeFile.ToString()));
        PInvoke.CloseHandle(snapshot);
        return processes;
    }
}
