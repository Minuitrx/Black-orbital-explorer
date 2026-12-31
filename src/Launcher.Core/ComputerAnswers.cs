using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Ce que le PC dit de lui-même. Un champ vide est absent de la réponse.</summary>
public sealed record ComputerFacts(string Name, string User, string Windows, string Build, TimeSpan Uptime, long MemoryUsed, long MemoryTotal, string Processor,
    string Graphics, string GraphicsDriver, string Board, string Bios, string Drive, long DriveFree, long DriveTotal);

/// <summary>« pc » : les informations qu'on demande toujours avant de dépanner une machine, prêtes à copier.</summary>
public static class ComputerAnswers
{
    /// <summary>Un mot, et le début de la description de sa ligne.</summary>
    private static readonly Dictionary<string, string> s_parts = new(StringComparer.Ordinal)
    {
        ["pc"] = "", ["systeminfo"] = "", ["winver"] = "", ["cpu"] = "Processeur", ["processeur"] = "Processeur", ["gpu"] = "Carte graphique", ["carte graphique"] = "Carte graphique",
        ["pilote graphique"] = "Carte graphique", ["ram"] = "Mémoire", ["memoire vive"] = "Mémoire", ["carte mere"] = "Carte mère", ["uptime"] = "Allumé"
    };

    public static bool Asks(string query) => s_parts.ContainsKey(FuzzyMatcher.Normalize(query.Trim()));

    /// <summary>« gpu » : la carte graphique d'abord, puis le reste de la fiche.</summary>
    public static IReadOnlyList<PlanetItem> Focus(IReadOnlyList<PlanetItem> rows, string query) =>
        s_parts.GetValueOrDefault(FuzzyMatcher.Normalize(query.Trim())) is { Length: > 0 } part ? [.. rows.OrderByDescending(r => r.Description.StartsWith(part, StringComparison.Ordinal))] : rows;

    public static IReadOnlyList<PlanetItem> Describe(ComputerFacts pc)
    {
        List<PlanetItem> rows =
        [
            Row(pc.Windows, pc.Build.Length > 0 ? $"Version {pc.Build}" : "Version de Windows"),
            Row(pc.Processor, "Processeur"),
            Row(pc.Graphics, pc.GraphicsDriver.Length > 0 ? $"Carte graphique · pilote {pc.GraphicsDriver}" : "Carte graphique"),
            Row($"{StorageScan.Format(pc.MemoryUsed)} sur {StorageScan.Format(pc.MemoryTotal)}", "Mémoire utilisée") with { Share = Share(pc.MemoryUsed, pc.MemoryTotal) },
            Row(pc.DriveTotal > 0 ? $"{StorageScan.Format(pc.DriveFree)} libres sur {StorageScan.Format(pc.DriveTotal)}" : "", $"Disque {pc.Drive}") with { Share = Share(pc.DriveTotal - pc.DriveFree, pc.DriveTotal) },
            Row(Duration(pc.Uptime), $"Allumé depuis le {(DateTime.Now - pc.Uptime).ToString("dddd d MMMM à HH:mm", CultureInfo.GetCultureInfo("fr-FR"))}"),
            Row(pc.Board, "Carte mère"),
            Row(pc.Bios, "BIOS"),
            Row(pc.Name, "Nom du PC"),
            Row(pc.User, "Utilisateur")
        ];
        rows.RemoveAll(r => r.Name.Length == 0);
        // Tout d'un coup, pour un ticket ou un message.
        rows.Add(new("Tout copier", "Une ligne par information", "Copier", string.Join(Environment.NewLine, rows.Select(r => $"{r.Description} : {r.Name}"))));
        return rows;

        static PlanetItem Row(string text, string description) => new(text, description, "Copier", text);
        static float Share(long part, long whole) => whole > 0 ? (float)Math.Clamp((double)part / whole, 0, 1) : 0;
    }

    private static string Duration(TimeSpan time) => time.TotalDays >= 1 ? $"{(int)time.TotalDays} j {time.Hours} h" : time.TotalHours >= 1 ? $"{time.Hours} h {time.Minutes} min" : $"{time.Minutes} min";
}
