using System.ComponentModel;
using System.Runtime.InteropServices;
using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.UI.Shell;
using global::Windows.Win32.UI.WindowsAndMessaging;

namespace BlackOrbital.Windows;

/// <summary>
/// Exécute ce qu'une commande demande, avec les droits de l'utilisateur et hors du fil d'affichage.
/// Un scénario s'arrête dès qu'un jeu tourne.
/// </summary>
/// <param name="games">Détection des jeux.</param>
/// <param name="scenarioFolder">Dossier des scripts donnés par un chemin relatif.</param>
/// <param name="log">Journal. Ne reçoit jamais le contenu du presse-papiers.</param>
public sealed unsafe class ActionRunner(GameWatcher games, string scenarioFolder, Action<string> log)
{
    private const uint NoAsync = 0x100, NoErrorUi = 0x400; // SEE_MASK_NOASYNC, SEE_MASK_FLAG_NO_UI
    private const int Cancelled = 1223; // l'utilisateur a refusé la demande de Windows

    public void Open(string name, string target)
    {
        if (IsGameFile(target)) log($"Ouverture refusée : {name} est un jeu, il passe par son raccourci officiel.");
        else Run(name, () => Start(target));
    }

    public void OpenValorant() => Run("Valorant", () =>
    {
        if (StartMenu.FindValorant() is { } shortcut) Start(shortcut);
        else Tell("Le raccourci officiel de Valorant est introuvable dans le menu Démarrer.\n\nRéinstalle ou répare le jeu avec le client Riot.");
    });

    public void RunScenario(Scenario scenario) => Run(scenario.Name, () =>
    {
        foreach (var step in scenario.Steps)
        {
            if (games.IsGameRunning())
            {
                log($"Scénario « {scenario.Name} » arrêté : un jeu tourne.");
                return;
            }
            switch (step)
            {
                case OpenStep open when IsGameFile(open.Target):
                    log($"Ouverture refusée : {open.Target} est un jeu, il passe par son raccourci officiel.");
                    break;
                case OpenStep open:
                    Start(open.Target);
                    break;
                case CloseStep close:
                    CloseWindows(close.Process);
                    break;
                case ScriptStep script:
                    RunScript(script);
                    break;
            }
        }
    });

    /// <summary>Ouvre une adresse. Elle peut contenir la saisie : rien n'en est écrit dans le journal, même en cas d'erreur.</summary>
    public void Browse(string address) => OnShellThread(() =>
    {
        try
        {
            Start(address);
            log("Page web ouverte.");
        }
        catch (Win32Exception)
        {
            log("Aucun navigateur n'a pu ouvrir la page.");
            Tell("Aucun navigateur n'a pu s'ouvrir.");
        }
    }, log);

    /// <summary>Suite donnée à une ligne de la planète « Libérer de l'espace ».</summary>
    public void OpenStorageItem(string target) => Run("Stockage", () =>
    {
        if (target == StorageReport.EmptyTrash) StorageProbe.EmptyTrash();
        else if (File.Exists(target)) Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{target}\"");
        else Start(target);
    });

    public void Power(string name, PowerAction action) => Run(name, () =>
    {
        // Verrouiller et mettre en veille ne perdent rien. Le reste ferme des applis : il faut un accord.
        if (action is not (PowerAction.Lock or PowerAction.Sleep) && !Ask($"{name} maintenant ?\n\nWindows demandera aux applis ouvertes de se fermer."))
        {
            log($"{name} : refusé par l'utilisateur.");
            return;
        }
        var shutdown = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        switch (action)
        {
            case PowerAction.Lock:
                if (!PInvoke.LockWorkStation()) throw new Win32Exception(Marshal.GetLastPInvokeError());
                break;
            case PowerAction.Sleep:
                if (!PInvoke.SetSuspendState(false, false, false)) throw new Win32Exception(Marshal.GetLastPInvokeError());
                break;
            // Sans délai ni /f : une appli qui a un travail non enregistré peut encore arrêter Windows.
            case PowerAction.SignOut:
                Start(shutdown, "/l");
                break;
            case PowerAction.Restart:
                Start(shutdown, "/r /t 0");
                break;
            case PowerAction.ShutDown:
                Start(shutdown, "/s /t 0");
                break;
        }
    });

    /// <summary>Ouvre un fichier de réglages dans le Bloc-notes.</summary>
    public void Edit(string path) => Run("Bloc-notes", () => Start(Path.Combine(Environment.SystemDirectory, "notepad.exe"), $"\"{path}\""));

    /// <summary>Pose une question depuis n'importe quel fil. Vrai si la réponse est oui.</summary>
    public static bool Ask(string text) => PInvoke.MessageBox(default, text, AppInfo.Name,
        MESSAGEBOX_STYLE.MB_YESNO | MESSAGEBOX_STYLE.MB_ICONQUESTION | MESSAGEBOX_STYLE.MB_DEFBUTTON2 | MESSAGEBOX_STYLE.MB_SETFOREGROUND) == MESSAGEBOX_RESULT.IDYES;

    public static void Tell(string text) => PInvoke.MessageBox(default, text, AppInfo.Name,
        MESSAGEBOX_STYLE.MB_ICONWARNING | MESSAGEBOX_STYLE.MB_SETFOREGROUND);

    /// <summary>Lance un travail sur un fil STA qui disparaît une fois fini.</summary>
    public static void OnShellThread(Action work, Action<string> log)
    {
        var thread = new Thread(() =>
        {
            try
            {
                work();
            }
            catch (Exception e)
            {
                log($"Erreur : {e}");
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void Run(string name, Action work) => OnShellThread(() =>
    {
        try
        {
            work();
            log($"Action terminée : {name}");
        }
        catch (Win32Exception e)
        {
            log($"Action impossible : {name} · {e.Message}");
            Tell($"{name} n'a pas pu se lancer.\n\n{e.Message}");
        }
    }, log);

    private void RunScript(ScriptStep script)
    {
        var path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(script.Path), scenarioFolder);
        if (!File.Exists(path)) throw new Win32Exception(2, $"Script introuvable : {path}");
        if (script.Confirm && !Ask($"Lancer ce script PowerShell ?\n\n{path}"))
        {
            log("Script refusé par l'utilisateur.");
            return;
        }
        // La question a pu rester affichée longtemps : un jeu a peut-être démarré entre-temps.
        if (games.IsGameRunning())
        {
            log("Script annulé : un jeu tourne.");
            return;
        }
        // RemoteSigned accepte tes scripts et refuse ceux venus d'Internet sans signature. Le réglage ne vaut que pour ce lancement.
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        Start(powershell, $"-NoProfile -ExecutionPolicy RemoteSigned -File \"{path}\"", Path.GetDirectoryName(path));
    }

    /// <summary>Vrai pour l'exécutable d'un jeu. Son raccourci reste permis.</summary>
    private bool IsGameFile(string target)
    {
        var name = Path.GetFileName(Environment.ExpandEnvironmentVariables(target).Trim().Trim('"'));
        return !name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && games.IsGame(name);
    }

    /// <summary>Demande aux fenêtres d'une appli de se fermer, comme un clic sur la croix. Rien n'est tué.</summary>
    private void CloseWindows(string process)
    {
        if (games.IsGame(process))
        {
            log($"Fermeture refusée : {process} est un jeu.");
            return;
        }
        var name = process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? process : process + ".exe";
        var ids = GameWatcher.List().Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(p => p.Id).ToHashSet();
        if (ids.Count == 0) return;
        var windows = new List<nint>();
        var handle = GCHandle.Alloc(windows);
        try
        {
            PInvoke.EnumWindows(&Collect, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
        foreach (var window in windows)
        {
            uint owner;
            PInvoke.GetWindowThreadProcessId((HWND)window, &owner);
            if (ids.Contains(owner)) PInvoke.PostMessage((HWND)window, PInvoke.WM_CLOSE, default, default);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static BOOL Collect(HWND window, LPARAM state)
    {
        if (PInvoke.IsWindowVisible(window) && IsOnTaskbar(window)) ((List<nint>)GCHandle.FromIntPtr(state.Value).Target!).Add((nint)window.Value);
        return true;
    }

    /// <summary>
    /// Vrai pour une fenêtre qui a son bouton dans la barre des tâches. Le bureau et la barre elle-même appartiennent aussi à
    /// l'explorateur : leur demander de se fermer proposerait d'éteindre le PC.
    /// </summary>
    private static bool IsOnTaskbar(HWND window)
    {
        if (window == PInvoke.GetShellWindow()) return false;
        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        if (style.HasFlag(WINDOW_EX_STYLE.WS_EX_APPWINDOW)) return true;
        return !style.HasFlag(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) && PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull;
    }

    private static void Start(string target, string? arguments = null, string? folder = null)
    {
        target = Environment.ExpandEnvironmentVariables(target);
        // Un raccourci a déjà son propre dossier de démarrage : il ne faut pas l'écraser.
        if (!target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) folder ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        fixed (char* file = target, parameters = arguments, directory = folder)
        {
            SHELLEXECUTEINFOW info = default;
            info.cbSize = (uint)sizeof(SHELLEXECUTEINFOW);
            info.fMask = NoAsync | NoErrorUi;
            info.lpFile = file;
            info.lpParameters = parameters;
            info.lpDirectory = directory;
            info.nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL;
            if (PInvoke.ShellExecuteEx(&info)) return;
        }
        var error = Marshal.GetLastPInvokeError();
        if (error != Cancelled) throw new Win32Exception(error, $"{new Win32Exception(error).Message}\n{target}");
    }

    }
