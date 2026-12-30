using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Calcule + - * / et les parenthèses. Aucun code n'est évalué : la saisie est lue caractère par caractère.</summary>
public static class Calculator
{
    private const int MaxLength = 128;

    public static bool TryEvaluate(string input, out decimal value)
    {
        value = 0;
        if (input.Length > MaxLength) return false;
        var text = string.Concat(input.Where(c => !char.IsWhiteSpace(c)))
            .Replace(',', '.').Replace('x', '*').Replace('X', '*').Replace('×', '*').Replace('÷', '/');
        if (text.Length == 0 || text.Any(c => !char.IsAsciiDigit(c) && !"+-*/().".Contains(c))) return false;

        var parser = new Parser(text);
        try
        {
            var result = parser.Sum();
            if (!parser.AtEnd || !parser.HasOperator) return false;
            value = result;
            return true;
        }
        catch (Exception e) when (e is FormatException or DivideByZeroException or OverflowException)
        {
            return false;
        }
    }

    public static string Format(decimal value) =>
        Math.Round(value, 6).ToString("#,0.######", CultureInfo.GetCultureInfo("fr-FR"));

    /// <summary>Résultat à coller ailleurs : sans séparateur de milliers.</summary>
    public static string FormatForCopy(decimal value) =>
        Math.Round(value, 6).ToString("0.######", CultureInfo.GetCultureInfo("fr-FR"));

    private sealed class Parser(string text)
    {
        private int _i;
        public bool HasOperator { get; private set; }
        public bool AtEnd => _i == text.Length;

        private bool Take(char c)
        {
            if (AtEnd || text[_i] != c) return false;
            _i++;
            return true;
        }

        public decimal Sum()
        {
            var value = Product();
            while (true)
            {
                if (Take('+')) { HasOperator = true; value += Product(); }
                else if (Take('-')) { HasOperator = true; value -= Product(); }
                else return value;
            }
        }

        private decimal Product()
        {
            var value = Atom();
            while (true)
            {
                if (Take('*')) { HasOperator = true; value *= Atom(); }
                else if (Take('/')) { HasOperator = true; value /= Atom(); }
                else return value;
            }
        }

        private decimal Atom()
        {
            if (Take('-')) return -Atom();
            if (Take('('))
            {
                var inner = Sum();
                return Take(')') ? inner : throw new FormatException();
            }
            var start = _i;
            while (!AtEnd && (char.IsAsciiDigit(text[_i]) || text[_i] == '.')) _i++;
            return decimal.Parse(text.AsSpan(start, _i - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }
}
