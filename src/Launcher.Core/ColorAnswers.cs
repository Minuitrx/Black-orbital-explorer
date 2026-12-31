using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Une couleur tapée, sous toutes ses écritures. L'horizon prend cette couleur : on la voit en grand avant de la copier.</summary>
public static partial class ColorAnswers
{
    /// <summary>« #ff8a1f », « #f80 », « rgb(255, 138, 31) » ou « hsl 28 100 56 ». Null si la saisie n'est pas une couleur.</summary>
    public static Rgb? Read(string query)
    {
        var match = ColorText().Match(query.Trim());
        if (!match.Success) return null;
        if (match.Groups["hex"].Success)
        {
            var hex = match.Groups["hex"].Value;
            return Rgb.Parse($"#{(hex.Length == 3 ? string.Concat(hex.Select(c => new string(c, 2))) : hex)}");
        }
        int a = Number("a"), b = Number("b"), c = Number("c");
        if (match.Groups["kind"].Value.Equals("rgb", StringComparison.OrdinalIgnoreCase)) return a > 255 || b > 255 || c > 255 ? null : new(a / 255f, b / 255f, c / 255f);
        return a > 360 || b > 100 || c > 100 ? null : FromHsl(a, b / 100f, c / 100f);

        int Number(string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>Vrai pour « #ff8a » : entre une couleur courte et une couleur complète.</summary>
    public static bool IsUnfinished(string query) => query.Trim() is ['#', .. { Length: 4 or 5 } digits] && digits.All(char.IsAsciiHexDigit);

    public static IReadOnlyList<PlanetItem>? For(string query)
    {
        if (Read(query) is not { } color) return null;
        var (r, g, b) = Bytes(color);
        var (hue, saturation, lightness) = ToHsl(color);
        double onBlack = Contrast(color, new(0, 0, 0)), onWhite = Contrast(color, new(1, 1, 1));
        return
        [
            Row(Hex(color), "Hexadécimal"),
            Row($"rgb({r}, {g}, {b})", "Rouge, vert, bleu"),
            Row($"hsl({hue}, {saturation}%, {lightness}%)", "Teinte, saturation, clarté"),
            Row(string.Create(CultureInfo.InvariantCulture, $"{color.R:0.###}, {color.G:0.###}, {color.B:0.###}"), "De 0 à 1, pour un shader"),
            Row($"Texte {(onBlack >= onWhite ? "noir" : "blanc")}", $"Le plus lisible dessus · contraste {Math.Max(onBlack, onWhite).ToString("0.0", CultureInfo.GetCultureInfo("fr-FR"))} pour 1")
        ];

        static PlanetItem Row(string text, string description) => new(text, description, "Copier", text);
    }

    public static string Hex(Rgb color)
    {
        var (r, g, b) = Bytes(color);
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    /// <summary>Rapport de contraste du W3C : 1 pour deux couleurs identiques, 21 entre le noir et le blanc.</summary>
    public static double Contrast(Rgb one, Rgb other)
    {
        double a = Luminance(one), b = Luminance(other);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

    private static double Luminance(Rgb color)
    {
        return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);

        static double Linear(double c) => c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }

    private static (int R, int G, int B) Bytes(Rgb color) => ((int)MathF.Round(color.R * 255), (int)MathF.Round(color.G * 255), (int)MathF.Round(color.B * 255));

    private static (int Hue, int Saturation, int Lightness) ToHsl(Rgb color)
    {
        float high = Math.Max(color.R, Math.Max(color.G, color.B)), low = Math.Min(color.R, Math.Min(color.G, color.B)), range = high - low, light = (high + low) / 2;
        if (range < 1e-5f) return (0, 0, (int)MathF.Round(light * 100));
        var hue = high == color.R ? (color.G - color.B) / range + 6 : high == color.G ? (color.B - color.R) / range + 2 : (color.R - color.G) / range + 4;
        return ((int)MathF.Round(hue * 60) % 360, (int)MathF.Round(range / (1 - Math.Abs(2 * light - 1)) * 100), (int)MathF.Round(light * 100));
    }

    private static Rgb FromHsl(float hue, float saturation, float lightness)
    {
        return new(Channel(0), Channel(8), Channel(4));

        float Channel(int n)
        {
            var k = (n + hue / 30) % 12;
            return lightness - saturation * Math.Min(lightness, 1 - lightness) * Math.Clamp(Math.Min(k - 3, 9 - k), -1, 1);
        }
    }

    [GeneratedRegex(@"^(#(?<hex>[0-9a-f]{3}|[0-9a-f]{6})|(?<kind>rgb|hsl)[\s(]+(?<a>\d{1,3})[\s,°]+(?<b>\d{1,3})%?[\s,]+(?<c>\d{1,3})%?\s*\)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColorText();
}
