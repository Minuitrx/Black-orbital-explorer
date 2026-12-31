using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Calcule + - * / ^ mod, les pourcentages, les parenthèses, les factorielles, racine, log, ln, sin, cos, tan (en degrés), abs, arrondi et pi. Aucun code n'est évalué : la saisie est lue caractère par caractère.</summary>
public static partial class Calculator
{
    private const int MaxLength = 128;

    public static bool TryEvaluate(string input, out decimal value)
    {
        value = 0;
        if (input.Length > MaxLength || HexText().IsMatch(input) || DateText().IsMatch(input)) return false;
        // Entourés d'espaces, les deux-points divisent. Collés, « 10:30 » est une heure.
        input = input.Replace(" : ", "/", StringComparison.Ordinal);
        var text = string.Concat(input.Where(c => !char.IsWhiteSpace(c)))
            .Replace(',', '.').Replace('x', '*').Replace('X', '*').Replace('×', '*').Replace('÷', '/').Replace("%de", "%*", StringComparison.OrdinalIgnoreCase)
            .Replace("²", "^2").Replace("³", "^3").Replace("√", "racine").Replace("π", "pi").ToLowerInvariant();
        if (text.Length == 0 || text.Any(c => !char.IsAsciiDigit(c) && !char.IsAsciiLetterLower(c) && !"+-*/().^%!".Contains(c))) return false;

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

    // « 0x80070005 » est un code d'erreur, pas zéro fois quatre-vingts millions. « 0 x 8 » et « 10x8 » restent des produits.
    [System.Text.RegularExpressions.GeneratedRegex(@"(?<![\d.,])0[xX][0-9]", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex HexText();

    // « 3/1/2027 » est une date, pas une division.
    [System.Text.RegularExpressions.GeneratedRegex(@"^\s*((0?[1-9]|[12]\d|3[01])/(0?[1-9]|1[0-2])/(19|20)\d{2}|(19|20)\d{2}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01]))\s*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex DateText();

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

        private string Word()
        {
            var start = _i;
            while (!AtEnd && char.IsAsciiLetterLower(text[_i])) _i++;
            return text[start.._i];
        }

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
                else if (string.CompareOrdinal(text, _i, "mod", 0, 3) == 0)
                {
                    _i += 3;
                    var divisor = Factor(out _);
                    value -= divisor * Math.Floor(value / divisor); // du signe du diviseur, comme dans un tableur
                }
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
            while (Take('!'))
            {
                HasOperator = true;
                value = Factorial(value);
            }
            if (Take('^'))
            {
                HasOperator = true;
                value = Power(value, Factor(out _));
            }
            percent = Take('%');
            return percent ? value / 100 : value;
        }

        private static decimal Factorial(decimal number)
        {
            const int largest = 27; // au-delà, le résultat ne tient plus exactement
            if (number != Math.Truncate(number) || number is < 0 or > largest) throw new FormatException();
            var result = 1m;
            for (var i = 2; i <= number; i++) result *= i;
            return result;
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
            if (!AtEnd && char.IsAsciiLetterLower(text[_i]))
            {
                var word = Word();
                if (word == "pi") return (decimal)Math.PI;
                HasOperator = true;
                var number = Atom();
                return word switch
                {
                    "racine" or "sqrt" when number >= 0 => (decimal)Math.Sqrt((double)number),
                    "log" => (decimal)Math.Log10((double)number),
                    // En degrés, comme une calculatrice de bureau. Arrondi : sin(180) donnerait un reste minuscule.
                    "sin" => (decimal)Math.Round(Math.Sin((double)number * Math.PI / 180), 12),
                    "cos" => (decimal)Math.Round(Math.Cos((double)number * Math.PI / 180), 12),
                    "tan" when Math.Abs(number % 180) != 90 => (decimal)Math.Round(Math.Tan((double)number * Math.PI / 180), 12),
                    "ln" => (decimal)Math.Log((double)number),
                    "abs" => Math.Abs(number),
                    "arrondi" or "round" => Math.Round(number, MidpointRounding.AwayFromZero),
                    _ => throw new FormatException()
                };
            }
            var start = _i;
            while (!AtEnd && (char.IsAsciiDigit(text[_i]) || text[_i] == '.')) _i++;
            return decimal.Parse(text.AsSpan(start, _i - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }
}
