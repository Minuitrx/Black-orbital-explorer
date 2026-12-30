using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Outils de texte qu'on cherche d'habitude sur un site web. Ici, le texte ne quitte pas le PC.</summary>
public static partial class QuickAnswers
{
    private static readonly UTF8Encoding s_strictUtf8 = new(false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding s_strictUtf16 = new(false, false, throwOnInvalidBytes: true);

    /// <summary>« uuid », « base64 texte », « sha256 texte », « url texte » ou « epoch 1735689600 ».</summary>
    /// <param name="query">Saisie sans espaces autour.</param>
    /// <param name="now">Heure actuelle.</param>
    /// <param name="zone">Fuseau du PC.</param>
    public static IReadOnlyList<PlanetItem>? Tool(string query, DateTimeOffset now, TimeZoneInfo zone)
    {
        var match = ToolText().Match(query);
        if (!match.Success) return null;
        var text = match.Groups["text"].Value;
        // La saisie a une longueur maximale : un texte collé plus long est coupé, et son empreinte serait fausse sans qu'on le sache.
        var cut = query.Length >= QueryEditor.MaxLength;
        IReadOnlyList<PlanetItem>? rows = match.Groups["tool"].Value.ToLowerInvariant() switch
        {
            "uuid" or "guid" => text.Length == 0 ? Identifier() : null,
            "epoch" => Epoch(text, now, zone),
            _ when text.Length == 0 => null,
            "base64" or "b64" => Encoded(text, cut),
            "sha256" => Fingerprint(text),
            _ => Address(text)
        };
        return cut ? rows?.Select(r => r with { Description = $"Attention, texte coupé à {QueryEditor.MaxLength} caractères" }).ToList() : rows;
    }

    private static List<PlanetItem> Identifier()
    {
        var id = Guid.NewGuid();
        return [Row(id.ToString(), "Identifiant aléatoire"), Row(id.ToString("B").ToUpperInvariant(), "Pour le Registre")];
    }

    private static List<PlanetItem>? Epoch(string text, DateTimeOffset now, TimeZoneInfo zone)
    {
        var moment = now;
        if (text.Length > 0)
        {
            if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) return null;
            // À partir de douze chiffres, ce sont des millisecondes : en secondes, on serait après l'an 5000.
            var seconds = Math.Abs(number) >= 100_000_000_000 ? number / 1000 : number;
            if (seconds < DateTimeOffset.MinValue.AddDays(1).ToUnixTimeSeconds() || seconds > DateTimeOffset.MaxValue.AddDays(-1).ToUnixTimeSeconds()) return null;
            moment = DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        const string format = "dd/MM/yyyy HH:mm:ss";
        var local = Row(TimeZoneInfo.ConvertTime(moment, zone).ToString(format, CultureInfo.InvariantCulture), "Heure de ce PC");
        var universal = Row(moment.ToUniversalTime().ToString(format, CultureInfo.InvariantCulture), "Heure universelle (UTC)");
        var stamp = Row(moment.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), text.Length == 0 ? "Secondes depuis 1970, maintenant" : "Secondes depuis 1970");
        return text.Length == 0 ? [stamp, local, universal] : [local, universal, stamp];
    }

    private static List<PlanetItem> Encoded(string text, bool cut)
    {
        var rows = new List<PlanetItem>
        {
            Row(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)), "Encodé en base64"),
            Row(Convert.ToBase64String(Encoding.Unicode.GetBytes(text)), "Pour powershell -EncodedCommand")
        };
        // Un texte qui se décode proprement était sûrement déjà du base64 : sa lecture passe devant.
        if (Decode(cut ? text[..(text.Length / 4 * 4)] : text) is { } decoded) rows.Insert(0, Row(decoded, "Décodé"));
        return rows;
    }

    private static string? Decode(string text)
    {
        // Un texte de quatre lettres comme « test » est aussi du base64 valide : seul un résultat lisible compte.
        if (text.Length < 4 || !Base64.IsValid(text)) return null;
        var bytes = Convert.FromBase64String(text);
        foreach (var encoding in new Encoding[] { s_strictUtf8, s_strictUtf16 })
        {
            try
            {
                var decoded = encoding.GetString(bytes);
                if (decoded.Length > 0 && !decoded.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'))
                    && (encoding == s_strictUtf8 || decoded.All(c => c < 0x0250))) return decoded;
            }
            catch (DecoderFallbackException)
            {
                // Pas du texte dans cet encodage.
            }
        }
        return null;
    }

    private static List<PlanetItem> Fingerprint(string text)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        return [Row(hash, "SHA-256 du texte en UTF-8"), Row(hash.ToUpperInvariant(), "En majuscules, comme Get-FileHash")];
    }

    private static List<PlanetItem> Address(string text)
    {
        var rows = new List<PlanetItem> { Row(Uri.EscapeDataString(text), "Encodé pour une adresse web") };
        var decoded = Uri.UnescapeDataString(text);
        if (decoded != text) rows.Insert(0, Row(decoded, "Décodé"));
        return rows;
    }

    [GeneratedRegex(@"^(?<tool>uuid|guid|epoch|base64|b64|sha256|url)(\s+(?<text>\S.*))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ToolText();
}
