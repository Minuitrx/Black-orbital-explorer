using System.Globalization;
using System.Text;

namespace BlackOrbital.Core;

/// <summary>Note la ressemblance entre une saisie et un nom, sans tenir compte des accents, de la casse ni du type d'apostrophe.</summary>
public static class FuzzyMatcher
{
    public static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in Repair(text).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(c == '’' ? '\'' : char.ToLowerInvariant(c));
        }
        return result.ToString().Trim();
    }

    /// <summary>Windows envoie un emoji en deux moitiés. Une moitié seule ferait planter string.Normalize : elle est remplacée.</summary>
    private static string Repair(string text) =>
        text.Any(char.IsSurrogate) ? string.Concat(text.EnumerateRunes()) : text;

    /// <summary>Retourne 0 si rien ne correspond, 100 pour une égalité parfaite.</summary>
    public static double Score(string query, string target) => ScoreNormalized(Normalize(query), Normalize(target));

    /// <summary>Comme <see cref="Score"/>, pour des textes déjà passés par <see cref="Normalize"/>. N'alloue rien : appelé des milliers de fois par lettre.</summary>
    public static double ScoreNormalized(string q, string t)
    {
        if (q.Length == 0 || t.Length == 0) return 0;
        if (q == t) return 100;

        var coverage = Math.Min(1.0, (double)q.Length / t.Length);
        if (t.StartsWith(q, StringComparison.Ordinal)) return 80 + 10 * coverage;

        bool wordStart = false, initials = q.Length > 1;
        var words = 0;
        for (var i = 0; i < t.Length; i++)
        {
            if (IsSeparator(t[i]) || i > 0 && !IsSeparator(t[i - 1])) continue;
            wordStart |= t.AsSpan(i).StartsWith(q, StringComparison.Ordinal);
            if (words < q.Length) initials &= t[i] == q[words];
            words++;
        }
        if (wordStart) return 65 + 10 * coverage;
        if (initials && words >= q.Length) return 60;

        if (t.Contains(q, StringComparison.Ordinal)) return 45 + 10 * coverage;
        return q.Length < 3 ? 0 : Subsequence(q, t);
    }

    private static bool IsSeparator(char c) => c is ' ' or '-' or '_' or '.' or '\'';

    private static double Subsequence(string q, string t)
    {
        int found = 0, first = -1, last = -1;
        for (var i = 0; i < t.Length && found < q.Length; i++)
        {
            if (t[i] != q[found]) continue;
            if (first < 0) first = i;
            last = i;
            found++;
        }
        if (found < q.Length) return 0;
        var density = (double)q.Length / (last - first + 1);
        return density < 0.5 ? 0 : 35 * density;
    }
}
