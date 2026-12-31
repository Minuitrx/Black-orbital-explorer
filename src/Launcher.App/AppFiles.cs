using System.Text;
using BlackOrbital.Core;

namespace BlackOrbital.App;

/// <summary>Réglages et journal, dans le profil de l'utilisateur. Le texte tapé n'est jamais écrit.</summary>
internal static class AppFiles
{
    private const long MaxJournalBytes = 256 * 1024;
    private static readonly Lock s_journal = new();

    public static string SettingsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Name, "reglages.json");

    public static string ScenariosPath { get; } = Path.Combine(Path.GetDirectoryName(SettingsPath)!, "scenarios.json");

    private static string UsagePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Name, "usage.json");

    /// <summary>Scénarios fournis avec l'exécutable.</summary>
    public static string DefaultScenarios => Encoding.UTF8.GetString(Resources.Get("scenarios.json")).TrimStart('\uFEFF');

    public static string JournalPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Name, "journal.txt");

    /// <summary>Notes rapides, dans Documents : elles sont à l'utilisateur, pas au lanceur.</summary>
    public static string NotesPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Notes rapides.txt");

    /// <summary>Ajoute une ligne datée aux notes. Son texte n'entre pas dans le journal.</summary>
    public static bool AddNote(string text)
    {
        try
        {
            File.AppendAllText(NotesPath, $"{DateTime.Now:dd/MM/yyyy HH:mm}  {text}{Environment.NewLine}", Encoding.UTF8);
            Log("Note ajoutée.");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Note non enregistrée : {e.Message}");
            return false;
        }
    }

    /// <summary>Crée le fichier de notes s'il n'existe pas : le Bloc-notes demanderait quoi en faire.</summary>
    public static void EnsureNotes()
    {
        try
        {
            if (!File.Exists(NotesPath)) File.WriteAllText(NotesPath, "", Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Notes inaccessibles : {e.Message}");
        }
    }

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

    /// <summary>Date du fichier de réglages, pour savoir s'il a changé.</summary>
    public static DateTime SettingsChangedAt() => File.GetLastWriteTimeUtc(SettingsPath);

    /// <summary>Texte des réglages, ou null si le fichier est absent ou en cours d'écriture par l'éditeur.</summary>
    public static string? ReadSettings()
    {
        try
        {
            return File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Lit les scénarios, et crée le fichier d'exemple s'il n'existe pas. Null si le fichier est verrouillé par une autre application.</summary>
    public static ScenarioLoadResult? LoadScenarios()
    {
        try
        {
            if (File.Exists(ScenariosPath)) return ScenarioFile.Parse(File.ReadAllText(ScenariosPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenariosPath)!);
            File.WriteAllText(ScenariosPath, DefaultScenarios, Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Scénarios inaccessibles : {e.Message}");
            return null;
        }
        return ScenarioFile.Parse(DefaultScenarios);
    }

    /// <summary>
    /// Règle ce qu'une planète ouvre. L'ancien fichier reste à côté, sous le nom scenarios.json.bak. Faux si rien n'a été écrit : le fichier
    /// contient une faute, et le remplacer perdrait ce que l'utilisateur y a mis.
    /// </summary>
    public static bool Assign(CommandAction.Assign change)
    {
        try
        {
            var before = File.Exists(ScenariosPath) ? File.ReadAllText(ScenariosPath) : "[]";
            if (Assignment.Write(before, change) is not { } after) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenariosPath)!);
            if (File.Exists(ScenariosPath)) File.Copy(ScenariosPath, ScenariosPath + ".bak", overwrite: true);
            File.WriteAllText(ScenariosPath + ".tmp", after, Encoding.UTF8);
            File.Move(ScenariosPath + ".tmp", ScenariosPath, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Scénarios non enregistrés : {e.Message}");
            return false;
        }
    }

    /// <summary>Date du fichier de scénarios, pour savoir s'il a changé.</summary>
    public static DateTime ScenariosChangedAt() => File.GetLastWriteTimeUtc(ScenariosPath);

    public static string? LoadUsage()
    {
        try
        {
            return File.Exists(UsagePath) ? File.ReadAllText(UsagePath) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Usage illisible : {e.Message}");
            return null;
        }
    }

    /// <summary>Écrit à côté puis remplace : une coupure de courant ne laisse jamais un fichier à moitié écrit.</summary>
    public static void SaveUsage(string json)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(UsagePath)!);
            File.WriteAllText(UsagePath + ".tmp", json);
            File.Move(UsagePath + ".tmp", UsagePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log($"Usage non enregistré : {e.Message}");
        }
    }

    /// <summary>Ajoute une ligne au journal, depuis n'importe quel fil : deux écritures en même temps en perdraient une.</summary>
    public static void Log(string message)
    {
        lock (s_journal)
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
}
