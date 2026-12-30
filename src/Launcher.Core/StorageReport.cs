namespace BlackOrbital.Core;

/// <summary>Transforme une mesure du disque en lignes prêtes à afficher, de la plus utile à la moins utile.</summary>
/// <param name="Drive">Nom du disque, comme « C: ».</param>
/// <param name="Trash">Taille de la corbeille.</param>
public sealed record StorageReport(string Drive, long Free, long Total, long Trash, StorageScan Scan)
{
    public const string WindowsSettings = "ms-settings:storagesense", EmptyTrash = "corbeille:vider";
    private const long Noteworthy = 50L * 1024 * 1024;

    public static readonly IReadOnlyList<PlanetItem> Pending = [new("Mesure en cours…", "Quelques secondes selon le nombre de fichiers", "", "")];

    private static readonly Dictionary<string, string> s_names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Downloads"] = "Téléchargements", ["Desktop"] = "Bureau", ["Pictures"] = "Images", ["Videos"] = "Vidéos",
        ["Music"] = "Musique", ["AppData"] = "Données des applis", ["Saved Games"] = "Parties enregistrées"
    };

    public IReadOnlyList<PlanetItem> ToItems()
    {
        var files = Scan.Files.Where(f => f.Bytes >= Noteworthy).ToList();
        var folders = Scan.Folders.Where(f => f.Bytes >= Noteworthy).ToList();
        // Le trait compare les lignes entre elles : la plus lourde va jusqu'au bout.
        var heaviest = files.Concat(folders).Select(e => e.Bytes).Append(Trash).Append(1).Max();
        // La taille d'abord : un nom de fichier très long est coupé à droite.
        var items = new List<PlanetItem>
        {
            new($"{Drive} {StorageScan.Format(Free)} libres sur {StorageScan.Format(Total)}", "Ouvre le nettoyage de Windows", "Ouvrir", WindowsSettings, Total > 0 ? (float)(Total - Free) / Total : 0)
        };
        if (Trash > 0) items.Add(new($"{StorageScan.Format(Trash)} · Corbeille", "La vide, après confirmation de Windows", "Vider", EmptyTrash, Part(Trash)));
        foreach (var file in files)
            items.Add(new($"{StorageScan.Format(file.Bytes)} · {Path.GetFileName(file.Path)}", Path.GetDirectoryName(file.Path) ?? "", "Montrer", file.Path, Part(file.Bytes)));
        foreach (var folder in folders)
        {
            var name = Path.GetFileName(folder.Path);
            items.Add(new($"{StorageScan.Format(folder.Bytes)} · {s_names.GetValueOrDefault(name, name)}", "Dossier entier", "Ouvrir", folder.Path, Part(folder.Bytes)));
        }
        return items;

        float Part(long bytes) => (float)bytes / heaviest;
    }
}
