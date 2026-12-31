using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Conversions du quotidien : longueurs, masses, volumes, vitesses, durées et températures, puis l'heure dans une autre ville.</summary>
public static partial class QuickAnswers
{
    /// <summary>Une unité : sa famille, et sa valeur dans l'unité de base. <paramref name="Offset"/> sert aux températures.</summary>
    private sealed record Unit(string Kind, string Name, decimal Factor, decimal Offset = 0);

    private static readonly Dictionary<string, Unit> s_units = Units();

    // Affichées quand aucune unité d'arrivée n'est tapée.
    private static readonly Dictionary<string, string[]> s_usual = new()
    {
        ["longueur"] = ["m", "cm", "km", "po", "ft", "mi"], ["masse"] = ["kg", "g", "lb", "oz"], ["volume"] = ["l", "ml", "gal"],
        ["vitesse"] = ["km/h", "m/s", "mph", "kt"], ["durée"] = ["s", "min", "h", "j"], ["température"] = ["c", "f", "k"]
    };

    /// <summary>Fuseaux au format IANA, que Windows et Linux savent lire.</summary>
    private static readonly (string City, string Zone)[] s_cities =
    [
        ("Paris", "Europe/Paris"), ("Londres", "Europe/London"), ("Lisbonne", "Europe/Lisbon"), ("Madrid", "Europe/Madrid"), ("Berlin", "Europe/Berlin"), ("Rome", "Europe/Rome"),
        ("Athènes", "Europe/Athens"), ("Kiev", "Europe/Kiev"), ("Istanbul", "Europe/Istanbul"), ("Moscou", "Europe/Moscow"), ("Alger", "Africa/Algiers"), ("Casablanca", "Africa/Casablanca"),
        ("Tunis", "Africa/Tunis"), ("Dakar", "Africa/Dakar"), ("Abidjan", "Africa/Abidjan"), ("Le Caire", "Africa/Cairo"), ("La Réunion", "Indian/Reunion"), ("Dubaï", "Asia/Dubai"),
        ("New Delhi", "Asia/Kolkata"), ("Bangkok", "Asia/Bangkok"), ("Pékin", "Asia/Shanghai"), ("Shanghai", "Asia/Shanghai"), ("Hong Kong", "Asia/Hong_Kong"), ("Singapour", "Asia/Singapore"),
        ("Séoul", "Asia/Seoul"), ("Tokyo", "Asia/Tokyo"), ("Sydney", "Australia/Sydney"), ("Nouméa", "Pacific/Noumea"), ("Auckland", "Pacific/Auckland"), ("Tahiti", "Pacific/Tahiti"),
        ("Los Angeles", "America/Los_Angeles"), ("San Francisco", "America/Los_Angeles"), ("Vancouver", "America/Vancouver"), ("Denver", "America/Denver"), ("Chicago", "America/Chicago"),
        ("Mexico", "America/Mexico_City"), ("New York", "America/New_York"), ("Montréal", "America/Toronto"), ("Québec", "America/Toronto"), ("Guadeloupe", "America/Guadeloupe"),
        ("Martinique", "America/Martinique"), ("Cayenne", "America/Cayenne"), ("São Paulo", "America/Sao_Paulo"), ("Buenos Aires", "America/Argentina/Buenos_Aires"), ("UTC", "Etc/UTC")
    ];

    /// <summary>« 27 pouces en cm », « 180 f en c », « 90 min en h » ou « 10 km » seul.</summary>
    private static List<PlanetItem>? Conversion(string query)
    {
        var match = UnitText().Match(query);
        if (!match.Success || !s_units.TryGetValue(FuzzyMatcher.Normalize(match.Groups["from"].Value), out var from)) return null;
        if (!decimal.TryParse(match.Groups["n"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) return null;
        try
        {
            var typed = $"{Write(number)} {Named(from, number)}";
            if (match.Groups["to"].Success)
                return s_units.TryGetValue(FuzzyMatcher.Normalize(match.Groups["to"].Value), out var to) && to.Kind == from.Kind ? [Converted(to, typed)] : null;
            return s_usual[from.Kind].Select(u => s_units[u]).Where(u => u != from).Select(u => Converted(u, typed)).ToList();
        }
        catch (OverflowException)
        {
            return null;
        }

        PlanetItem Converted(Unit to, string typed) => (number * from.Factor + from.Offset - to.Offset) / to.Factor is var value ? Row($"{Write(value)} {Named(to, value)}", typed) : throw new System.Diagnostics.UnreachableException();

        // « 1 semaine », « 1,5 jour » : le pluriel commence à deux.
        static string Named(Unit unit, decimal value) => value is > -2 and < 2 && unit.Name is [_, _, .., 's'] ? unit.Name[..^1] : unit.Name;
    }

    /// <summary>« heure tokyo » : l'heure là-bas et l'écart avec ici. Le début du nom suffit.</summary>
    public static IReadOnlyList<PlanetItem>? TimeIn(string query, DateTimeOffset now, TimeZoneInfo here)
    {
        var match = ClockText().Match(query);
        if (!match.Success) return null;
        var wanted = FuzzyMatcher.Normalize(match.Groups["city"].Value);
        var rows = new List<PlanetItem>();
        foreach (var (city, zone) in s_cities.Where(c => FuzzyMatcher.Normalize(c.City).Split(' ').Any(w => w.StartsWith(wanted, StringComparison.Ordinal)) || FuzzyMatcher.Normalize(c.City).StartsWith(wanted, StringComparison.Ordinal)))
        {
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(zone, out var there)) continue;
            var local = TimeZoneInfo.ConvertTime(now, there);
            var gap = there.GetUtcOffset(now) - here.GetUtcOffset(now);
            var hours = gap.Duration() is { Minutes: > 0 } part ? $"{(int)part.TotalHours} h {part.Minutes:00}" : $"{(int)gap.Duration().TotalHours} h";
            var difference = gap == TimeSpan.Zero ? "même heure qu’ici" : $"{hours} de {(gap > TimeSpan.Zero ? "plus" : "moins")} qu’ici";
            rows.Add(new($"{local.ToString("HH:mm", CultureInfo.InvariantCulture)} à {city}", $"{Ordinal(local.ToString("dddd d MMMM", French))} · {difference}", Copy, local.ToString("HH:mm", CultureInfo.InvariantCulture)));
        }
        return rows.Count > 0 ? rows : null;
    }

    private static Dictionary<string, Unit> Units()
    {
        var units = new Dictionary<string, Unit>(StringComparer.Ordinal);
        Add("longueur", "mm", .001m, "mm", "millimetre", "millimetres");
        Add("longueur", "cm", .01m, "cm", "centimetre", "centimetres");
        Add("longueur", "m", 1, "m", "metre", "metres");
        Add("longueur", "km", 1000, "km", "kilometre", "kilometres");
        Add("longueur", "pouces", .0254m, "po", "pouce", "pouces", "in", "inch", "inches");
        Add("longueur", "pieds", .3048m, "ft", "pied", "pieds", "feet", "foot");
        Add("longueur", "miles", 1609.344m, "mi", "mile", "miles");
        Add("masse", "mg", .000001m, "mg");
        Add("masse", "g", .001m, "g", "gramme", "grammes");
        Add("masse", "kg", 1, "kg", "kilo", "kilos");
        Add("masse", "tonnes", 1000, "t", "tonne", "tonnes");
        Add("masse", "livres", .45359237m, "lb", "lbs", "livre", "livres");
        Add("masse", "onces", .028349523125m, "oz", "once", "onces");
        Add("volume", "ml", .001m, "ml");
        Add("volume", "cl", .01m, "cl");
        Add("volume", "L", 1, "l", "litre", "litres");
        Add("volume", "m³", 1000, "m3", "m³");
        Add("volume", "gallons US", 3.785411784m, "gal", "gallon", "gallons");
        Add("vitesse", "km/h", 1 / 3.6m, "km/h", "kmh");
        Add("vitesse", "m/s", 1, "m/s");
        Add("vitesse", "mph", .44704m, "mph");
        Add("vitesse", "nœuds", 1852m / 3600, "kt", "noeud", "noeuds", "nœud", "nœuds");
        Add("durée", "ms", .001m, "ms");
        Add("durée", "s", 1, "s", "sec", "seconde", "secondes");
        Add("durée", "min", 60, "min", "minute", "minutes");
        Add("durée", "h", 3600, "h", "heure", "heures");
        Add("durée", "jours", 86400, "j", "jour", "jours");
        Add("durée", "semaines", 604800, "semaine", "semaines");
        // En kelvins : une température a un zéro décalé.
        units["c"] = units["°c"] = units["celsius"] = new("température", "°C", 1, 273.15m);
        units["f"] = units["°f"] = units["fahrenheit"] = new("température", "°F", 5m / 9, 273.15m - 32 * 5m / 9);
        units["k"] = units["kelvin"] = new("température", "K", 1);
        return units;

        void Add(string kind, string name, decimal factor, params string[] spellings)
        {
            foreach (var spelling in spellings) units[spelling] = new(kind, name, factor);
        }
    }

    [GeneratedRegex(@"^(?<n>-?\d+([.,]\d+)?)\s*(?<from>°?[\p{L}/³3]+)(\s+(en|vers|to)\s+(?<to>°?[\p{L}/³3]+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnitText();

    [GeneratedRegex(@"^heure\s+((à|a|au|de|en)\s+)?(?<city>\p{L}[\p{L} '’-]*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ClockText();
}
