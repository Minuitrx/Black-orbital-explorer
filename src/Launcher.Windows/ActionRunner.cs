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

    /// <summary>Lance une appli en administrateur. Windows demande lui-même l'accord. Jamais pour un jeu.</summary>
    public void OpenAsAdmin(string name, string target)
    {
        if (IsGameFile(target) || games.IsGame(Path.GetFileNameWithoutExtension(target)))
            log($"Lancement en administrateur refusé : {name} est un jeu, il passe par son raccourci officiel.");
        else Run(name, () => Start(target, verb: "runas"));
    }

    /// <summary>Montre un fichier ou un dossier dans l'explorateur, sans l'ouvrir.</summary>
    public void Reveal(string path) => Run("Explorateur", () => ShowInExplorer(path));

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
                case OpenStep open when IsGameFile(open.Target) || games.MentionsGame(open.Args ?? ""):
                    log($"Ouverture refusée : {open.Target} est un jeu, il passe par son raccourci officiel.");
                    break;
                case OpenStep open:
                    Start(open.Target, open.Args is null ? null : Environment.ExpandEnvironmentVariables(open.Args));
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

    /// <summary>Ouvre un emplacement tapé, comme la fenêtre Exécuter de Windows. Il peut être privé : il n'entre pas dans le journal.</summary>
    public void OpenPath(string target) => OnShellThread(() =>
    {
        if (IsGameFile(target))
        {
            log("Ouverture refusée : cet emplacement est un jeu, il passe par son raccourci officiel.");
            Tell("Cet emplacement est un jeu de ta liste.\n\nLe lanceur n'agit jamais sur un jeu : il passe seulement par son raccourci officiel.");
            return;
        }
        try
        {
            Start(target);
            log("Emplacement ouvert.");
        }
        catch (Win32Exception e)
        {
            log("Emplacement introuvable ou refusé par Windows.");
            Tell($"Cet emplacement n'a pas pu s'ouvrir.\n\n{e.Message}");
        }
    }, log);

    /// <summary>Ouvre le Bureau à distance de Windows. Le nom de la machine n'entre pas dans le journal.</summary>
    public void RemoteDesktop(string host) =>
        Run("Bureau à distance", () => Start(Path.Combine(Environment.SystemDirectory, "mstsc.exe"), $"/v:{host}"));

    /// <summary>Lance une ligne tapée dans PowerShell, et laisse la fenêtre ouverte. La ligne peut contenir un secret : elle n'entre pas dans le journal.</summary>
    public void Terminal(string line, bool admin)
    {
        if (games.MentionsGame(line))
        {
            log("Commande refusée : elle nomme un jeu, qui passe par son raccourci officiel.");
            OnShellThread(() => Tell("Cette commande nomme un jeu de ta liste.\n\nLe lanceur n'agit jamais sur un jeu : il passe seulement par son raccourci officiel."), log);
            return;
        }
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        // PowerShell retire une couche de guillemets : ceux de la ligne sont protégés, avec les barres obliques qui les précèdent.
        var safe = System.Text.RegularExpressions.Regex.Replace(line, "(\\\\*)\"", "$1$1\\\"");
        Run("Terminal", () => Start(powershell, $"-NoLogo -NoExit -Command {safe}", verb: admin ? "runas" : null));
    }

    /// <summary>Suite donnée à une ligne de la planète « Libérer de l'espace ».</summary>
    public void OpenStorageItem(string target) => Run("Stockage", () =>
    {
        if (target == StorageReport.EmptyTrash) StorageProbe.EmptyTrash();
        else if (File.Exists(target)) ShowInExplorer(target);
        else Start(target);
    });

    /// <summary>Passe à une fenêtre déjà ouverte. Son titre peut être privé : il n'entre pas dans le journal.</summary>
    public void SwitchTo(nint window) => log(WindowList.Show(window) ? "Fenêtre affichée." : "Fenêtre introuvable ou refusée par Windows.");

    /// <summary>Demande à des fenêtres choisies de se fermer. Leur titre peut être privé : il n'entre pas dans le journal.</summary>
    public void CloseWindows(IReadOnlyList<nint> windows)
    {
        var names = GameWatcher.List().ToDictionary(p => p.Id, p => p.Name);
        // Un numéro de fenêtre peut resservir : le propriétaire est vérifié juste avant.
        foreach (var window in windows.Where(w => names.TryGetValue(WindowList.OwnerOf(w), out var name) && !games.IsGame(name)))
            PInvoke.PostMessage((HWND)window, PInvoke.WM_CLOSE, default, default);
        log($"Fermeture demandée : {windows.Count} fenêtre(s).");
    }

    /// <summary>Règle le volume général de Windows. Aucune touche n'est simulée.</summary>
    /// <param name="percent">Volume ou écart. Null : coupe ou remet le son.</param>
    public void Volume(int? percent, bool relative) => OnShellThread(() =>
    {
        if (SoundVolume.Change(percent, relative) is { } now) log($"Volume réglé : {now}.");
        else
        {
            log("Volume : aucune sortie audio.");
            Tell("Windows ne trouve aucune sortie audio.\n\nTape « son » pour ouvrir les réglages du son.");
        }
    }, log);

    public void Power(string name, PowerAction action) => Run(name, () =>
    {
        // Verrouiller et mettre en veille, même prolongée, ne perdent rien. Le reste ferme des applis : il faut un accord.
        if (action is not (PowerAction.Lock or PowerAction.Sleep or PowerAction.Hibernate) && !Ask($"{name} maintenant ?\n\nWindows demandera aux applis ouvertes de se fermer."))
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
            case PowerAction.Hibernate:
                if (!PInvoke.SetSuspendState(true, false, false)) throw new Win32Exception(Marshal.GetLastPInvokeError(), "Windows refuse la veille prolongée. Elle s'active avec « powercfg /hibernate on », en administrateur.");
                break;
            // Sans délai ni /f : une appli qui a un travail non enregistré peut encore arrêter Windows.
            case PowerAction.SignOut:
                Start(shutdown, "/l");
                break;
            case PowerAction.Restart:
                Start(shutdown, "/r /t 0");
                break;
            // Refusé sans droits d'administrateur : Windows les demande.
            case PowerAction.RestartToFirmware:
                Start(shutdown, "/r /fw /t 0", verb: "runas");
                break;
            case PowerAction.ShutDown:
                Start(shutdown, "/s /t 0");
                break;
        }
    });

    /// <summary>Ouvre un fichier de réglages dans le Bloc-notes.</summary>
    public void Edit(string path) => Run("Bloc-notes", () => Start(Path.Combine(Environment.SystemDirectory, "notepad.exe"), $"\"{path}\""));

    /// <summary>
    /// Montre une erreur dans son fichier : à la bonne ligne avec VS Code, sinon dans le Bloc-notes. Jamais par le double-clic de Windows, qui
    /// lancerait un script au lieu de l'ouvrir.
    /// </summary>
    /// <param name="place">Chemin, puis « | » et le numéro de ligne.</param>
    public void OpenCode(string place) => Run("Fichier en erreur", () =>
    {
        var bar = place.LastIndexOf('|');
        var (file, line) = bar < 0 ? (place, "0") : (place[..bar], place[(bar + 1)..]);
        if (!File.Exists(file)) throw new Win32Exception(2, "Ce fichier n'existe plus.");
        var editor = new[] { Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ProgramFiles }
            .Select(f => Path.Combine(Environment.GetFolderPath(f), f == Environment.SpecialFolder.LocalApplicationData ? "Programs" : "", "Microsoft VS Code", "Code.exe")).FirstOrDefault(File.Exists);
        if (editor is not null) Start(editor, line == "0" ? $"\"{file}\"" : $"--goto \"{file}:{line}\"");
        else Start(Path.Combine(Environment.SystemDirectory, "notepad.exe"), $"\"{file}\"");
    });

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
        var name = Path.GetFileName(Environment.ExpandEnvironmentVariables(target).Trim().Trim('"').TrimEnd('.', ' '));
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
        foreach (var window in WindowList.OnTaskbar().Where(w => ids.Contains(WindowList.OwnerOf(w))))
            PInvoke.PostMessage((HWND)window, PInvoke.WM_CLOSE, default, default);
    }

    private static void ShowInExplorer(string path) =>
        Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{path}\"");

    private static void Start(string target, string? arguments = null, string? folder = null, string? verb = null)
    {
        target = Environment.ExpandEnvironmentVariables(target);
        // Un raccourci a déjà son propre dossier de démarrage : il ne faut pas l'écraser.
        if (!target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) folder ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        fixed (char* file = target, parameters = arguments, directory = folder, how = verb)
        {
            SHELLEXECUTEINFOW info = default;
            info.cbSize = (uint)sizeof(SHELLEXECUTEINFOW);
            info.fMask = NoAsync | NoErrorUi;
            info.lpVerb = how;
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
