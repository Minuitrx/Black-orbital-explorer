using System.Globalization;
using System.Numerics;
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

    /// <summary>En dessous de ce score, les lettres sont dans l'ordre mais éparpillées.</summary>
    public const double Contained = 45;

    /// <summary>À partir de ce score, la saisie est le début d'un mot du nom.</summary>
    public const double WordStart = 65;

    private const int ShortestTypo = 5;

    /// <summary>Retourne 0 si rien ne correspond, 100 pour une égalité parfaite.</summary>
    public static double Score(string query, string target) => ScoreNormalized(Normalize(query), Normalize(target));

    /// <summary>Comme <see cref="Score"/>, pour des textes déjà passés par <see cref="Normalize"/>. N'alloue rien : appelé des milliers de fois par lettre.</summary>
    public static double ScoreNormalized(string q, string t)
    {
        if (q.Length == 0 || t.Length == 0) return 0;
        if (q == t) return 100;

        var coverage = Math.Min(1.0, (double)q.Length / t.Length);
        var at = t.IndexOf(q, StringComparison.Ordinal);
        if (at == 0) return 80 + 10 * coverage;
        for (var i = at; i > 0; i = t.IndexOf(q, i + 1, StringComparison.Ordinal))
            if (IsWordStart(t, i)) return WordStart + 10 * coverage;
        if (q.Length > 1 && AreInitials(q, t)) return 60;
        if (at > 0) return Contained + 10 * coverage;
        return q.Length < 3 ? 0 : Math.Max(Subsequence(q, t), Typo(q, t));
    }

    /// <summary>Lettres présentes dans un texte, une par bit. Deux lettres peuvent partager un bit : c'est un premier tri, pas une réponse.</summary>
    public static ulong LettersOf(string normalized)
    {
        var letters = 0UL;
        foreach (var c in normalized) letters |= 1UL << (c & 63);
        return letters;
    }

    /// <summary>Faux si <see cref="ScoreNormalized"/> donnerait 0 à coup sûr : il manque la première lettre, une autre, ou deux quand une faute est permise.</summary>
    public static bool MayMatch(string typed, ulong typedLetters, ulong targetLetters) =>
        (targetLetters & 1UL << (typed[0] & 63)) != 0 && BitOperations.PopCount(typedLetters & ~targetLetters) <= (typed.Length >= ShortestTypo ? 1 : 0);

    /// <summary>Place des lettres tapées dans le nom affiché, accents compris. Longueur 0 si elles n'y sont pas d'un bloc.</summary>
    public static (int Start, int Length) Find(string query, string name)
    {
        var typed = Normalize(query);
        if (typed.Length == 0 || !Normalize(name).Contains(typed, StringComparison.Ordinal)) return default;
        (int Start, int Length) first = default;
        for (var start = 0; start < name.Length; start++)
        {
            // Normalize retire les espaces du bord : une correspondance ne commence jamais par une espace.
            if (char.IsWhiteSpace(name[start]) || char.IsLowSurrogate(name[start]) || !Normalize(name[start..]).StartsWith(typed, StringComparison.Ordinal)) continue;
            var length = 1;
            while (start + length < name.Length && Normalize(name.Substring(start, length)).Length < typed.Length) length++;
            // Le début d'un mot l'emporte, comme dans le classement.
            if (start == 0 || IsSeparator(name[start - 1])) return (start, length);
            if (first.Length == 0) first = (start, length);
        }
        return first;
    }

    private static bool IsWordStart(string text, int i) => !IsSeparator(text[i]) && (i == 0 || IsSeparator(text[i - 1]));

    /// <summary>Vrai si la saisie est faite des premières lettres des mots : « vsc » pour « visual studio code ».</summary>
    private static bool AreInitials(string q, string t)
    {
        var words = 0;
        for (var i = 0; i < t.Length && words < q.Length; i++)
        {
            if (!IsWordStart(t, i)) continue;
            if (t[i] != q[words]) return false; // presque toujours dès le premier mot
            words++;
        }
        return words == q.Length;
    }

    private static bool IsSeparator(char c) => c is ' ' or '-' or '_' or '.' or '\'';

    /// <summary>Une seule faute de frappe au début d'un mot : lettre changée, oubliée, en trop, ou deux lettres inversées.</summary>
    private static double Typo(string q, string t)
    {
        if (q.Length < ShortestTypo) return 0; // plus court, une faute rapproche trop de mots
        // La première lettre doit être juste : sinon presque tout se ressemble.
        for (var i = t.IndexOf(q[0]); i >= 0; i = i + 1 < t.Length ? t.IndexOf(q[0], i + 1) : -1)
        {
            if (i > 0 && !IsSeparator(t[i - 1])) continue;
            ReadOnlySpan<char> typed = q, word = t.AsSpan(i);
            var same = typed.CommonPrefixLength(word);
            typed = typed[same..];
            word = word[same..];
            // Le mot s'arrête une lettre avant la saisie : la dernière est en trop.
            if (word.Length == 0)
            {
                if (typed.Length == 1) return 32;
                continue;
            }
            if (word[1..].StartsWith(typed[1..]) || word.StartsWith(typed[1..]) || word[1..].StartsWith(typed)
                || typed.Length > 1 && word.Length > 1 && typed[0] == word[1] && typed[1] == word[0] && word[2..].StartsWith(typed[2..])) return 32;
        }
        return 0;
    }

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
