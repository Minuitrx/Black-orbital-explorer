using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Comptes de la journée : heures de travail, semaines, jours fériés et ouvrés, TVA, moyenne et codes de caractères.</summary>
public static partial class QuickAnswers
{
    private const int MinutesInDay = 24 * 60;

    /// <summary>« 8h45 à 12h30 et 13h30 à 17h », « 14h30 + 2h15 » ou « 1h30 » seul.</summary>
    private static List<PlanetItem>? Hours(string query)
    {
        if (RangesText().Match(query) is { Success: true } ranges)
        {
            List<int> from = Minutes(ranges.Groups["from"]), to = Minutes(ranges.Groups["to"]);
            if (from.Concat(to).Any(m => m is < 0 or > MinutesInDay)) return null;
            // « 14h30 - 2h15 » retire une durée. « 22h à 6h » passe minuit.
            if (from.Count == 1 && from[0] > to[0] && ranges.Groups["link"].Value == "-") return Span(from[0] - to[0], "Différence");
            var worked = from.Zip(to, (a, b) => b >= a ? b - a : b + MinutesInDay - a).Sum();
            return Span(worked, from.Count > 1 ? $"Total de {from.Count} plages" : to[0] < from[0] ? "Durée, en passant minuit" : "Durée");
        }
        if (SumText().Match(query) is { Success: true } sum)
        {
            var parts = Minutes(sum.Groups["t"]);
            if (parts.Contains(-1)) return null;
            var total = parts[0];
            for (var i = 0; i < sum.Groups["sign"].Captures.Count; i++) total += sum.Groups["sign"].Captures[i].Value == "+" ? parts[i + 1] : -parts[i + 1];
            return total < 0 ? null : Span(total, "Total");
        }
        return HourMinutes().Match(query) is { Success: true } single && Minute(single.Groups["t"].Value) is >= 0 and var minutes ? Span(minutes, "Durée") : null;

        static List<int> Minutes(Group group) => group.Captures.Select(c => Minute(c.Value)).ToList();

        static List<PlanetItem> Span(int minutes, string label) =>
        [
            Row($"{minutes / 60}h{minutes % 60:00}", label),
            Row($"{Write(minutes / 60m)} h", "En heures, pour une feuille de temps"),
            Row($"{minutes.ToString("#,0", French)} min", "En minutes")
        ];
    }

    /// <summary>« maintenant » : l'heure et la date, prêtes à coller dans un ticket.</summary>
    private static List<PlanetItem>? Now(string query, DateTimeOffset now) => !query.Equals("maintenant", StringComparison.OrdinalIgnoreCase) ? null :
    [
        Row(now.ToString("HH:mm", CultureInfo.InvariantCulture), Ordinal(now.ToString("dddd d MMMM yyyy", French))),
        Row(now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), "Pour un ticket"),
        Row(now.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture), "Pour un nom de fichier"),
        Row(now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture), "Format ISO 8601")
    ];

    /// <summary>Minutes de « 8h45 », « 8:45 », « 2h » ou « 45 min ». -1 si les minutes dépassent 59.</summary>
    private static int Minute(string text)
    {
        var digits = NumberText().Matches(text).Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        if (!text.Contains(':') && !text.Contains('h', StringComparison.OrdinalIgnoreCase)) return digits[0];
        return digits.Count == 1 ? digits[0] * 60 : digits[1] > 59 ? -1 : digits[0] * 60 + digits[1];
    }

    /// <summary>« semaine », « semaine 12 », « demain », « feries », « jours avant noel » ou « du 4/1/2027 au 29/1/2027 ».</summary>
    public static IReadOnlyList<PlanetItem>? Calendar(string query, DateOnly today)
    {
        var text = FuzzyMatcher.Normalize(query);
        if (text is "semaine" or "aujourd'hui" or "demain" or "hier")
        {
            var rows = Date($"dans {(text == "demain" ? 1 : 0)} jours", today)!;
            if (text == "hier") rows = Date("il y a 1 jour", today)!;
            return text == "semaine" ? [rows[3], .. rows.Take(3)] : rows;
        }
        if (text is "apres-demain" or "apres demain") return Date("dans 2 jours", today);
        if (text is "avant-hier" or "avant hier") return Date("il y a 2 jours", today);
        if (WeekdayText().Match(text) is { Success: true } named)
        {
            var wantedDay = (DayOfWeek)((Array.IndexOf(s_weekdays, named.Groups["day"].Value) + 1) % 7);
            var ahead = ((int)wantedDay - (int)today.DayOfWeek + 7) % 7;
            return named.Groups["last"].Success ? Date($"il y a {7 - ahead} jours", today) : Date($"dans {(ahead == 0 ? 7 : ahead)} jours", today);
        }
        if (NamedDayText().IsMatch(text)) return TryDay(text, today, false, out var written) ? Date(written.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), today) : null;
        if (AgeText().Match(text) is { Success: true } born) return TryDay(born.Groups["day"].Value, today, true, out var birth) ? Age(birth, today) : null;
        if (WeekText().Match(text) is { Success: true } week)
        {
            var number = int.Parse(week.Groups["n"].Value, CultureInfo.InvariantCulture);
            var now = ISOWeek.GetYear(today.ToDateTime(default));
            // Sans année : la plus proche. Fin décembre, « semaine 2 » parle de janvier qui vient.
            int[] years = week.Groups["year"].Success ? [int.Parse(week.Groups["year"].Value, CultureInfo.InvariantCulture)] : [now - 1, now, now + 1];
            years = [.. years.Where(y => y is > 1 and < 9998 && number >= 1 && number <= ISOWeek.GetWeeksInYear(y))];
            if (years.Length == 0) return null;
            var year = years.MinBy(y => Math.Abs((ISOWeek.ToDateTime(y, number, DayOfWeek.Thursday) - today.ToDateTime(default)).TotalDays));
            var monday = DateOnly.FromDateTime(ISOWeek.ToDateTime(year, number, DayOfWeek.Monday));
            return [Row($"Du {Day(monday)} au {Day(monday.AddDays(6))} {monday.AddDays(6).Year}", $"Semaine {number} de {year}"), Row(Short(monday), "Lundi"), Row(Short(monday.AddDays(4)), "Vendredi")];
        }
        if (HolidayText().Match(text) is { Success: true } wanted)
        {
            var year = wanted.Groups["year"].Success ? int.Parse(wanted.Groups["year"].Value, CultureInfo.InvariantCulture) : today.Year;
            var days = Holidays(year).ToList();
            // Sans année : les onze prochains, pas ceux qui sont passés.
            if (!wanted.Groups["year"].Success) days = days.Concat(Holidays(year + 1)).Where(d => d.Day >= today).Take(days.Count).ToList();
            return days.Select(d => Row(Ordinal(d.Day.ToString("dddd d MMMM yyyy", French)), d.Name)).ToList();
        }
        if (UntilText().Match(text) is { Success: true } until)
        {
            var after = until.Groups["way"].Value is "depuis";
            return TryDay(until.Groups["day"].Value, today, after, out var day) ? Between(after ? day : today, after ? today : day) : null;
        }
        return BetweenText().Match(text) is { Success: true } between && TryDay(between.Groups["a"].Value, today, false, out var first) && TryDay(between.Groups["b"].Value, today, false, out var last)
            ? Between(first, last, both: true) : null;

        static string Day(DateOnly day) => Ordinal(day.ToString("d MMMM", French));
        static string Short(DateOnly day) => day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static readonly string[] s_months = ["janvier", "fevrier", "mars", "avril", "mai", "juin", "juillet", "aout", "septembre", "octobre", "novembre", "decembre"];

    private static readonly string[] s_weekdays = ["lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche"];

    /// <summary>Âge d'une personne, d'un contrat ou d'un PC. Null si le jour n'est pas encore passé.</summary>
    private static List<PlanetItem>? Age(DateOnly birth, DateOnly today)
    {
        if (birth > today) return null;
        var years = today.Year - birth.Year;
        if (birth.AddYears(years) > today) years--;
        // Né un 29 février : AddYears donne le 28 les autres années.
        var next = birth.AddYears(years + 1);
        var months = 0;
        while (birth.AddYears(years).AddMonths(months + 1) <= today) months++;
        var days = today.DayNumber - birth.DayNumber;
        var wait = next.DayNumber - today.DayNumber;
        return
        [
            Row(years == 0 ? months > 0 ? $"{months} mois" : "Moins d’un mois" : $"{years} {(years > 1 ? "ans" : "an")}{(months > 0 ? $" et {months} mois" : "")}", $"Depuis le {Ordinal(birth.ToString("dddd d MMMM yyyy", French)).Replace("Le ", "le ")}"),
            Row($"{days.ToString("#,0", French)} {(days > 1 ? "jours" : "jour")}", "En jours"),
            Row(Ordinal(next.ToString("dddd d MMMM yyyy", French)), $"{years + 1} {(years > 0 ? "ans" : "an")}, dans {wait} {(wait > 1 ? "jours" : "jour")}")
        ];
    }

    /// <param name="first">Premier jour.</param>
    /// <param name="last">Dernier jour.</param>
    /// <param name="both">Vrai pour une période, comme un congé : le premier jour compte aussi.</param>
    private static List<PlanetItem>? Between(DateOnly first, DateOnly last, bool both = false)
    {
        const int longest = 366 * 100;
        var days = last.DayNumber - first.DayNumber;
        if (days is < 0 or > longest) return null;
        var holidays = Enumerable.Range(first.Year, last.Year - first.Year + 1).SelectMany(Holidays).Select(h => h.Day).ToHashSet();
        var worked = 0;
        for (var day = both ? first : first.AddDays(1); day <= last; day = day.AddDays(1))
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(day)) worked++;
        var total = both ? days + 1 : days;
        List<PlanetItem> rows =
        [
            Row($"{total.ToString("#,0", French)} {(total > 1 ? "jours" : "jour")}", $"Du {Ordinal(first.ToString("d MMMM yyyy", French))} au {Ordinal(last.ToString("d MMMM yyyy", French))}{(both ? ", les deux compris" : "")}"),
            Row($"{worked.ToString("#,0", French)} {(worked > 1 ? "jours ouvrés" : "jour ouvré")}", "Sans les week-ends ni les jours fériés de France")
        ];
        var rest = total % 7 == 0 ? "" : $" et {total % 7} {(total % 7 > 1 ? "jours" : "jour")}";
        if (total >= 7) rows.Add(Row($"{(total / 7).ToString("#,0", French)} {(total / 7 > 1 ? "semaines" : "semaine")}{rest}", "En semaines"));
        return rows;
    }

    /// <summary>« 1er janvier », et non « 1 janvier ».</summary>
    internal static string Ordinal(string date) => FirstText().Replace(date, "1er ");

    [GeneratedRegex(@"\b1 (?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex FirstText();

    private static bool TryDay(string text, DateOnly today, bool past, out DateOnly day)
    {
        if (DateOnly.TryParseExact(text, ["d/M/yyyy", "yyyy-M-d"], CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) return day.Year is > 1 and < 9999;
        if (NamedDayText().Match(text) is { Success: true } named)
        {
            int number = int.Parse(named.Groups["n"].Value, CultureInfo.InvariantCulture), month = Array.IndexOf(s_months, named.Groups["month"].Value) + 1;
            // Sans année : le prochain, ou le dernier passé. Huit ans suffisent pour retrouver un 29 février.
            int[] years = named.Groups["year"].Success ? [int.Parse(named.Groups["year"].Value, CultureInfo.InvariantCulture)] : [.. Enumerable.Range(0, 9).Select(n => today.Year + (past ? -n : n))];
            foreach (var year in years)
                if (number >= 1 && number <= DateTime.DaysInMonth(year, month) && new DateOnly(year, month, number) is var found && (named.Groups["year"].Success || (past ? found <= today : found >= today)))
                {
                    day = found;
                    return true;
                }
            return false;
        }
        // Une fête par son début, « noel » ou « nouvel an » : la prochaine, ou la dernière passée.
        var all = Holidays(today.Year - 1).Concat(Holidays(today.Year)).Concat(Holidays(today.Year + 1)).Where(h => text.Length > 3 && Named(h.Name, text));
        // « noel 2028 » : cette année-là, passée ou non.
        if (text.Length > 8 && text[^5] == ' ' && int.TryParse(text[^4..], NumberStyles.None, CultureInfo.InvariantCulture, out var asked))
        {
            var feast = text[..^5];
            day = feast == "paques" && asked is >= 1583 and <= 9998 ? Easter(asked) : Holidays(asked).Where(h => Named(h.Name, feast)).Select(h => h.Day).FirstOrDefault();
            return day != default;
        }
        // Le dimanche de Pâques n'est pas férié, mais c'est lui qu'on cherche.
        if (text == "paques") all = Enumerable.Range(today.Year - 1, 3).Select(year => (Easter(year), "Pâques"));
        day = (past ? all.Where(h => h.Day <= today).Select(h => h.Day).DefaultIfEmpty().Max() : all.Where(h => h.Day >= today).Select(h => h.Day).DefaultIfEmpty().Min());
        return day != default;

        static bool Named(string name, string text) => FuzzyMatcher.Normalize(name) is var known && (known.StartsWith(text, StringComparison.Ordinal) || text == "nouvel an" && known == "jour de l'an");
    }

    /// <summary>Les onze jours fériés de France, dans l'ordre.</summary>
    private static IEnumerable<(DateOnly Day, string Name)> Holidays(int year)
    {
        if (year is < 1583 or > 9998) return []; // avant le calendrier grégorien, Pâques se calcule autrement
        var easter = Easter(year);
        return new[]
        {
            (new DateOnly(year, 1, 1), "Jour de l'an"), (easter.AddDays(1), "Lundi de Pâques"), (new(year, 5, 1), "Fête du travail"), (new(year, 5, 8), "Victoire de 1945"),
            (easter.AddDays(39), "Ascension"), (easter.AddDays(50), "Lundi de Pentecôte"), (new(year, 7, 14), "Fête nationale"), (new(year, 8, 15), "Assomption"),
            (new(year, 11, 1), "Toussaint"), (new(year, 11, 11), "Armistice de 1918"), (new(year, 12, 25), "Noël")
        }.OrderBy(h => h.Item1);
    }

    /// <summary>Dimanche de Pâques, par la méthode de Meeus.</summary>
    private static DateOnly Easter(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30,
            e = (32 + 2 * (b % 4) + 2 * (c / 4) - d - c % 4) % 7, m = (a + 11 * d + 22 * e) / 451, n = d + e - 7 * m + 114;
        return new(year, n / 31, n % 31 + 1);
    }

    /// <summary>« 100 ht », « 120 ttc » ou « 100 ht 10% ».</summary>
    private static List<PlanetItem>? Tax(string query)
    {
        var match = TaxText().Match(query);
        if (!match.Success || !TryDecimal(match.Groups["n"].Value, out var amount) || amount > 1e15m) return null;
        var without = match.Groups["kind"].Value.Equals("ht", StringComparison.OrdinalIgnoreCase);
        decimal[] rates = [20, 10, 5.5m];
        if (match.Groups["rate"].Success)
        {
            if (!TryDecimal(match.Groups["rate"].Value, out var rate) || rate > 100) return null;
            rates = [rate];
        }
        return rates.Select(r =>
        {
            var other = without ? amount * (1 + r / 100) : amount / (1 + r / 100);
            var money = Math.Round(other, 2, MidpointRounding.AwayFromZero);
            return new PlanetItem($"{Money(money)} € {(without ? "TTC" : "HT")}", $"TVA à {r.ToString("0.##", French)} % : {Money(Math.Abs(money - amount))} €", Copy, money.ToString("0.00", French));
        }).ToList();

        static string Money(decimal value) => value.ToString("#,0.00", French);
    }

    /// <summary>« moyenne 12 15 18 » ou « somme 12 ; 15 ; 18 ».</summary>
    private static List<PlanetItem>? Series(string query)
    {
        var match = SeriesText().Match(query);
        if (!match.Success) return null;
        var numbers = new List<decimal>();
        foreach (var part in match.Groups["list"].Value.Split([' ', ';', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!TryDecimal(part, out var number) || Math.Abs(number) > 1e18m) return null;
            numbers.Add(number);
        }
        var sum = numbers.Sum();
        PlanetItem mean = Figure(sum / numbers.Count, $"Moyenne de {numbers.Count} {(numbers.Count > 1 ? "nombres" : "nombre")}"), total = Figure(sum, "Somme");
        var first = match.Groups["word"].Value.StartsWith("s", StringComparison.OrdinalIgnoreCase);
        return [first ? total : mean, first ? mean : total, Figure(numbers.Min(), "Le plus petit"), Figure(numbers.Max(), "Le plus grand")];

        static PlanetItem Figure(decimal value, string what) => new(Calculator.Format(value), what, Copy, Calculator.FormatForCopy(value));
    }

    /// <summary>« ascii A », « ascii 65 » ou « ascii é ».</summary>
    private static List<PlanetItem>? Character(string query)
    {
        var match = CharacterText().Match(query);
        if (!match.Success) return null;
        var typed = match.Groups["c"].Value;
        if (!int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var code) || typed.Length == 1)
        {
            var runes = typed.EnumerateRunes().ToList();
            if (runes.Count != 1 || runes[0] == System.Text.Rune.ReplacementChar) return null;
            code = runes[0].Value;
        }
        if (!System.Text.Rune.TryCreate(code, out var rune)) return null;
        var rows = new List<PlanetItem>();
        if (!System.Text.Rune.IsControl(rune) && !System.Text.Rune.IsWhiteSpace(rune)) rows.Add(Row(rune.ToString(), "Caractère"));
        rows.AddRange([Row($"{code}", "Code décimal"), Row($"0x{code:X2}", "Code hexadécimal"), Row($"U+{code:X4}", "Unicode")]);
        var bytes = new byte[4];
        rows.Add(Row(Convert.ToHexString(bytes, 0, rune.EncodeToUtf8(bytes)), "En UTF-8"));
        if (code is > 31 and < 256 && code != 127) rows.Add(Row(code < 128 ? $"Alt + {code}" : $"Alt + 0{code}", "Au pavé numérique"));
        return rows;
    }

    private static bool TryDecimal(string text, out decimal value) =>
        decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private const string ClockPart = @"(\d{1,2}\s*h\s*(\d{1,2})?|\d{1,2}:\d{2})", SpanPart = @"(\d{1,4}\s*h\s*(\d{1,2}(\s*(min|mn))?)?|\d{1,3}:\d{2}|\d{1,5}\s*(min|mn))";

    [GeneratedRegex(@"^(de\s+)?(?<from>" + ClockPart + @")\s*(?<link>à|a|-)\s*(?<to>" + ClockPart + @")(\s*(,|et|puis|\+)?\s*(de\s+)?(?<from>" + ClockPart + @")\s*(à|a|-)\s*(?<to>" + ClockPart + @")){0,9}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RangesText();

    [GeneratedRegex(@"^(?<t>" + SpanPart + @")(\s*(?<sign>[+-])\s*(?<t>" + SpanPart + @")){1,20}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SumText();

    [GeneratedRegex(@"^(?<t>\d{1,4}\s*h\s*\d{1,2})(\s*(min|mn))?(\s+en\s+(minutes?|min|heures?|h))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HourMinutes();

    [GeneratedRegex(@"\d+", RegexOptions.CultureInvariant)]
    private static partial Regex NumberText();

    [GeneratedRegex(@"^(le\s+)?(?<n>\d{1,2})(er)?\s+(?<month>janvier|fevrier|mars|avril|mai|juin|juillet|aout|septembre|octobre|novembre|decembre)(\s+(?<year>(19|20)\d{2}))?$", RegexOptions.CultureInvariant)]
    private static partial Regex NamedDayText();

    [GeneratedRegex(@"^(ce\s+)?(?<day>lundi|mardi|mercredi|jeudi|vendredi|samedi|dimanche)(\s+(prochain|(?<last>dernier)))?$", RegexOptions.CultureInvariant)]
    private static partial Regex WeekdayText();

    [GeneratedRegex(@"^(age|ne\s+le|nee\s+le|age\s+de|ne\(e\)\s+le)\s+(?<day>\d\S{7,9}|\d{1,2}(er)?\s\S+\s\d{4})$", RegexOptions.CultureInvariant)]
    private static partial Regex AgeText();

    [GeneratedRegex(@"^semaine\s+(?<n>\d{1,2})(\s+(de\s+)?(?<year>\d{4}))?$", RegexOptions.CultureInvariant)]
    private static partial Regex WeekText();

    [GeneratedRegex(@"^(jours?\s+)?feries?(\s+(?<year>\d{4}))?$", RegexOptions.CultureInvariant)]
    private static partial Regex HolidayText();

    [GeneratedRegex(@"^jours?\s+(?<way>avant|depuis|jusqu'a)\s+(le\s+)?(?<day>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex UntilText();

    [GeneratedRegex(@"^((jours?\s+)?(ouvres\s+)?(du|entre)(\s+le)?)\s+(?<a>[\d/-]{8,10})\s+(au|et)(\s+le)?\s+(?<b>[\d/-]{8,10})$", RegexOptions.CultureInvariant)]
    private static partial Regex BetweenText();

    [GeneratedRegex(@"^(?<n>\d+([.,]\d+)?)\s*€?\s*(?<kind>ht|ttc)(\s+(à\s+|a\s+)?(?<rate>\d+([.,]\d+)?)\s*%)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TaxText();

    [GeneratedRegex(@"^(?<word>moyenne|somme)\s+(?<list>-?\d[\d.,;\s-]*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeriesText();

    [GeneratedRegex(@"^ascii\s+(?<c>\S+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterText();
}
