namespace BlackOrbital.Core;

/// <summary>Derniers textes copiés, gardés en mémoire vive uniquement. Rien n'est écrit sur le disque.</summary>
public sealed class ClipboardHistory(int capacity = 30, int maxLength = 100_000)
{
    private readonly List<string> _items = [];

    public IReadOnlyList<string> Items => _items;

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
}
