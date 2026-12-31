namespace BlackOrbital.Core;

/// <summary>
/// Les dernières saisies, rappelées par Ctrl + ↑. Gardées en mémoire vive seulement : elles peuvent être privées, et disparaissent quand le lanceur
/// se ferme.
/// </summary>
public sealed class QueryHistory(int capacity = 30)
{
    private readonly List<string> _items = [];
    private int _index; // égal au nombre de saisies : on n'en rappelle aucune
    private string _draft = "";

    /// <summary>Retient une saisie. La même, plus ancienne, est remplacée.</summary>
    public void Add(string query)
    {
        query = query.Trim();
        if (query.Length > 0)
        {
            _items.Remove(query);
            _items.Add(query);
            if (_items.Count > capacity) _items.RemoveAt(0);
        }
        _index = _items.Count;
        _draft = "";
    }

    /// <summary>La saisie d'avant. Ce qui était en cours d'écriture revient avec <see cref="Next"/>. Null s'il n'y a rien de plus ancien.</summary>
    /// <param name="current">Ce qui est écrit maintenant.</param>
    public string? Previous(string current)
    {
        if (_index == _items.Count) _draft = current;
        var index = _index - 1;
        // Celle qui est déjà à l'écran ne compte pas : il faudrait appuyer deux fois.
        if (index >= 0 && _items[index] == current.Trim()) index--;
        return index < 0 ? null : _items[_index = index];
    }

    /// <summary>La saisie d'après, puis ce qui était en cours d'écriture. Null si rien n'a été rappelé.</summary>
    public string? Next() => _index >= _items.Count ? null : ++_index == _items.Count ? _draft : _items[_index];
}
