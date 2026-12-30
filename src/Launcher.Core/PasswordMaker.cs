using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>« mdp » ou « mdp 24 » : mots de passe tirés par le générateur cryptographique du système. Rien n'est gardé.</summary>
public static partial class PasswordMaker
{
    public const int Shortest = 8, Longest = 64, Usual = 16;

    // Sans 0 O 1 l I, qui se confondent quand on recopie à la main.
    private const string Lower = "abcdefghijkmnopqrstuvwxyz", Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", Digits = "23456789", Symbols = "!#$%&*+-=?@_";

    public static IReadOnlyList<PlanetItem>? For(string query)
    {
        var match = Request().Match(query);
        if (!match.Success) return null;
        var length = match.Groups["n"].Success ? Math.Clamp(int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture), Shortest, Longest) : Usual;
        return
        [
            Item(Make(length, Lower, Upper, Digits, Symbols), $"{length} caractères, avec symboles"),
            Item(Make(length, Lower, Upper, Digits), $"{length} caractères, sans symbole")
        ];
    }

    /// <summary>Tire jusqu'à obtenir au moins un caractère de chaque famille : aucune place n'est prévisible.</summary>
    public static string Make(int length, params string[] families)
    {
        var all = string.Concat(families);
        while (true)
        {
            var password = RandomNumberGenerator.GetString(all, length);
            if (families.All(f => password.AsSpan().ContainsAny(f))) return password;
        }
    }

    private static PlanetItem Item(string password, string description) => new(password, description, "Copier", password, Use: ItemUse.CopySecret);

    [GeneratedRegex(@"^mdp(\s+(?<n>\d{1,3}))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Request();
}
