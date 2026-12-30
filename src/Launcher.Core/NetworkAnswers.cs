using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace BlackOrbital.Core;

/// <summary>Une carte réseau active. <paramref name="Addresses"/> contient les IPv4 avec leur préfixe, comme « 192.168.1.10/24 ».</summary>
public sealed record NetworkCard(string Name, IReadOnlyList<string> Addresses, IReadOnlyList<string> Gateways, IReadOnlyList<string> Dns, string Mac);

/// <summary>Adresses du PC, lues dans Windows. Aucune requête ne part sur le réseau.</summary>
public static class NetworkAnswers
{
    private const string Copy = "Copier";

    public static bool Asks(string query) => query.Trim().ToLowerInvariant() is "ip" or "ipconfig";

    /// <summary>La carte qui mène à Internet passe devant les cartes virtuelles.</summary>
    public static IReadOnlyList<PlanetItem> Describe(string computer, IEnumerable<NetworkCard> cards)
    {
        var items = new List<PlanetItem>();
        foreach (var card in cards.Where(c => c.Addresses.Count > 0).OrderByDescending(c => c.Gateways.Count > 0))
        {
            // On colle presque toujours l'adresse seule, sans son masque.
            foreach (var address in card.Addresses) items.Add(new(address, card.Name, Copy, address.Split('/')[0]));
            foreach (var gateway in card.Gateways) items.Add(Row(gateway, "Passerelle"));
            foreach (var dns in card.Dns) items.Add(Row(dns, "DNS"));
            if (card.Mac.Length > 0) items.Add(Row(card.Mac, $"Adresse MAC · {card.Name}"));
        }
        items.Add(Row(computer, items.Count == 0 ? "Nom du PC · aucune carte réseau active" : "Nom du PC"));
        return items;

        static PlanetItem Row(string text, string description) => new(text, description, Copy, text);
    }

    public static IReadOnlyList<PlanetItem> Read()
    {
        try
        {
            return Describe(Environment.MachineName, NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback).Select(ReadCard));
        }
        catch (NetworkInformationException)
        {
            return Describe(Environment.MachineName, []);
        }
    }

    private static NetworkCard ReadCard(NetworkInterface card)
    {
        var properties = card.GetIPProperties();
        return new(card.Name,
            properties.UnicastAddresses.Where(a => IsV4(a.Address)).Select(a => $"{a.Address}/{a.PrefixLength}").ToList(),
            properties.GatewayAddresses.Where(g => IsV4(g.Address) && !g.Address.Equals(IPAddress.Any)).Select(g => g.Address.ToString()).ToList(),
            properties.DnsAddresses.Where(IsV4).Select(d => d.ToString()).ToList(),
            string.Join('-', card.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))));
    }

    private static bool IsV4(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork;
}
