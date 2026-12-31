using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>IPv6 et adresses MAC, sous toutes leurs écritures.</summary>
public static partial class QuickAnswers
{
    /// <summary>« 2001:db8::1/64 », ou l'adresse seule.</summary>
    private static List<PlanetItem>? SubnetV6(string query)
    {
        var match = V6Text().Match(query);
        if (!match.Success || !IPAddress.TryParse(match.Groups["ip"].Value, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetworkV6) return null;
        var address = ToNumber(parsed);
        var rows = new List<PlanetItem>();
        if (match.Groups["prefix"].Success)
        {
            var prefix = int.Parse(match.Groups["prefix"].Value, CultureInfo.InvariantCulture);
            if (prefix > 128) return null;
            var mask = prefix == 0 ? UInt128.Zero : UInt128.MaxValue << (128 - prefix);
            UInt128 first = address & mask, last = first | ~mask;
            rows.Add(Row($"{Short(first)}/{prefix}", "Réseau"));
            rows.Add(Row(Short(first), "Première adresse"));
            rows.Add(Row(Short(last), "Dernière adresse"));
            if (prefix is < 64 and >= 44) rows.Add(Row($"{(1L << (64 - prefix)).ToString("#,0", French)} réseaux en /64", "Ce que ce préfixe permet de découper"));
        }
        rows.Add(Row(Short(address), "Écriture courte"));
        rows.Add(Row(Long(address), "Écriture complète"));
        rows.Add(Row(string.Join('.', Long(address).Replace(":", "").Reverse()) + ".ip6.arpa", "Nom pour la résolution inversée (PTR)"));
        rows.Add(Row(KindOf(address), "Type d'adresse"));
        return rows;
    }

    /// <summary>« 00:1a:2b:3c:4d:5e », « 001a.2b3c.4d5e » ou « mac 001a2b3c4d5e ».</summary>
    private static List<PlanetItem>? HardwareAddress(string query)
    {
        var match = MacText().Match(query);
        if (!match.Success) return null;
        var digits = string.Concat(match.Groups["mac"].Value.Where(char.IsAsciiHexDigit)).ToUpperInvariant();
        string[] pairs = [.. digits.Chunk(2).Select(p => new string(p))];
        var first = byte.Parse(pairs[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        // EUI-64 : FFFE au milieu, et le deuxième bit du premier octet inversé.
        var bytes = System.Convert.FromHexString($"FE80000000000000{first ^ 2:X2}{pairs[1]}{pairs[2]}FFFE{pairs[3]}{pairs[4]}{pairs[5]}");
        return
        [
            Row(string.Join('-', pairs), "Comme l'écrit Windows"),
            Row(string.Join(':', pairs).ToLowerInvariant(), "Comme l'écrit Linux"),
            Row(string.Join('.', digits.ToLowerInvariant().Chunk(4).Select(p => new string(p))), "Comme l'écrit Cisco"),
            Row(digits, "Sans séparateur"),
            Row(new IPAddress(bytes).ToString(), "Adresse IPv6 de lien local qui en découle (EUI-64)"),
            Row(digits == "FFFFFFFFFFFF" ? "Diffusion" : (first & 1) != 0 ? "Multidiffusion" : (first & 2) != 0 ? "Attribuée par logiciel : machine virtuelle ou adresse aléatoire" : "Attribuée par le fabricant", "Type d'adresse")
        ];
    }

    private static UInt128 ToNumber(IPAddress address)
    {
        var value = UInt128.Zero;
        foreach (var part in address.GetAddressBytes()) value = value << 8 | part;
        return value;
    }

    private static string Short(UInt128 address)
    {
        var bytes = new byte[16];
        for (var i = 15; i >= 0; i--, address >>= 8) bytes[i] = (byte)(address & 0xFF);
        return new IPAddress(bytes).ToString();
    }

    private static string Long(UInt128 address) => string.Join(':', address.ToString("x32", CultureInfo.InvariantCulture).Chunk(4).Select(p => new string(p)));

    private static string KindOf(UInt128 address)
    {
        var top = (int)(address >> 112);
        return address == 0 ? "Non définie" : address == 1 ? "Boucle locale" : address >> 32 == 0xFFFF ? "Adresse IPv4 écrite en IPv6"
            : (top & 0xFFC0) == 0xFE80 ? "Lien local : ne passe aucun routeur" : (top & 0xFE00) == 0xFC00 ? "Locale unique (ULA), l'équivalent d'une adresse privée"
            : (top & 0xFF00) == 0xFF00 ? "Multidiffusion" : address >> 96 == 0x20010DB8 ? "Réservée aux exemples de documentation" : (top & 0xE000) == 0x2000 ? "Publique" : "Réservée";
    }

    [GeneratedRegex(@"^(?<ip>(?=[^:]*:[^:]*:)[0-9a-f:]{2,39}(\d{1,3}(\.\d{1,3}){3})?)(\s*/\s*(?<prefix>\d{1,3}))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex V6Text();

    [GeneratedRegex(@"^((mac\s+)?(?<mac>[0-9a-f]{2}(?<sep>[:-])[0-9a-f]{2}(\k<sep>[0-9a-f]{2}){4}|[0-9a-f]{4}\.[0-9a-f]{4}\.[0-9a-f]{4})|mac\s+(?<mac>[0-9a-f]{12}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MacText();
}
