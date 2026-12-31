using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace BlackOrbital.Core;

/// <summary>« texte » : le dernier texte copié, transformé. Le résultat choisi se copie à son tour.</summary>
public static class TextTools
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static bool Asks(string query) => query.Trim().ToLowerInvariant() is "texte" or "text";

    public static IReadOnlyList<PlanetItem> For(string text)
    {
        string[] lines = [.. text.ReplaceLineEndings("\n").Split('\n')], filled = [.. lines.Where(l => !string.IsNullOrWhiteSpace(l))];
        var rows = new List<PlanetItem>();
        Offer("JSON lisible", Json(text));
        Offer("Majuscules", text.ToUpper(French));
        Offer("Minuscules", text.ToLower(French));
        Offer("Sans accents", WithoutAccents(text));
        Offer("Sur une seule ligne", string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        if (filled.Length > 1)
        {
            Offer("Lignes triées", Join(filled.OrderBy(l => l, StringComparer.Create(French, true))));
            Offer("Sans ligne vide ni doublon", Join(filled.Distinct()));
            Offer("Lignes séparées par des virgules", string.Join(", ", filled.Select(l => l.Trim())));
        }
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        var count = $"{Count(new StringInfo(text).LengthInTextElements, "caractère")}, {Count(words, "mot")}, {Count(lines.Length, "ligne")}";
        rows.Add(new(count, "Longueur du texte copié", "Copier", count));
        return rows;

        // Une transformation qui ne change rien n'apprend rien.
        void Offer(string name, string? result)
        {
            if (result is not null && result != text && result.Length > 0) rows.Add(new(ClipboardHistory.Preview(result), name, "Copier", result));
        }
        static string Join(IEnumerable<string> lines) => string.Join("\r\n", lines);
        static string Count(int number, string word) => $"{number.ToString("#,0", French)} {word}{(number > 1 ? "s" : "")}";
    }

    /// <summary>« Écran » devient « Ecran » : la casse et la ponctuation restent.</summary>
    private static string WithoutAccents(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var c in text.Replace("œ", "oe").Replace("Œ", "OE").Replace("æ", "ae").Replace("Æ", "AE").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) plain.Append(c);
        return plain.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Null si le texte n'est pas du JSON.</summary>
    private static string? Json(string text)
    {
        if (text.TrimStart() is not ['{' or '[', ..]) return null;
        try
        {
            using var document = JsonDocument.Parse(text, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) document.RootElement.WriteTo(writer);
            return Encoding.UTF8.GetString(stream.ToArray()).ReplaceLineEndings("\r\n");
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
