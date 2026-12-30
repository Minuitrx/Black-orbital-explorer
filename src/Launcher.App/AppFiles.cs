using System.Text;
using BlackOrbital.Core;

namespace BlackOrbital.App;

/// <summary>Réglages et journal, dans le profil de l'utilisateur. Le texte tapé n'est jamais écrit.</summary>
internal static class AppFiles
{
    private const long MaxJournalBytes = 256 * 1024;

    public static string SettingsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Name, "reglages.json");

    public static string JournalPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Name, "journal.txt");

    /// <summary>Lit les réglages, et crée le fichier au premier lancement pour qu'il soit facile à modifier.</summary>
    public static LauncherSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath)) return LauncherSettings.Parse(File.ReadAllText(SettingsPath));
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, LauncherSettings.DefaultJson, Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Réglages inaccessibles : {e.Message}");
        }
        return LauncherSettings.Parse(null);
    }

    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(JournalPath)!);
            var file = new FileInfo(JournalPath);
            if (file.Exists && file.Length > MaxJournalBytes) file.Delete();
            File.AppendAllText(JournalPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Le journal est un confort : le lanceur continue sans lui.
        }
    }
}
