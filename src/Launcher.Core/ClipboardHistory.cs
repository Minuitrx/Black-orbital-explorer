namespace BlackOrbital.Core;

/// <summary>Derniers textes copiés, gardés en mémoire vive uniquement. Rien n'est écrit sur le disque.</summary>
public sealed class ClipboardHistory(int capacity = 30, int maxLength = 100_000)
{
    private const int PreviewLength = 90;
    private readonly List<string> _items = [];

    public IReadOnlyList<string> Items => _items;

    /// <summary>Un texte plus long n'est pas gardé : inutile de le lire.</summary>
    public int MaxLength => maxLength;

    /// <param name="text">Texte copié.</param>
    /// <param name="excluded">Vrai si l'appli source demande de ne pas garder la copie, comme un gestionnaire de mots de passe.</param>
    public bool Add(string text, bool excluded = false)
    {
        if (excluded || string.IsNullOrWhiteSpace(text) || text.Length > maxLength) return false;
        _items.Remove(text);
        _items.Insert(0, text);
        if (_items.Count > capacity) _items.RemoveRange(capacity, _items.Count - capacity);
        return true;
    }

    public void Clear() => _items.Clear();

    /// <summary>Réduit un texte à une ligne courte, sans couper un emoji en deux.</summary>
    public static string Preview(string text)
    {
        var start = text.Length > PreviewLength * 8 ? text[..(PreviewLength * 8)] : text;
        var line = string.Join(' ', start.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (line.Length <= PreviewLength && start.Length == text.Length) return line;
        var cut = Math.Min(PreviewLength, line.Length);
        if (cut > 0 && char.IsHighSurrogate(line[cut - 1])) cut--;
        return line[..cut].TrimEnd() + "…";
    }
}
