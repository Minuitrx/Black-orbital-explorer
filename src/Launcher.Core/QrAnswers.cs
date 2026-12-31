using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>« qr https://… » : un QR code à l'écran, pour passer un lien ou un texte au téléphone sans rien envoyer.</summary>
public static partial class QrAnswers
{
    private const string Aim = "Vise-le avec l'appareil photo du téléphone";

    /// <param name="query">Saisie. « qr » seul prend le dernier texte copié.</param>
    /// <param name="copied">Dernier texte copié, ou null.</param>
    public static IReadOnlyList<PlanetItem>? For(string query, string? copied)
    {
        var match = QrText().Match(query);
        if (!match.Success || QueryEditor.IsFull(query)) return null;
        var text = match.Groups["text"].Success ? match.Groups["text"].Value.Trim() : copied;
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (WifiText().Match(text) is { Success: true } wifi)
        {
            var (name, password) = (wifi.Groups["name"].Value.Trim(), wifi.Groups["password"].Value);
            var code = $"WIFI:T:WPA;S:{Escape(name)};P:{Escape(password)};;";
            return QrCode.Encode(code) is { } network ? [new($"Wi-Fi {name}", Aim + " pour s'y connecter", "Copier", password, Use: ItemUse.CopySecret) { Qr = network }] : null;
        }
        return [QrCode.Encode(text) is { } drawn ? new(ClipboardHistory.Preview(text), Aim, "Copier", text) { Qr = drawn }
            : new("Trop long pour un QR code", "Environ 660 caractères au plus", "Copier", text)];

        static string Escape(string part) => Special().Replace(part, @"\$0");
    }

    [GeneratedRegex(@"^\s*qr(\s+(?<text>\S.*))?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex QrText();

    // Le mot de passe est le dernier mot : un nom de réseau contient souvent des espaces.
    [GeneratedRegex(@"^wi-?fi\s+(?<name>\S.*)\s(?<password>\S{8,63})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WifiText();

    [GeneratedRegex("[\\\\;,:\"]")]
    private static partial Regex Special();
}
