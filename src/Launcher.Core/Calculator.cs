using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Calcule + - * / ^, les pourcentages et les parenthèses. Aucun code n'est évalué : la saisie est lue caractère par caractère.</summary>
public static class Calculator
{
    private const int MaxLength = 128;

    public static bool TryEvaluate(string input, out decimal value)
    {
        value = 0;
        if (input.Length > MaxLength) return false;
        var text = string.Concat(input.Where(c => !char.IsWhiteSpace(c)))
            .Replace(',', '.').Replace('x', '*').Replace('X', '*').Replace('×', '*').Replace('÷', '/').Replace("%de", "%*", StringComparison.OrdinalIgnoreCase);
        if (text.Length == 0 || text.Any(c => !char.IsAsciiDigit(c) && !"+-*/().^%".Contains(c))) return false;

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

        /// <summary>Vrai si le dernier produit lu était un pourcentage seul, comme dans « 150 + 20% ».</summary>
        private bool _percentAlone;

        public decimal Sum()
        {
            var value = Product();
            while (true)
            {
                var sign = Take('+') ? 1 : Take('-') ? -1 : 0;
                if (sign == 0) return value;
                HasOperator = true;
                var term = Product();
                value += sign * (_percentAlone ? value * term : term);
                _percentAlone = false;
            }
        }

        private decimal Product()
        {
            var value = Factor(out var percent);
            while (true)
            {
                if (Take('*')) value *= Factor(out _);
                else if (Take('/')) value /= Factor(out _);
                else
                {
                    _percentAlone = percent;
                    return value;
                }
                HasOperator = true;
                percent = false;
            }
        }

        private decimal Factor(out bool percent)
        {
            if (Take('-')) return -Factor(out percent);
            var value = Atom();
            if (Take('^'))
            {
                HasOperator = true;
                value = Power(value, Factor(out _));
            }
            percent = Take('%');
            return percent ? value / 100 : value;
        }

        private static decimal Power(decimal number, decimal exponent)
        {
            const int limit = 1000;
            if (exponent != Math.Truncate(exponent) || Math.Abs(exponent) > limit) throw new FormatException();
            var result = 1m;
            for (var i = 0; i < Math.Abs(exponent); i++) result *= number;
            return exponent < 0 ? 1 / result : result;
        }

        private decimal Atom()
        {
            if (Take('('))
            {
                var inner = Sum();
                _percentAlone = false;
                return Take(')') ? inner : throw new FormatException();
            }
            var start = _i;
            while (!AtEnd && (char.IsAsciiDigit(text[_i]) || text[_i] == '.')) _i++;
            return decimal.Parse(text.AsSpan(start, _i - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }
}
