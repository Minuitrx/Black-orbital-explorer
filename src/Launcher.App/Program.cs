using BlackOrbital.App;
using BlackOrbital.Core;
using BlackOrbital.Windows;
using global::Windows.Win32;
using global::Windows.Win32.UI.WindowsAndMessaging;

const string checkOption = "--controle", softwareOption = "--logiciel";

var software = args.Contains(softwareOption);
var check = Array.IndexOf(args, checkOption);
if (check >= 0)
{
    var folder = check + 1 < args.Length && !args[check + 1].StartsWith("--") ? args[check + 1] : Path.Combine(AppContext.BaseDirectory, "controle");
    return new SelfCheck(folder, software).Run();
}

var settings = AppFiles.LoadSettings();
if (settings.Warning is not null)
{
    AppFiles.Log(settings.Warning);
    Say($"{settings.Warning}\n\n{settings.Hotkey.Label} est utilisé en attendant.\n\nFichier : {AppFiles.SettingsPath}", MESSAGEBOX_STYLE.MB_ICONWARNING);
}

using var single = new Mutex(true, @"Local\BlackOrbitalExplorer", out var first);
if (!first)
{
    // Relancé alors qu'il tourne : la scène s'ouvre, comme pour n'importe quelle appli. Au démarrage de Windows, rien à faire.
    if (args.Contains(StartupSetting.QuietOption)) return 0;
    PInvoke.AllowSetForegroundWindow(LauncherWindow.AnyProcess);
    var running = PInvoke.FindWindow(LauncherWindow.ClassName, null);
    if (running.IsNull || !PInvoke.PostMessage(running, LauncherWindow.OpenMessage, default, default))
        Say($"{AppInfo.Name} tourne déjà, mais ne répond pas.\n\nQuitte-le avec son icône près de l'horloge, puis relance.", MESSAGEBOX_STYLE.MB_ICONWARNING);
    return 0;
}

try
{
    using var window = new LauncherWindow(settings, software);
    if (!window.Start())
    {
        AppFiles.Log($"Raccourci {settings.Hotkey.Label} déjà pris.");
        Say($"{settings.Hotkey.Label} est déjà utilisé par une autre application.\n\nChoisis un autre raccourci dans ce fichier, puis relance :\n{AppFiles.SettingsPath}",
            MESSAGEBOX_STYLE.MB_ICONWARNING);
        return 1;
    }
    AppFiles.Log($"Prêt · version {AppVersion.Label} · raccourci {settings.Hotkey.Label} · mémoire privée {ProcessMeter.PrivateMegabytes():0.0} Mo");
    if (args.Contains(StartupSetting.QuietOption)) { if (!args.Contains("--froid")) window.Rehearse(); }
    else window.Open();
    window.Run();
    AppFiles.Log("Arrêt demandé.");
    return 0;
}
catch (Exception e)
{
    AppFiles.Log($"Arrêt sur erreur : {e}");
    Say($"{AppInfo.Name} n'a pas pu démarrer.\n\n{e.Message}\n\nDétails : {AppFiles.JournalPath}", MESSAGEBOX_STYLE.MB_ICONERROR);
    return 1;
}

static MESSAGEBOX_RESULT Say(string text, MESSAGEBOX_STYLE style) => PInvoke.MessageBox(default, text, AppInfo.Name, style);
