using BlackOrbital.Core;
using Microsoft.Win32;

namespace BlackOrbital.Windows;

/// <summary>Démarrage avec Windows, pour cet utilisateur seulement. Désactivé tant qu'il n'est pas demandé.</summary>
public static class StartupSetting
{
    public const string QuietOption = "--discret";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static string Command => $"\"{Environment.ProcessPath}\" {QuietOption}";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return Command.Equals(key?.GetValue(AppInfo.Name) as string, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(AppInfo.Name, Command);
        else key.DeleteValue(AppInfo.Name, throwOnMissingValue: false);
    }
}
