using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Couleur entre 0 et 1, sans correction gamma, comme dans le prototype.</summary>
public readonly record struct Rgb(float R, float G, float B)
{
    /// <summary>Lit une couleur « #19FF8C ». Une valeur invalide donne du blanc : la scène doit toujours s'afficher.</summary>
    public static Rgb Parse(string hex)
    {
        if (hex is not { Length: 7 } || hex[0] != '#' ||
            !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            return new(1, 1, 1);
        return new((value >> 16) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f);
    }
}
