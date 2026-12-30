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
        // La taille d'abord : un nom de fichier très long est coupé à droite.
        var items = new List<PlanetItem>
        {
            new($"{Drive} {StorageScan.Format(Free)} libres sur {StorageScan.Format(Total)}", "Ouvre le nettoyage de Windows", "Ouvrir", WindowsSettings)
        };
        if (Trash > 0) items.Add(new($"{StorageScan.Format(Trash)} · Corbeille", "La vide, après confirmation de Windows", "Vider", EmptyTrash));
        foreach (var file in Scan.Files.Where(f => f.Bytes >= Noteworthy))
            items.Add(new($"{StorageScan.Format(file.Bytes)} · {Path.GetFileName(file.Path)}", Path.GetDirectoryName(file.Path) ?? "", "Montrer", file.Path));
        foreach (var folder in Scan.Folders.Where(f => f.Bytes >= Noteworthy))
        {
            var name = Path.GetFileName(folder.Path);
            items.Add(new($"{StorageScan.Format(folder.Bytes)} · {s_names.GetValueOrDefault(name, name)}", "Dossier entier", "Ouvrir", folder.Path));
        }
        return items;
    }
}
