using BlackOrbital.Core;
using Microsoft.Win32;

namespace BlackOrbital.Windows;

/// <summary>Démarrage avec Windows, pour cet utilisateur seulement. Désactivé tant qu'il n'est pas demandé.</summary>
public static class StartupSetting
{
    public const string QuietOption = "--discret";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Choix fait dans l'onglet « Démarrage » du Gestionnaire des tâches : Windows le garde à part, et il l'emporte sur RunKey.
    private const string ApprovalKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static string Command => $"\"{Environment.ProcessPath}\" {QuietOption}";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return Command.Equals(key?.GetValue(AppInfo.Name) as string, StringComparison.OrdinalIgnoreCase) && !IsBlocked;
        }
    }

    // Premier octet impair : désactivé dans le Gestionnaire des tâches.
    private static bool IsBlocked
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(ApprovalKey);
            return key?.GetValue(AppInfo.Name) is byte[] { Length: > 0 } choice && (choice[0] & 1) == 1;
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(AppInfo.Name, Command);
        else key.DeleteValue(AppInfo.Name, throwOnMissingValue: false);
        // Le choix fait ici est le plus récent : il remplace celui du Gestionnaire des tâches.
        using var approval = Registry.CurrentUser.OpenSubKey(ApprovalKey, writable: true);
        approval?.DeleteValue(AppInfo.Name, throwOnMissingValue: false);
    }
}
