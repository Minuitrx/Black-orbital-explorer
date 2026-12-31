using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Un écran et un tirage au sort.</summary>
public static partial class QuickAnswers
{
    /// <summary>« ecran 2560x1440 27 pouces 480 hz » : finesse, format, taille réelle, durée d'une image.</summary>
    private static List<PlanetItem>? Screen(string query)
    {
        var match = ScreenText().Match(query);
        if (!match.Success || !match.Groups["word"].Success && !match.Groups["size"].Success) return null; // « 1920x1080 » seul reste un calcul
        int width = Whole("w"), height = Whole("h"), divisor = (int)System.Numerics.BigInteger.GreatestCommonDivisor(width, height);
        if (width < 100 || height < 100) return null;
        var ratio = (double)width / height;
        // 2560x1440 donne 16:9 tout rond. 3440x1440 donne 43:18 : on le vend comme un 21:9.
        var exact = $"{width / divisor}:{height / divisor}";
        var format = exact switch { "8:5" => "16:10", "43:18" or "64:27" or "12:5" => "21:9", _ => exact };
        var rows = new List<PlanetItem>
        {
            Row(format, format == exact ? "Format" : $"Format, {exact} exactement"),
            Row($"{(width / 1000.0 * height / 1000).ToString("0.0#", French)} millions de pixels", $"{(width * (long)height).ToString("#,0", French)} exactement")
        };
        if (match.Groups["size"].Success)
        {
            var inches = double.Parse(match.Groups["size"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            if (inches is < 1 or > 200) return null;
            var wide = inches * ratio / Math.Sqrt(ratio * ratio + 1) * 2.54;
            rows.Insert(0, Row($"{(Math.Sqrt(width * (double)width + height * (double)height) / inches).ToString("0.#", French)} ppp", "Finesse, en pixels par pouce"));
            rows.Add(Row($"{wide.ToString("0.0", French)} x {(wide / ratio).ToString("0.0", French)} cm", "Taille de l’image"));
        }
        if (match.Groups["hz"].Success && Whole("hz") is > 0 and var rate) rows.Add(Row($"{(1000.0 / rate).ToString("0.##", French)} ms", $"Durée d’une image à {rate} Hz"));
        return rows;

        int Whole(string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>« pile ou face », « dé », « dé 20 » ou « nombre entre 1 et 100 ». Tiré par le générateur de Windows, une seule fois par saisie.</summary>
    private static List<PlanetItem>? Chance(string query)
    {
        var text = FuzzyMatcher.Normalize(query);
        if (text == "pile ou face") return [Row(RandomNumberGenerator.GetInt32(2) == 0 ? "Pile" : "Face", "Une chance sur deux")];
        // « de » seul est un mot : il faut l'accent, un verbe ou un nombre de faces.
        if (DiceText().Match(text) is { Success: true } dice && query.Trim() is not ("de" or "De" or "DE"))
        {
            var faces = dice.Groups["n"].Success ? int.Parse(dice.Groups["n"].Value, CultureInfo.InvariantCulture) : 6;
            return faces < 2 ? null : [Row(RandomNumberGenerator.GetInt32(1, faces + 1).ToString(CultureInfo.InvariantCulture), $"Un dé à {faces} faces")];
        }
        if (RangeText().Match(text) is not { Success: true } range) return null;
        int low = int.Parse(range.Groups["a"].Value, CultureInfo.InvariantCulture), high = int.Parse(range.Groups["b"].Value, CultureInfo.InvariantCulture);
        if (low > high) (low, high) = (high, low);
        return [Row(RandomNumberGenerator.GetInt32(low, high + 1).ToString(CultureInfo.InvariantCulture), $"Au hasard entre {low} et {high}")];
    }

    [GeneratedRegex(@"^(?<word>[ée]cran\s+)?(?<w>\d{3,5})\s*[x×*]\s*(?<h>\d{3,5})(\s+(en\s+)?(?<size>\d{1,3}([.,]\d{1,2})?)\s*(""|''|pouces?|p)?)?(\s+([àa]\s+)?(?<hz>\d{2,4})\s*hz)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScreenText();

    [GeneratedRegex(@"^((lance|lancer|jette|tire)\s+)?(un\s+|le\s+)?de(\s+(a\s+)?(?<n>\d{1,4})(\s+faces)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex DiceText();

    [GeneratedRegex(@"^((donne|choisis|tire)([ -]moi)?\s+)?(un\s+)?(nombre|chiffre)(\s+(aleatoire|au hasard))?\s+entre\s+(?<a>\d{1,9})\s+et\s+(?<b>\d{1,9})$", RegexOptions.CultureInvariant)]
    private static partial Regex RangeText();
}
