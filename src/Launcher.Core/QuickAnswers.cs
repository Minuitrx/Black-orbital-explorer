using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>
/// Réponses immédiates d'administration : sous-réseau IPv4, tailles, bases. Tout est calculé ici, rien ne part sur le réseau.
/// </summary>
public static partial class QuickAnswers
{
    private const string Copy = "Copier";
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Tout ce qu'on peut taper, rangé par thème, avec un exemple prêt à essayer.</summary>
    private static readonly IReadOnlyList<(string Name, string Key, string Description, PlanetItem[] Examples)> s_themes =
    [
        ("Ouvrir", "ouvrir", "Applis, fichiers, dossiers, fenêtres et sites",
        [
            Example("bloc", "Une appli, un fichier ou une fenêtre. « lance bloc » marche aussi"),
            Example("recents", "Tes derniers fichiers modifiés ou téléchargés. « recents pdf » les filtre"),
            Example("~\\", "Un dossier, parcouru au clavier : Tab entre dedans. Aussi « C:\\Windows » ou « \\\\srv01\\partage »"),
            Example("ferme bloc", "Ferme une fenêtre ouverte, par son titre ou son appli"),
            Example("yt lofi", "Un site : yt, gh, wiki, maps, trad, learn, so"),
            Example("github.com", "Une adresse, ou une recherche web"),
            Example("installe vlc", "Une appli à installer, avec winget")
        ]),
        ("Tes planètes", "planetes", "Ce qu'elles ouvrent, tes textes prêts et tes notes",
        [
            Example("dev", "Une planète, par son raccourci ou son nom"),
            Example("meta = ", "Ce qu'une planète ouvre. « meta + » ajoute une étape"),
            Example("build", "Compile ton projet et montre ses erreurs. « build = » choisit le dossier"),
            Example("sign = \"Cordialement\"", "Un texte tout prêt. « sign = clip » prend le dernier texte copié"),
            Example("clip", "Les derniers textes copiés. « clip mot » y cherche"),
            Example("clean", "Ce qui remplit le disque"),
            Example("note rappeler Paul", "Une ligne ajoutée à tes notes. « notes » les ouvre"),
            Example("scenarios", "Les fichiers du lanceur, avec « reglages » et « journal »")
        ]),
        ("Calculer", "calculer", "Calculs, mesures, couleurs, dates et heures",
        [
            Example("150+20%", "Un calcul, avec racine(2) ou 17 mod 5. « *2 » repart du dernier résultat"),
            Example("combien font 12*8", "Une phrase simple, comme « mets le son à 30 » ou « quelle heure est-il à Tokyo ? »"),
            Example("100 ht", "La TVA, dans les deux sens avec « 120 ttc »"),
            Example("moyenne 12 15 18", "Une moyenne ou une somme"),
            Example("27 pouces en cm", "Une longueur, une masse, une vitesse, une température…"),
            Example("500 go en to", "Une taille, ou une base avec 0xff"),
            Example("10 go à 100 mbps", "La durée d'une copie"),
            Example("ecran 2560x1440 27 pouces", "Un écran : finesse, format, taille. « 480 hz » donne la durée d'une image"),
            Example("nombre entre 1 et 100", "Un tirage au sort, avec « pile ou face » et « dé »"),
            Example("#ff8a1f", "Une couleur, montrée en grand et réécrite"),
            Example("dans 45 jours", "Une date, comme « 3/1/2027 », « lundi prochain » ou « il y a 2 mois »"),
            Example("jours avant noel", "Des jours comptés, ouvrés aussi. « du 4/1/2027 au 29/1/2027 », « feries », « semaine 12 »"),
            Example("8h45 à 12h30", "Des heures comptées : « 14h30 + 2h15 », plusieurs plages avec « et »"),
            Example("heure tokyo", "L'heure dans une grande ville")
        ]),
        ("Réseau", "reseau", "Sous-réseaux, ports, machines à distance",
        [
            Example("192.168.1.10/26", "Un sous-réseau : masque, plage, diffusion"),
            Example("192.168.1.0/24 en /26", "Un réseau découpé en sous-réseaux"),
            Example("50 machines", "Le plus petit masque qui suffit. « /26 » donne le masque et sa taille"),
            Example("2001:db8::1/64", "Une adresse IPv6, ou une adresse MAC"),
            Example("ip", "Les adresses de ce PC : IP, passerelle, DNS, MAC"),
            Example("c'est quoi un vlan", "La définition d'un mot du métier, écrite dans le lanceur. « vlan » seul suffit"),
            Example("100 mbps", "Le même débit en octets par seconde, et le temps pour 1 Go"),
            Example("192.168.1.10 en binaire", "Une adresse et son masque, bit par bit"),
            Example("port 3389", "Un port connu, par son numéro ou son service"),
            Example("rdp srv01", "Une machine, avec « ssh », « ping », « dns », « tnc srv01 3389 »…"),
            Example("osi", "Un aide-mémoire : les couches réseau, « rj45 » ou « fsmo »")
        ]),
        ("Windows", "windows", "Erreurs, événements, comptes, outils et réglages",
        [
            Example("erreur 0x80070005", "Un code d'erreur Windows en clair, ou « http 503 »"),
            Example("event 4625", "Un événement Windows. « event verrouillé » trouve le numéro"),
            Example("sid administrateurs", "Un identifiant de sécurité, dans les deux sens"),
            Example("uac 66050", "Un compte Active Directory : désactivé, verrouillé, mot de passe sans fin…"),
            Example("lastlogon 133485408000000000", "Une date Active Directory en clair"),
            Example("robocopy 3", "Le code de sortie de robocopy, en clair"),
            Example("commande partage", "Les commandes du métier : « débloquer un compte ad », « services linux », « vlan cisco »"),
            Example("ecran bleu 0x7e", "Un code d'arrêt de Windows, et où chercher d'abord"),
            Example("raid 5 4x4 to", "La place utile d'un RAID, et les pannes qu'il supporte"),
            Example("> ipconfig /all", "Une commande, dans un terminal"),
            Example("ipconfig /all", "Un outil de Windows se lance sans le signe >, comme « gpresult /r » ou « Get-Service »"),
            Example("pc", "Ce PC : processeur, mémoire, version de Windows"),
            Example("verrouiller", "Une action ou un réglage de Windows"),
            Example("volume 30", "Le volume, avec « volume +10 » et « muet »")
        ]),
        ("Texte et code", "texte", "Mots de passe, QR code, empreintes, encodages, Linux",
        [
            Example("mdp 20", "Un mot de passe aléatoire, hors des historiques"),
            Example("texte", "Le dernier texte copié : majuscules, tri, JSON lisible…"),
            Example("qr https://github.com", "Un QR code pour ton téléphone. « qr » seul prend le texte copié"),
            Example("base64 bonjour", "Du texte encodé ou décodé, avec « sha256 » et « url »"),
            Example("uuid", "Un identifiant aléatoire. « epoch » lit une date Unix"),
            Example("hash C:\\Windows\\notepad.exe", "L'empreinte SHA-256 d'un fichier"),
            Example("cron 0 3 * * 1", "Une planification Linux en clair, avec les prochaines dates"),
            Example("chmod 754", "Des droits Linux, en chiffres ou en lettres")
        ])
    ];

    private static readonly IReadOnlyList<PlanetItem> s_help = s_themes.SelectMany(t => t.Examples).ToList();

    private static readonly IReadOnlyList<PlanetItem> s_summary =
        [.. s_themes.Select(t => Theme(t.Name, t.Key, t.Description)), Theme("Tout voir", "tout", $"Les {s_help.Count} exemples à la suite")];

    public static IReadOnlyList<PlanetItem> For(string query)
    {
        query = query.Trim();
        if (HelpText().Match(query) is { Success: true } help && !query.Equals("aide moi", StringComparison.OrdinalIgnoreCase)) return Help(help.Groups["what"].Value);
        if (Tool(query, DateTimeOffset.Now, TimeZoneInfo.Local) is { } tool) return tool;
        return query.Length is 0 or > 64 ? []
            : Subnet(query) ?? Mask(query) ?? Raid(query) ?? Transfer(query) ?? AccountControl(query) ?? FileTime(query, TimeZoneInfo.Local) ?? Robocopy(query) ?? Memo(query) ?? SubnetV6(query) ?? HardwareAddress(query) ?? Event(query) ?? SecurityId(query) ?? CronAnswers.For(query, DateTime.Now) ?? Split(query) ?? InBinary(query) ?? StopCodes.For(query) ?? Port(query) ?? Permissions(query) ?? Error(query, SystemMessage) ?? Date(query, DateOnly.FromDateTime(DateTime.Now)) ?? Calendar(query, DateOnly.FromDateTime(DateTime.Now)) ?? Now(query, DateTimeOffset.Now) ?? Hours(query)
                ?? Screen(query) ?? Chance(query) ?? Tax(query) ?? Series(query) ?? Character(query) ?? PasswordMaker.For(query) ?? Size(query) ?? Conversion(query)
                ?? TimeIn(query, DateTimeOffset.Now, TimeZoneInfo.Local) ?? ColorAnswers.For(query) ?? Number(query) ?? [];
    }

    /// <summary>« ? » : les thèmes. « ? réseau » : ce thème, puis ce qui en parle ailleurs. « ? tout », ou un mot dont rien ne parle : tous les exemples.</summary>
    private static IReadOnlyList<PlanetItem> Help(string wanted)
    {
        var words = FuzzyMatcher.Normalize(wanted).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return s_summary;
        var theme = s_themes.Where(t => words is [var only] && only == t.Key).SelectMany(t => t.Examples);
        var found = theme.Concat(s_help.Where(h => words.All(w => FuzzyMatcher.Normalize($"{h.Name} {h.Description}").Contains(w, StringComparison.Ordinal)))).Distinct().ToList();
        return found.Count > 0 && words is not ["tout"] ? found : s_help;
    }

    [GeneratedRegex(@"^(\?|aide$|aide\s)\s*(?<what>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex HelpText();

    /// <summary>« 192.168.1.10/26 » ou « 192.168.1.10 255.255.255.192 ».</summary>
    private static List<PlanetItem>? Subnet(string query)
    {
        var match = Cidr().Match(query);
        if (!match.Success || !TryAddress(match.Groups["ip"].Value, out var address)) return null;
        int prefix;
        if (match.Groups["mask"].Success)
        {
            if (!TryAddress(match.Groups["mask"].Value, out var typed)) return null;
            prefix = System.Numerics.BitOperations.PopCount(typed);
            if (typed != MaskOf(prefix)) return null; // 255.0.255.0 n'est pas un masque
        }
        else if (!int.TryParse(match.Groups["prefix"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out prefix) || prefix > 32) return null;

        uint mask = MaskOf(prefix), network = address & mask, broadcast = network | ~mask;
        // Un /31 relie deux machines et un /32 en désigne une seule : ni réseau ni diffusion à retirer.
        var pointToPoint = prefix >= 31;
        uint first = pointToPoint ? network : network + 1, last = pointToPoint ? broadcast : broadcast - 1;
        var hosts = (long)last - first + 1;
        return
        [
            Row($"{Text(network)}/{prefix}", "Réseau"),
            Row(Text(mask), "Masque"),
            Row($"{Text(first)} - {Text(last)}", $"Plage utilisable · {hosts.ToString("#,0", French)} {(hosts > 1 ? "adresses" : "adresse")}"),
            Row(Text(broadcast), pointToPoint ? "Dernière adresse" : "Diffusion"),
            Row(Text(~mask), "Masque inversé, pour les ACL"),
            Row(KindOf(address), "Type d'adresse")
        ];
    }

    /// <summary>« 500 go en to », « 1 gio », « 100 mbit en mo ».</summary>
    private static List<PlanetItem>? Size(string query)
    {
        var match = SizeText().Match(query);
        if (!match.Success || !TryUnit(match.Groups["from"].Value, out var from)) return null;
        if (!decimal.TryParse(match.Groups["n"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)) return null;
        try
        {
            var bytes = number * from.Bytes;
            if (match.Groups["to"].Success)
                return TryUnit(match.Groups["to"].Value, out var to) ? [Row($"{Write(bytes / to.Bytes)} {to.Name}", $"{Write(number)} {from.Name}")] : null;
            return
            [
                Row($"{Write(bytes / 1_000_000_000)} Go", "Comme l'annonce un fabricant de disque, 1 Go = 1 000 000 000 octets"),
                Row($"{Write(bytes / 1_073_741_824)} Gio", "Comme l'affiche Windows sous le nom de Go"),
                Row($"{Write(bytes / 1_000_000)} Mo", "Mégaoctets"),
                Row($"{Write(bytes)} o", "Octets")
            ];
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    /// <summary>« 0xff », « 0b1010 » ou « 255 hex ».</summary>
    private static List<PlanetItem>? Number(string query)
    {
        var match = Base().Match(query);
        if (!match.Success) return null;
        ulong value;
        var parsed = match.Groups["hex"].Success ? ulong.TryParse(match.Groups["hex"].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)
            : match.Groups["bin"].Success ? ulong.TryParse(match.Groups["bin"].Value, NumberStyles.AllowBinarySpecifier, CultureInfo.InvariantCulture, out value)
            : ulong.TryParse(match.Groups["dec"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        return parsed
            ? [Row(value.ToString(CultureInfo.InvariantCulture), "Décimal"), Row($"0x{value:X}", "Hexadécimal"), Row($"0b{value:b}", "Binaire")]
            : null;
    }

    private static PlanetItem Theme(string name, string key, string description) => new(name, description, "Voir", $"? {key}", Use: ItemUse.Try);

    private static PlanetItem Example(string text, string description) => new(text, description, "Essayer", text, Use: ItemUse.Try);

    private static PlanetItem Row(string text, string description) => new(text, description, Copy, text);

    private static uint MaskOf(int prefix) => prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);

    private static string Text(uint address) => $"{address >> 24}.{address >> 16 & 255}.{address >> 8 & 255}.{address & 255}";

    private static bool TryAddress(string text, out uint address)
    {
        address = 0;
        foreach (var part in text.Split('.'))
        {
            if (!byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value)) return false;
            address = address << 8 | value;
        }
        return true;
    }

    private static string KindOf(uint address) => (address >> 24, address >> 16 & 255) switch
    {
        (10, _) or (172, >= 16 and <= 31) or (192, 168) => "Privée (RFC 1918)",
        (127, _) => "Boucle locale",
        (169, 254) => "Automatique, sans DHCP (APIPA)",
        (100, >= 64 and <= 127) => "Partagée par l'opérateur (CGNAT)",
        (>= 224 and <= 239, _) => "Multidiffusion",
        (0, _) or (>= 240, _) => "Réservée",
        _ => "Publique"
    };

    private static string Write(decimal value) => Math.Round(value, value < 10 ? 4 : 2).ToString("#,0.####", French);

    private static bool TryUnit(string text, out (string Name, decimal Bytes) unit)
    {
        unit = text.ToLowerInvariant() switch
        {
            "o" or "octet" or "octets" => ("o", 1),
            "ko" => ("Ko", 1e3m), "mo" => ("Mo", 1e6m), "go" => ("Go", 1e9m), "to" => ("To", 1e12m),
            "kio" => ("Kio", 1024m), "mio" => ("Mio", 1048576m), "gio" => ("Gio", 1073741824m), "tio" => ("Tio", 1099511627776m),
            "bit" or "bits" => ("bits", .125m), "kbit" => ("Kbit", 125m), "mbit" => ("Mbit", 125e3m), "gbit" => ("Gbit", 125e6m),
            _ => default
        };
        return unit.Name is not null;
    }

    [GeneratedRegex(@"^(?<ip>\d{1,3}(\.\d{1,3}){3})(\s*/\s*(?<prefix>\d{1,2})|\s+(?<mask>\d{1,3}(\.\d{1,3}){3}))$", RegexOptions.CultureInvariant)]
    private static partial Regex Cidr();

    [GeneratedRegex(@"^(?<n>\d+([.,]\d+)?)\s*(?<from>[a-z]+)(\s+(en|vers|to)\s+(?<to>[a-z]+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SizeText();

    [GeneratedRegex(@"^(0x(?<hex>[0-9a-f]{1,16})|0b(?<bin>[01]{1,64})|(?<dec>\d{1,20})\s*(en\s+)?(hex|hexa|bin|binaire)|(hex|hexa|bin|binaire)\s+(?<dec>\d{1,20}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Base();
}
