using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Réponses d'atelier : masques, RAID, durée d'une copie, comptes et dates d'Active Directory, robocopy, câblage et modèle OSI.</summary>
public static partial class QuickAnswers
{
    /// <summary>« /26 », « masque 255.255.255.192 » ou « 50 machines » : le masque, sans avoir d'adresse.</summary>
    private static List<PlanetItem>? Mask(string query)
    {
        int prefix;
        if (HostsText().Match(query) is { Success: true } wanted)
        {
            if (!long.TryParse(wanted.Groups["n"].Value.Replace(" ", ""), NumberStyles.None, CultureInfo.InvariantCulture, out var hosts) || hosts is < 1 or > uint.MaxValue - 1) return null;
            prefix = 30;
            while ((1L << (32 - prefix)) - 2 < hosts) prefix--;
        }
        else
        {
            var match = MaskText().Match(query);
            if (!match.Success) return null;
            if (match.Groups["prefix"].Success)
            {
                if (!int.TryParse(match.Groups["prefix"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out prefix) || prefix > 32) return null;
            }
            else
            {
                if (!TryAddress(match.Groups["mask"].Value, out var typed)) return null;
                prefix = System.Numerics.BitOperations.PopCount(typed);
                // Un masque inversé, comme 0.0.0.63, se lit à l'envers. 0.0.0.0 ne dit rien : c'est « toutes les adresses » ou « cette adresse ».
                if (typed < 0x80000000 && typed != 0) (typed, prefix) = (~typed, 32 - prefix);
                if (typed != MaskOf(prefix) || prefix == 0) return null; // une adresse, pas un masque
            }
        }
        var usable = prefix switch { 32 => 1, 31 => 2, _ => (1L << (32 - prefix)) - 2 };
        return
        [
            Row($"/{prefix}", "Préfixe"),
            Row(Text(MaskOf(prefix)), "Masque"),
            Row($"{usable.ToString("#,0", French)} {(usable > 1 ? "adresses utilisables" : "adresse utilisable")}", prefix < 31 ? "Sans le réseau ni la diffusion" : prefix == 31 ? "Un lien entre deux machines" : "Une seule machine"),
            Row(Text(~MaskOf(prefix)), "Masque inversé, pour les ACL")
        ];
    }

    /// <summary>« raid 5 4x4 to » : la place utile et le nombre de disques qui peuvent lâcher.</summary>
    private static List<PlanetItem>? Raid(string query)
    {
        var match = RaidText().Match(query);
        if (!match.Success || !int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var disks)) return null;
        if (!decimal.TryParse(match.Groups["size"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var size)) return null;
        var level = match.Groups["level"].Value;
        var (least, useful, spare) = level switch
        {
            "0" => (2, disks, "Aucune panne permise : un disque perdu, tout est perdu"),
            "1" => (2, 1, disks == 2 ? "Un disque peut lâcher" : $"{disks - 1} disques peuvent lâcher"),
            "5" => (3, disks - 1, "Un disque peut lâcher"),
            "6" => (4, disks - 2, "Deux disques peuvent lâcher"),
            _ => (4, disks / 2, "Un disque peut lâcher, plusieurs s’ils sont dans des paires différentes")
        };
        if (disks < least) return [Row($"Il faut au moins {least} disques", $"Pour un RAID {level}")];
        if (level == "10" && disks % 2 == 1) return [Row("Il faut un nombre pair de disques", "Un RAID 10 marche par paires")];
        var unit = match.Groups["unit"].Value.ToLowerInvariant() == "to" ? "To" : "Go";
        var bytes = useful * size * (unit == "To" ? 1e12m : 1e9m);
        var windows = bytes >= 1099511627776m ? $"{Write(bytes / 1099511627776m)} To" : $"{Write(bytes / 1073741824m)} Go";
        return
        [
            Row($"{Write(useful * size)} {unit} utiles", $"RAID {level} de {disks} disques de {Write(size)} {unit}, soit {Write(100m * useful / disks)} % de la place"),
            Row(spare, "En cas de panne. Un RAID ne remplace pas une sauvegarde"),
            Row(windows, "Ce que Windows affichera, avant formatage")
        ];
    }

    /// <summary>« 10 go à 100 mbps » : la durée d'une copie. « b » compte des bits, « o » des octets.</summary>
    private static List<PlanetItem>? Transfer(string query)
    {
        if (Rate(query) is { } alone) return alone;
        var match = TransferText().Match(query);
        if (!match.Success || !TryUnit(match.Groups["size"].Value, out var size)) return null;
        if (!decimal.TryParse(match.Groups["n"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            || !decimal.TryParse(match.Groups["speed"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var speed) || speed == 0) return null;
        var bits = match.Groups["kind"].Value.ToLowerInvariant() is not "o";
        var scale = char.ToLowerInvariant(match.Groups["scale"].Value[0]) switch { 'k' => 1e3m, 'm' => 1e6m, _ => 1e9m };
        var rate = speed * scale / (bits ? 8 : 1);
        var seconds = number * size.Bytes / rate;
        if (seconds > 3_000_000_000) return null;
        return
        [
            Row(Lasting(seconds), $"Au mieux : {Write(number)} {size.Name} à {Write(speed)} {match.Groups["scale"].Value.ToUpperInvariant()}{(bits ? "bit/s" : "o/s")}"),
            Row(Lasting(seconds / .8m), "Plus réaliste, avec 20 % de pertes"),
            Row($"{Write(rate / 1e6m)} Mo/s", "Débit, en octets")
        ];

        static string Lasting(decimal seconds)
        {
            if (seconds < 1) return "Moins d’une seconde";
            var time = TimeSpan.FromSeconds((double)Math.Round(seconds));
            return time.TotalDays >= 1 ? $"{(int)time.TotalDays} j {time.Hours} h" : time.TotalHours >= 1 ? $"{time.Hours} h {time.Minutes:00} min"
                : time.TotalMinutes >= 1 ? $"{time.Minutes} min {time.Seconds:00} s" : $"{time.Seconds} s";
        }
    }

    /// <summary>« 100 mbps » ou « 2,5 gbit/s en mo/s » : le même débit en bits et en octets, et le temps pour un gigaoctet.</summary>
    private static List<PlanetItem>? Rate(string query)
    {
        var match = RateText().Match(query);
        if (!match.Success || !decimal.TryParse(match.Groups["speed"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var speed) || speed == 0) return null;
        // « MB/s », avec un grand B, compte des octets en anglais.
        var bits = match.Groups["kind"].Value is not ("o" or "O" or "B");
        var megabits = speed * char.ToLowerInvariant(match.Groups["scale"].Value[0]) switch { 'k' => .001m, 'm' => 1, _ => 1000 } * (bits ? 1 : 8);
        var bytes = Row(megabits >= 8000 ? $"{Write(megabits / 8000)} Go/s" : $"{Write(megabits / 8)} Mo/s", "En octets, comme l’affiche Windows");
        var wire = Row(megabits >= 1000 ? $"{Write(megabits / 1000)} Gbit/s" : $"{Write(megabits)} Mbit/s", "En bits, comme l’annonce un fournisseur");
        return [.. bits ? (PlanetItem[])[bytes, wire] : [wire, bytes], Row($"{Write(Math.Round(8000 / megabits, 2))} s", "Pour 1 Go, au mieux")];
    }

    [GeneratedRegex(@"^(?<speed>\d{1,6}([.,]\d{1,3})?)\s*(?<scale>[kmgKMG])(?<kind>[bB]|[bB]its?|[oO])(/s|ps)(\s+en\s+[kmgKMG]?([bBoO]|[bB]its?)(/s|ps)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex RateText();

    /// <summary>Drapeaux de l'attribut userAccountControl, dans la documentation de Microsoft.</summary>
    private static readonly (int Bit, string Name, string Meaning)[] s_account =
    [
        (0x2, "ACCOUNTDISABLE", "Compte désactivé"), (0x10, "LOCKOUT", "Compte verrouillé"), (0x20, "PASSWD_NOTREQD", "Peut se passer de mot de passe"),
        (0x40, "PASSWD_CANT_CHANGE", "Ne peut pas changer son mot de passe"), (0x80, "ENCRYPTED_TEXT_PWD_ALLOWED", "Mot de passe stocké de façon réversible"),
        (0x200, "NORMAL_ACCOUNT", "Compte d’utilisateur ordinaire"), (0x800, "INTERDOMAIN_TRUST_ACCOUNT", "Relation d’approbation entre domaines"),
        (0x1000, "WORKSTATION_TRUST_ACCOUNT", "Ordinateur membre du domaine"), (0x2000, "SERVER_TRUST_ACCOUNT", "Contrôleur de domaine"),
        (0x10000, "DONT_EXPIRE_PASSWORD", "Le mot de passe n’expire jamais"), (0x40000, "SMARTCARD_REQUIRED", "Carte à puce exigée"),
        (0x80000, "TRUSTED_FOR_DELEGATION", "Approuvé pour la délégation Kerberos"), (0x100000, "NOT_DELEGATED", "Compte sensible, ne peut pas être délégué"),
        (0x200000, "USE_DES_KEY_ONLY", "Chiffrement DES seulement, à éviter"), (0x400000, "DONT_REQ_PREAUTH", "Sans préauthentification Kerberos, à éviter"),
        (0x800000, "PASSWORD_EXPIRED", "Mot de passe expiré"), (0x1000000, "TRUSTED_TO_AUTH_FOR_DELEGATION", "Peut s’authentifier au nom d’un autre"),
        (0x4000000, "PARTIAL_SECRETS_ACCOUNT", "Contrôleur de domaine en lecture seule")
    ];

    /// <summary>« uac 514 » : ce que dit l'attribut userAccountControl d'un compte Active Directory.</summary>
    private static List<PlanetItem>? AccountControl(string query)
    {
        var match = AccountText().Match(query);
        if (!match.Success || !int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value == 0) return null;
        var rows = s_account.Where(f => (value & f.Bit) != 0).Select(f => Row(f.Meaning, $"{f.Name} · {f.Bit}")).ToList();
        var known = s_account.Aggregate(0, (all, f) => all | f.Bit);
        if ((value & ~known) != 0) rows.Add(Row($"Autres drapeaux : {value & ~known}", "Rares ou non documentés"));
        return rows;
    }

    /// <summary>« filetime 133485408000000000 » : les dates d'Active Directory, comme lastLogonTimestamp ou pwdLastSet.</summary>
    public static IReadOnlyList<PlanetItem>? FileTime(string query, TimeZoneInfo here)
    {
        var match = FileTimeText().Match(query);
        if (!match.Success || !long.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)) return null;
        if (ticks == 0 && query.StartsWith("pwd", StringComparison.OrdinalIgnoreCase)) return [Row("À changer à la prochaine connexion", "0 : le mot de passe doit être renouvelé")];
        if (ticks is 0 or long.MaxValue) return [Row("Jamais", ticks == 0 ? "0 : aucune date enregistrée" : "Valeur maximale : n’expire pas")];
        if (ticks > DateTime.MaxValue.Ticks - DateTime.FromFileTimeUtc(0).Ticks) return null;
        var utc = new DateTimeOffset(DateTime.FromFileTimeUtc(ticks));
        if (utc.Year > 9998) return null; // un fuseau pourrait dépasser la fin du calendrier
        var local = TimeZoneInfo.ConvertTime(utc, here);
        return
        [
            Row(local.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), $"{Ordinal(local.ToString("dddd d MMMM yyyy", French))}, heure d’ici"),
            Row(utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC", "Heure universelle"),
            Row(utc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), "Date Unix")
        ];
    }

    /// <summary>« robocopy 3 » : le code de sortie, une somme de drapeaux. Au-dessous de 8, rien n'a échoué.</summary>
    private static List<PlanetItem>? Robocopy(string query)
    {
        var match = RobocopyText().Match(query);
        if (!match.Success || !int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var code) || code > 31) return null;
        var rows = new List<PlanetItem> { Row(code >= 16 ? "Échec : rien n’a été copié" : code >= 8 ? "Échec partiel" : "Réussi", $"Code de sortie {code} de robocopy") };
        if (code == 0) rows.Add(Row("Rien à copier", "La source et la destination étaient déjà identiques"));
        if ((code & 1) != 0) rows.Add(Row("Des fichiers ont été copiés", "1"));
        if ((code & 2) != 0) rows.Add(Row("Des fichiers en trop dans la destination", "2 · signalés, ou supprimés avec /MIR"));
        if ((code & 4) != 0) rows.Add(Row("Des éléments ne correspondent pas", "4 · un fichier d’un côté, un dossier de l’autre. À vérifier"));
        if ((code & 8) != 0) rows.Add(Row("Des fichiers n’ont pas pu être copiés", "8 · droits ou fichier ouvert, après toutes les tentatives"));
        if ((code & 16) != 0) rows.Add(Row("Erreur grave", "16 · commande mal écrite, ou accès refusé aux dossiers"));
        return rows;
    }

    /// <summary>Aide-mémoire fixes : « osi », « rj45 » et « fsmo ».</summary>
    private static IReadOnlyList<PlanetItem>? Memo(string query) => query.ToLowerInvariant() switch
    {
        ['c', 'o', 'u', 'c', 'h', 'e', ' ', >= '1' and <= '7' and var layer] => [Memo("osi")![7 - (layer - '0')]],
        "osi" or "modele osi" or "modèle osi" or "couches osi" =>
        [
            Row("7 · Application", "HTTP, DNS, DHCP, SMB, LDAP, SMTP"), Row("6 · Présentation", "Chiffrement, encodage, compression : TLS, JPEG"),
            Row("5 · Session", "Ouvre et ferme le dialogue : RPC, NetBIOS"), Row("4 · Transport", "TCP, UDP. Segment, numéro de port"),
            Row("3 · Réseau", "IP, ICMP, routeur. Paquet, adresse IP"), Row("2 · Liaison", "Ethernet, VLAN, switch. Trame, adresse MAC"),
            Row("1 · Physique", "Câble, fibre, ondes. Bits")
        ],
        "rj45" or "t568b" or "t568a" or "cable rj45" or "câble rj45" =>
        [
            Row("Blanc-orange, orange, blanc-vert, bleu, blanc-bleu, vert, blanc-marron, marron", "T568B, le plus courant. De 1 à 8, languette cachée"),
            Row("Blanc-vert, vert, blanc-orange, bleu, blanc-bleu, orange, blanc-marron, marron", "T568A, de 1 à 8"),
            Row("Droit : la même norme des deux côtés", "Croisé : T568A d’un côté, T568B de l’autre")
        ],
        "fsmo" or "roles fsmo" or "rôles fsmo" =>
        [
            Row("Maître de schéma", "Un par forêt · modifie la structure de l’annuaire"), Row("Maître d’attribution des noms", "Un par forêt · ajoute et retire des domaines"),
            Row("Émulateur PDC", "Un par domaine · heure, mots de passe, verrouillages"), Row("Maître RID", "Un par domaine · distribue les numéros des SID"),
            Row("Maître d’infrastructure", "Un par domaine · références entre domaines"), Row("netdom query fsmo", "Commande qui montre qui les tient")
        ],
        _ => null
    };

    [GeneratedRegex(@"^((masque( invers[ée])?|mask|wildcard)\s*)?(/\s*(?<prefix>\d{1,2})|(?<mask>(0|128|192|224|240|248|252|254|255)(\.\d{1,3}){3}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MaskText();

    [GeneratedRegex(@"^((masque|mask|r[ée]seau|sous-r[ée]seau)\s+(pour|de)\s+)?(?<n>\d{1,3}( \d{3})+|\d{1,10})\s+(machines?|h[ôo]tes?|postes?|hosts?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HostsText();

    [GeneratedRegex(@"^raid\s*(?<level>10|0|1|5|6)\s+(avec\s+|de\s+)?(?<n>\d{1,2})\s*(x|×|\*|disques?(\s+de)?)\s*(?<size>\d{1,5}([.,]\d{1,3})?)\s*(?<unit>[tg]o)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RaidText();

    [GeneratedRegex(@"^(?<n>\d{1,9}([.,]\d{1,3})?)\s*(?<size>[kmgt]i?o)\s+([àa@]|en|sur)\s+(?<speed>\d{1,6}([.,]\d{1,3})?)\s*(?<scale>[kmg])(?<kind>b|bit|bits|o)(/s|ps)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TransferText();

    [GeneratedRegex(@"^(uac|useraccountcontrol)\s*[:=]?\s*(?<n>\d{1,9})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AccountText();

    [GeneratedRegex(@"^(filetime|lastlogon(timestamp)?|pwdlastset|accountexpires|lockouttime|badpasswordtime)\s*[:=]?\s*(?<n>\d{1,19})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FileTimeText();

    [GeneratedRegex(@"^robocopy\s+(code\s+)?(?<n>\d{1,2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RobocopyText();
}
