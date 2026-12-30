namespace BlackOrbital.Core;

/// <summary>Transforme une mesure du disque en lignes prêtes à afficher, de la plus lourde à la plus légère.</summary>
/// <param name="Drive">Nom du disque, comme « C: ».</param>
/// <param name="Trash">Taille de la corbeille.</param>
/// <param name="Scan">Dossiers et fichiers personnels.</param>
/// <param name="Programs">Dossiers d'applis et de jeux déjà pesés.</param>
/// <param name="Complete">Faux tant qu'il reste des programmes à peser.</param>
public sealed record StorageReport(string Drive, long Free, long Total, long Trash, StorageScan Scan, IReadOnlyList<SizedEntry> Programs, bool Complete = true)
{
    public const string WindowsSettings = "ms-settings:storagesense", InstalledApps = "ms-settings:appsfeatures", EmptyTrash = "corbeille:vider";
    public const long HeavyProgram = 1024L * 1024 * 1024;
    private const long Noteworthy = 50L * 1024 * 1024;

    public static readonly IReadOnlyList<PlanetItem> Pending = [new("Mesure en cours…", "Quelques secondes selon le nombre de fichiers", "", "")];

    private static readonly Dictionary<string, string> s_names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Downloads"] = "Téléchargements", ["Desktop"] = "Bureau", ["Pictures"] = "Images", ["Videos"] = "Vidéos",
        ["Music"] = "Musique", ["AppData"] = "Données des applis", ["Saved Games"] = "Parties enregistrées"
    };

    public IReadOnlyList<PlanetItem> ToItems()
    {
        var files = Scan.Files.Where(f => f.Bytes >= Noteworthy).Select(f => (Entry: f, Name: Path.GetFileName(f.Path), Description: Path.GetDirectoryName(f.Path) ?? "", Action: "Montrer", Target: f.Path));
        var folders = Scan.Folders.Where(f => f.Bytes >= Noteworthy).Select(f =>
        {
            var name = Path.GetFileName(f.Path);
            return (Entry: f, Name: s_names.GetValueOrDefault(name, name), Description: "Dossier entier", Action: "Ouvrir", Target: f.Path);
        });
        // Un programme se désinstalle : effacer son dossier à la main laisserait Windows avec des restes.
        var programs = Programs.Where(p => p.Bytes >= HeavyProgram).Select(p => (Entry: p, Name: Path.GetFileName(p.Path), Description: "Appli ou jeu, à désinstaller depuis Windows", Action: "Ouvrir", Target: InstalledApps));
        var all = files.Concat(folders).Concat(programs).OrderByDescending(e => e.Entry.Bytes).ToList();

        // Le trait compare les lignes entre elles : la plus lourde va jusqu'au bout.
        var heaviest = all.Select(e => e.Entry.Bytes).Append(Trash).Append(1).Max();
        // La taille d'abord : un nom de fichier très long est coupé à droite.
        var items = new List<PlanetItem>
        {
            new($"{Drive} {StorageScan.Format(Free)} libres sur {StorageScan.Format(Total)}", "Ouvre le nettoyage de Windows", "Ouvrir", WindowsSettings, Total > 0 ? (float)(Total - Free) / Total : 0)
        };
        if (Trash > 0) items.Add(new($"{StorageScan.Format(Trash)} · Corbeille", "La vide, après confirmation de Windows", "Vider", EmptyTrash, Part(Trash)));
        foreach (var (entry, name, description, action, target) in all)
            items.Add(new($"{StorageScan.Format(entry.Bytes)} · {name}", description, action, target, Part(entry.Bytes)));
        if (!Complete) items.Insert(1, new("Applis et jeux : mesure en cours…", "Le reste est déjà juste en dessous", "", ""));
        return items;

        float Part(long bytes) => (float)bytes / heaviest;
    }
}
