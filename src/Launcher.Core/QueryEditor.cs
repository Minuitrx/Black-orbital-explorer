using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Champ de recherche : on écrit et on efface à la place du curseur. Recolle les emojis que Windows envoie en deux moitiés.</summary>
public sealed class QueryEditor(int maxLength = QueryEditor.MaxLength)
{
    /// <summary>Plus longue saisie possible.</summary>
    public const int MaxLength = 1024;

    /// <summary>Vrai si une saisie a pu être coupée. Un emoji compte pour deux et peut laisser une place vide.</summary>
    public static bool IsFull(string text) => text.Length >= MaxLength - 1;

    private char _pendingHalf;

    public string Text { get; private set; } = "";

    /// <summary>Place du curseur dans <see cref="Text"/>, jamais au milieu d'un emoji ou d'une lettre accentuée.</summary>
    public int Caret { get; private set; }

    /// <summary>Ajoute un caractère reçu de Windows. Retourne vrai si le texte a changé.</summary>
    public bool Append(char c)
    {
        if (char.IsHighSurrogate(c))
        {
            _pendingHalf = c;
            return false;
        }
        var half = _pendingHalf;
        _pendingHalf = '\0';
        if (char.IsLowSurrogate(c)) return half != '\0' && Add(string.Concat(new ReadOnlySpan<char>(in half), new ReadOnlySpan<char>(in c)));
        return !char.IsControl(c) && Add(c.ToString());
    }

    /// <summary>Colle la première ligne non vide d'un texte, coupée à la place qui reste.</summary>
    public bool Paste(string text)
    {
        var before = Text.Length;
        foreach (var c in text.AsSpan().Trim())
        {
            if (c is '\r' or '\n') break;
            Append(c == '\t' ? ' ' : c);
        }
        _pendingHalf = '\0';
        return Text.Length != before;
    }

    /// <summary>Efface la lettre avant le curseur.</summary>
    public bool Backspace() => Remove(Before(), Caret);

    /// <summary>Efface la lettre après le curseur, comme la touche Suppr.</summary>
    public bool Delete() => Remove(Caret, After());

    /// <summary>Efface le mot avant le curseur, comme Ctrl + Retour arrière. Dans un chemin, un dossier compte pour un mot.</summary>
    public bool DeleteWord() => Remove(WordBefore(), Caret);

    /// <summary>Déplace le curseur d'une lettre ou d'un mot. Retourne vrai s'il a bougé.</summary>
    public bool Move(bool right, bool word) => MoveTo(right ? word ? WordAfter() : After() : word ? WordBefore() : Before());

    public bool MoveToStart() => MoveTo(0);

    public bool MoveToEnd() => MoveTo(Text.Length);

    public void Clear()
    {
        _pendingHalf = '\0';
        Text = "";
        Caret = 0;
    }

    private bool MoveTo(int place)
    {
        _pendingHalf = '\0';
        var moved = place != Caret;
        Caret = place;
        return moved;
    }

    private bool Remove(int from, int to)
    {
        _pendingHalf = '\0';
        if (from >= to) return false;
        Text = Text.Remove(from, to - from);
        Caret = from;
        return true;
    }

    private int Before() => StringInfo.ParseCombiningCharacters(Text).LastOrDefault(start => start < Caret, 0);

    private int After() => StringInfo.ParseCombiningCharacters(Text).FirstOrDefault(start => start > Caret, Text.Length);

    private int WordBefore()
    {
        var place = Caret;
        while (place > 0 && IsSeparator(Text[place - 1])) place--;
        while (place > 0 && !IsSeparator(Text[place - 1])) place--;
        return place;
    }

    private int WordAfter()
    {
        var place = Caret;
        while (place < Text.Length && !IsSeparator(Text[place])) place++;
        while (place < Text.Length && IsSeparator(Text[place])) place++;
        return place;
    }

    private static bool IsSeparator(char c) => c is ' ' or '\\' or '/';

    private bool Add(string text)
    {
        if (Text.Length + text.Length > maxLength) return false;
        Text = Text.Insert(Caret, text);
        Caret += text.Length;
        return true;
    }
}
