using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>« cron 0 3 * * 1 » : la planification Linux en français, et ses prochaines exécutions.</summary>
public static partial class CronAnswers
{
    private const int Shown = 5, YearsAhead = 9; // un 29 février peut se faire attendre huit ans
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly string[] s_days = ["dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi"],
        s_shortDays = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"], s_shortMonths = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    /// <summary>Un champ : ses valeurs, et ce qui a été tapé.</summary>
    private sealed record Field(string Text, SortedSet<int> Values)
    {
        public bool Any => Text == "*";
        public int? Step => Text.StartsWith("*/", StringComparison.Ordinal) ? int.Parse(Text.AsSpan(2), CultureInfo.InvariantCulture) : null;
        public int? Single => Values.Count == 1 ? Values.Min : null;
        /// <summary>Vrai si les valeurs se suivent, au moins trois.</summary>
        public bool Range => Values.Count > 2 && Values.Max - Values.Min == Values.Count - 1;
    }

    public static IReadOnlyList<PlanetItem>? For(string query, DateTime now)
    {
        var match = CronText().Match(query.Trim());
        if (!match.Success) return null;
        var line = match.Groups["line"].Value.ToLowerInvariant() switch
        {
            "@hourly" => "0 * * * *", "@daily" or "@midnight" => "0 0 * * *", "@weekly" => "0 0 * * 0", "@monthly" => "0 0 1 * *", "@yearly" or "@annually" => "0 0 1 1 *",
            var typed => typed
        };
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5 || Read(parts[0], 0, 59) is not { } minutes || Read(parts[1], 0, 23) is not { } hours || Read(parts[2], 1, 31) is not { } monthDays
            || Read(parts[3], 1, 12, s_shortMonths) is not { } months || Read(parts[4], 0, 7, s_shortDays) is not { } weekDays) return null;
        if (weekDays.Values.Remove(7)) weekDays.Values.Add(0); // dimanche s'écrit 0 ou 7

        var rows = new List<PlanetItem> { new(Describe(minutes, hours, monthDays, months, weekDays), $"cron · {string.Join(' ', parts)}", "Copier", string.Join(' ', parts)) };
        foreach (var next in Next(minutes, hours, monthDays, months, weekDays, now))
            rows.Add(new(QuickAnswers.Ordinal(next.ToString("dddd d MMMM yyyy à HH:mm", French)), rows.Count == 1 ? "Prochaine exécution" : "Puis", "Copier", next.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
        if (rows.Count == 1) rows[0] = rows[0] with { Description = "Cette date n'arrive jamais" };
        return rows;
    }

    private static Field? Read(string text, int low, int high, string[]? names = null)
    {
        var values = new SortedSet<int>();
        foreach (var part in text.Split(','))
        {
            var match = PartText().Match(part);
            if (!match.Success) return null;
            var step = match.Groups["step"].Success ? int.Parse(match.Groups["step"].Value, CultureInfo.InvariantCulture) : 1;
            int from = low, to = high;
            if (match.Groups["from"].Success)
            {
                if (Value(match.Groups["from"].Value) is not { } start) return null;
                from = start;
                // « 5/15 » part de 5 et va jusqu'au bout.
                to = match.Groups["to"].Success ? Value(match.Groups["to"].Value) ?? -1 : match.Groups["step"].Success ? high : start;
            }
            if (step == 0 || from < low || to > high || to < from) return null;
            for (var i = from; i <= to; i += step) values.Add(i);
        }
        return new(text, values);

        int? Value(string written)
        {
            if (int.TryParse(written, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return number;
            var place = names is null ? -1 : Array.IndexOf(names, written);
            return place < 0 ? null : place + low;
        }
    }

    private static string Describe(Field minutes, Field hours, Field monthDays, Field months, Field weekDays)
    {
        var fixedTime = false;
        string time;
        if (minutes.Single is { } minute && hours.Any) time = minute == 0 ? "Chaque heure pile" : $"Chaque heure, à la minute {minute}";
        else if (minutes.Single is { } offset && hours.Step is { } every) time = $"Toutes les {every} heures{(offset == 0 ? "" : $", à la minute {offset}")}";
        else if (!minutes.Any && !hours.Any && minutes.Values.Count * hours.Values.Count <= 4)
        {
            time = $"À {Join(hours.Values.SelectMany(h => minutes.Values.Select(m => $"{h} h {m:00}")))}";
            fixedTime = true;
        }
        else
        {
            time = minutes.Any ? "Chaque minute" : minutes.Step is { } gap ? $"Toutes les {gap} minutes" : minutes.Range ? $"Chaque minute de {minutes.Values.Min} à {minutes.Values.Max}" : $"Aux minutes {Join(minutes.Values.Select(m => $"{m}"))}";
            // La dernière heure court jusqu'à sa 59e minute.
            if (!hours.Any) time += hours.Single is { } only ? $", entre {only} h 00 et {only} h 59" : hours.Range ? $", de {hours.Values.Min} h 00 à {hours.Values.Max} h 59" : hours.Step is { } jump ? $", une heure sur {jump}" : $", à {Join(hours.Values.Select(h => $"{h} h"))}";
        }

        var days = new List<string>();
        if (!monthDays.Any) days.Add(monthDays.Step is { } apart ? $"un jour sur {apart}" : monthDays.Range ? $"du {monthDays.Values.Min} au {monthDays.Values.Max} du mois" : $"le {Join(monthDays.Values.Select(d => d == 1 ? "1er" : $"{d}"))} du mois");
        if (!weekDays.Any && weekDays.Values.Count < 7)
        {
            // La semaine commence le lundi, comme sur un calendrier français.
            var ordered = weekDays.Values.OrderBy(d => (d + 6) % 7).ToArray();
            days.Add(weekDays.Values.Count > 2 && (ordered[^1] + 6) % 7 - (ordered[0] + 6) % 7 == ordered.Length - 1 ? $"du {s_days[ordered[0]]} au {s_days[ordered[^1]]}" : $"le {Join(ordered.Select(d => s_days[d]))}");
        }
        // Avec les deux, cron se déclenche dès que l'un des deux convient.
        var when = string.Join(" ou ", days);
        if (when.Length == 0 && fixedTime) when = months.Any ? "tous les jours" : "chaque jour";
        if (!months.Any) when += $"{(when.Length > 0 ? ", " : "")}en {Join(months.Values.Select(m => French.DateTimeFormat.GetMonthName(m)))}";
        return when.Length == 0 ? time : $"{time}, {when}";
    }

    private static IEnumerable<DateTime> Next(Field minutes, Field hours, Field monthDays, Field months, Field weekDays, DateTime now)
    {
        var count = 0;
        var last = now.Year + YearsAhead > 9999 ? DateTime.MaxValue.Date : now.Date.AddYears(YearsAhead);
        for (var day = now.Date; day < last; day = day.AddDays(1))
        {
            if (!months.Values.Contains(day.Month)) continue;
            bool byMonth = monthDays.Values.Contains(day.Day), byWeek = weekDays.Values.Contains((int)day.DayOfWeek);
            if (!(monthDays.Text.StartsWith('*') || weekDays.Text.StartsWith('*') ? byMonth && byWeek : byMonth || byWeek)) continue;
            foreach (var hour in hours.Values)
                foreach (var minute in minutes.Values)
                {
                    var time = day.AddHours(hour).AddMinutes(minute);
                    if (time <= now) continue;
                    yield return time;
                    if (++count == Shown) yield break;
                }
        }
    }

    private static string Join(IEnumerable<string> parts)
    {
        string[] all = [.. parts];
        return all.Length < 2 ? string.Concat(all) : $"{string.Join(", ", all[..^1])} et {all[^1]}";
    }

    [GeneratedRegex(@"^cron\s+(?<line>@[a-z]+|\S+(\s+\S+){4})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CronText();

    [GeneratedRegex(@"^(\*|(?<from>\d{1,2}|[a-z]{3})(-(?<to>\d{1,2}|[a-z]{3}))?)(/(?<step>\d{1,2}))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartText();
}
