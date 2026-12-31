using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Aide-mémoire d'administration : ports connus, découpage d'un réseau, droits Linux et dates.</summary>
public static partial class QuickAnswers
{
    private const int MostSubnets = 1024;

    /// <summary>Ports attribués par l'IANA ou choisis d'origine par le logiciel cité.</summary>
    private static readonly (int Port, string Protocol, string Name)[] s_ports =
    [
        (20, "tcp", "FTP, données"), (21, "tcp", "FTP, commandes"), (22, "tcp", "SSH et SFTP"), (23, "tcp", "Telnet, non chiffré"), (25, "tcp", "SMTP entre serveurs"),
        (49, "tcp", "TACACS+"), (53, "udp et tcp", "DNS"), (67, "udp", "DHCP, serveur"), (68, "udp", "DHCP, client"), (69, "udp", "TFTP"), (80, "tcp", "HTTP"),
        (88, "udp et tcp", "Kerberos"), (110, "tcp", "POP3"), (123, "udp", "NTP, heure"), (135, "tcp", "RPC Windows"), (137, "udp", "NetBIOS, noms"),
        (138, "udp", "NetBIOS, datagrammes"), (139, "tcp", "NetBIOS, sessions"), (143, "tcp", "IMAP"), (161, "udp", "SNMP"), (162, "udp", "SNMP, alertes (traps)"),
        (179, "tcp", "BGP"), (389, "tcp et udp", "LDAP, Active Directory"), (443, "tcp et udp", "HTTPS"), (445, "tcp", "SMB, partages Windows"),
        (464, "tcp et udp", "Kerberos, mots de passe"), (465, "tcp", "SMTPS, envoi chiffré"), (500, "udp", "IKE, VPN IPsec"), (514, "udp", "Syslog"), (515, "tcp", "LPD, impression"),
        (546, "udp", "DHCPv6, client"), (547, "udp", "DHCPv6, serveur"), (587, "tcp", "SMTP, envoi depuis un client"), (636, "tcp", "LDAPS, Active Directory chiffré"),
        (853, "tcp", "DNS chiffré (DoT)"), (873, "tcp", "rsync"), (902, "tcp et udp", "VMware ESXi"), (993, "tcp", "IMAPS"), (995, "tcp", "POP3S"),
        (1194, "udp", "OpenVPN"), (1433, "tcp", "SQL Server"), (1434, "udp", "SQL Server Browser"), (1521, "tcp", "Oracle"), (1701, "udp", "L2TP"), (1723, "tcp", "PPTP"),
        (1812, "udp", "RADIUS, authentification"), (1813, "udp", "RADIUS, comptabilité"), (2049, "tcp et udp", "NFS"), (3128, "tcp", "Squid, proxy"),
        (3268, "tcp", "Catalogue global Active Directory"), (3269, "tcp", "Catalogue global Active Directory chiffré"), (3306, "tcp", "MySQL et MariaDB"),
        (3389, "tcp et udp", "RDP, bureau à distance"), (4500, "udp", "IPsec derrière un NAT"), (5060, "udp et tcp", "SIP, téléphonie"), (5061, "tcp", "SIP chiffré"),
        (5353, "udp", "mDNS"), (5432, "tcp", "PostgreSQL"), (5900, "tcp", "VNC"), (5985, "tcp", "WinRM en HTTP"), (5986, "tcp", "WinRM en HTTPS"), (6379, "tcp", "Redis"),
        (8006, "tcp", "Proxmox VE, interface web"), (8080, "tcp", "HTTP, port de rechange"), (8443, "tcp", "HTTPS, port de rechange"), (8530, "tcp", "WSUS en HTTP"),
        (8531, "tcp", "WSUS en HTTPS"), (9100, "tcp", "Impression directe (JetDirect)"), (10050, "tcp", "Zabbix, agent"), (10051, "tcp", "Zabbix, serveur"),
        (27017, "tcp", "MongoDB"), (51820, "udp", "WireGuard")
    ];

    /// <summary>« port 3389 » ou « port dns ».</summary>
    private static List<PlanetItem>? Port(string query)
    {
        var match = PortText().Match(query);
        if (!match.Success) return null;
        var wanted = FuzzyMatcher.Normalize(match.Groups["what"].Value);
        var exact = int.TryParse(wanted, NumberStyles.None, CultureInfo.InvariantCulture, out var number);
        // Ce qu'un poste ouvre vers son contrôleur de domaine, d'après la documentation de Microsoft.
        int[] domain = wanted is "ad" or "active directory" or "domaine" or "controleur de domaine" or "dc" ? [53, 88, 123, 135, 389, 445, 464, 636, 3268, 3269] : [];
        // Trois lettres ou moins : un mot entier, sinon « ad » trouverait « RADIUS ».
        var found = s_ports.Where(p => exact ? p.Port == number : domain.Length > 0 ? domain.Contains(p.Port) : wanted.Length <= 3
                ? FuzzyMatcher.Normalize(p.Name).Split([' ', ',', '(', ')']).Any(w => w == wanted || w == wanted + "s") : FuzzyMatcher.Normalize(p.Name).Contains(wanted, StringComparison.Ordinal))
            .Select(p => new PlanetItem($"{p.Port} · {p.Name}", p.Protocol.ToUpperInvariant().Replace(" ET ", " et "), Copy, p.Port.ToString(CultureInfo.InvariantCulture)))
            .ToList();
        // Oubliés dans une règle de pare-feu, ils bloquent l'ouverture de session et les stratégies de groupe.
        if (domain.Length > 0 || wanted is "rpc" or "rpc dynamique") found.Add(new("49152 à 65535 · RPC, ports dynamiques", "TCP", Copy, "49152-65535"));
        return found.Count > 0 ? found : null;
    }

    /// <summary>« 192.168.1.10 en binaire », avec ou sans masque.</summary>
    private static List<PlanetItem>? InBinary(string query)
    {
        var match = BinaryText().Match(query);
        if (!match.Success || !TryAddress(match.Groups["ip"].Value, out var address)) return null;
        var rows = new List<PlanetItem> { Row(Bits(address), Text(address)) };
        if (!match.Groups["prefix"].Success) return rows;
        if (int.Parse(match.Groups["prefix"].Value, CultureInfo.InvariantCulture) is not (<= 32 and var prefix)) return null;
        rows.Add(Row(Bits(MaskOf(prefix)), $"Masque /{prefix}"));
        rows.Add(Row(Bits(address & MaskOf(prefix)), $"Réseau {Text(address & MaskOf(prefix))}"));
        return rows;

        static string Bits(uint value) => string.Join('.', Enumerable.Range(0, 4).Select(i => (value >> (24 - 8 * i) & 255).ToString("b8", CultureInfo.InvariantCulture)));
    }

    [GeneratedRegex(@"^(?<ip>\d{1,3}(\.\d{1,3}){3})\s*(/\s*(?<prefix>\d{1,2}))?\s+(en|to|in)\s+(binaire|bin|binary)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BinaryText();

    /// <summary>« 192.168.1.0/24 en /26 » : chaque sous-réseau avec sa plage.</summary>
    private static List<PlanetItem>? Split(string query)
    {
        var match = SplitText().Match(query);
        if (!match.Success || !TryAddress(match.Groups["ip"].Value, out var address)) return null;
        int from = int.Parse(match.Groups["from"].Value, CultureInfo.InvariantCulture), to = int.Parse(match.Groups["to"].Value, CultureInfo.InvariantCulture);
        // « en 4 » ou « en 5 réseaux » compte des morceaux : il en faut une puissance de deux, au moins autant que demandé.
        if (!match.Groups["slash"].Success && to > 0 && (match.Groups["parts"].Success || to <= from)) to = from + BitOperations.Log2(BitOperations.RoundUpToPowerOf2((uint)to));
        if (from > 32 || to > 32 || to <= from || 1L << (to - from) > MostSubnets) return null;
        uint start = address & MaskOf(from), size = 1u << (32 - to);
        var subnets = new List<PlanetItem>();
        for (var i = 0u; i < 1u << (to - from); i++)
        {
            uint network = start + i * size, broadcast = network + size - 1;
            // Un /31 et un /32 n'ont ni réseau ni diffusion à retirer.
            var edge = to >= 31 ? 0u : 1u;
            subnets.Add(Row($"{Text(network)}/{to}", $"{Text(network + edge)} - {Text(broadcast - edge)}"));
        }
        return subnets;
    }

    /// <summary>« chmod 754 » ou « chmod rwxr-xr-- ».</summary>
    private static List<PlanetItem>? Permissions(string query)
    {
        var match = PermissionText().Match(query);
        if (!match.Success) return null;
        var digits = match.Groups["digits"].Success ? match.Groups["digits"].Value
            : string.Concat(match.Groups["letters"].Value.ToLowerInvariant().Chunk(3).Select(p => (p[0] == 'r' ? 4 : 0) + (p[1] == 'w' ? 2 : 0) + (p[2] == 'x' ? 1 : 0)));
        var letters = string.Concat(digits.Select(Letters));
        return
        [
            Row(digits, "Droits en chiffres"),
            Row(letters, "Droits en lettres"),
            Row($"Propriétaire {Letters(digits[0])}", Words(digits[0])),
            Row($"Groupe {Letters(digits[1])}", Words(digits[1])),
            Row($"Autres {Letters(digits[2])}", Words(digits[2]))
        ];

        static string Letters(char digit) => $"{((digit & 4) != 0 ? 'r' : '-')}{((digit & 2) != 0 ? 'w' : '-')}{((digit & 1) != 0 ? 'x' : '-')}";
        static string Words(char digit)
        {
            string[] words = [.. new[] { (4, "lire"), (2, "écrire"), (1, "exécuter") }.Where(p => (digit & p.Item1) != 0).Select(p => p.Item2)];
            return words.Length == 0 ? "Aucun droit" : string.Join(", ", words);
        }
    }

    /// <summary>« date 3/1/2027 », « dans 45 jours » ou « il y a 2 mois ».</summary>
    public static IReadOnlyList<PlanetItem>? Date(string query, DateOnly today)
    {
        DateOnly day;
        if (DateText().Match(query) is { Success: true } typed)
        {
            if (!DateOnly.TryParseExact(typed.Groups["day"].Value, ["d/M/yyyy", "yyyy-M-d"], CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) return null;
        }
        else if (DelayText().Match(query) is { Success: true } delay)
        {
            var count = int.Parse(delay.Groups["n"].Value, CultureInfo.InvariantCulture) * (delay.Groups["past"].Success ? -1 : 1);
            // Le calendrier s'arrête à l'an 9999.
            if (delay.Groups["unit"].Value.StartsWith('a') && today.Year + count is < 1 or > 9999) return null;
            day = delay.Groups["unit"].Value.ToLowerInvariant()[0] switch
            {
                'j' => today.AddDays(count),
                's' => today.AddDays(7 * count),
                'm' => today.AddMonths(count),
                _ => today.AddYears(count)
            };
        }
        else return null;

        var gap = day.DayNumber - today.DayNumber;
        var days = $"{Math.Abs(gap).ToString("#,0", French)} {(Math.Abs(gap) > 1 ? "jours" : "jour")}";
        return
        [
            Row(Ordinal(day.ToString("dddd d MMMM yyyy", French)), gap switch { 0 => "Aujourd'hui", 1 => "Demain", -1 => "Hier", > 0 => $"Dans {days}", _ => $"Il y a {days}" }),
            Row(day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), "Date courte"),
            Row(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "Date triable, pour un nom de fichier"),
            Row($"Semaine {ISOWeek.GetWeekOfYear(day.ToDateTime(default))}", $"Numéro de semaine en {ISOWeek.GetYear(day.ToDateTime(default))}")
        ];
    }

    [GeneratedRegex(@"^ports?\s+(?<what>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PortText();

    [GeneratedRegex(@"^(?<ip>\d{1,3}(\.\d{1,3}){3})\s*/\s*(?<from>\d{1,2})\s+(en|vers|par)\s+(?<slash>/)?\s*(?<to>\d{1,4})(?<parts>\s+(sous-?\s?)?(r[ée]seaux?|parts?|parties))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SplitText();

    [GeneratedRegex(@"^chmod\s+((?<digits>[0-7]{3})|(?<letters>([r-][w-][x-]){3}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PermissionText();

    [GeneratedRegex(@"^(date\s+(?<day>[\d/-]{8,10})|(?<day>\d{1,2}/\d{1,2}/(19|20)\d{2}|(19|20)\d{2}-\d{2}-\d{2}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DateText();

    [GeneratedRegex(@"^(dans|(?<past>il y a))\s+(?<n>\d{1,4})\s+(?<unit>jours?|semaines?|mois|ans?|années?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DelayText();
}
