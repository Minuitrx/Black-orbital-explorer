namespace BlackOrbital.Core;

/// <summary>Raccourci global. Les valeurs sont celles qu'attend RegisterHotKey.</summary>
public readonly record struct Hotkey(uint Modifiers, uint Key, string Label)
{
    private const uint Alt = 1, Control = 2, Shift = 4, Windows = 8;

    public static readonly Hotkey Default = new(Alt, 0x20, "Alt + Espace");

    /// <summary>Essayés dans l'ordre si le raccourci choisi appartient déjà à une autre application au démarrage.</summary>
    public static readonly IReadOnlyList<Hotkey> Spares = [new(Control | Alt, 0x20, "Ctrl + Alt + Espace"), new(Control | Shift, 0x20, "Ctrl + Maj + Espace")];

    /// <summary>Lit « Ctrl+Alt+Espace », « Alt+F2 » ou « Ctrl+Shift+K ». Il faut Alt, Ctrl ou Win, et une seule touche.</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        uint modifiers = 0, key = 0;
        var labels = new List<string>();
        foreach (var part in (text ?? "").Split('+', StringSplitOptions.TrimEntries))
        {
            var name = part.ToUpperInvariant();
            var modifier = name switch { "ALT" => Alt, "CTRL" => Control, "SHIFT" or "MAJ" => Shift, "WIN" => Windows, _ => 0u };
            if (modifier != 0)
            {
                modifiers |= modifier;
                labels.Add(name is "SHIFT" or "MAJ" ? "Maj" : name[0] + name[1..].ToLowerInvariant());
                continue;
            }
            if (key != 0) return false;
            key = name switch
            {
                "ESPACE" or "SPACE" => 0x20,
                { Length: 1 } when char.IsAsciiLetterOrDigit(name[0]) => name[0],
                { Length: 2 or 3 } when name[0] == 'F' && uint.TryParse(name.AsSpan(1), out var n) && n is >= 1 and <= 11 => 0x6F + n,
                _ => 0
            };
            if (key == 0) return false;
            labels.Add(key == 0x20 ? "Espace" : name);
        }
        if (key == 0 || (modifiers & (Alt | Control | Windows)) == 0) return false;
        hotkey = new(modifiers, key, string.Join(" + ", labels));
        return true;
    }
}
