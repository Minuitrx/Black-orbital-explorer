using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Champ de recherche : on écrit et on efface à la fin du texte. Recolle les emojis que Windows envoie en deux moitiés.</summary>
public sealed class QueryEditor(int maxLength = QueryEditor.MaxLength)
{
    /// <summary>Plus longue saisie possible.</summary>
    public const int MaxLength = 1024;

    /// <summary>Vrai si une saisie a pu être coupée. Un emoji compte pour deux et peut laisser une place vide.</summary>
    public static bool IsFull(string text) => text.Length >= MaxLength - 1;

    private char _pendingHalf;

    public string Text { get; private set; } = "";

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

    public bool Backspace()
    {
        _pendingHalf = '\0';
        if (Text.Length == 0) return false;
        var starts = StringInfo.ParseCombiningCharacters(Text);
        Text = Text[..starts[^1]];
        return true;
    }

    /// <summary>Efface le dernier mot, comme Ctrl + Retour arrière.</summary>
    public bool DeleteWord()
    {
        _pendingHalf = '\0';
        if (Text.Length == 0) return false;
        Text = Text[..(Text.TrimEnd().LastIndexOf(' ') + 1)];
        return true;
    }

    public void Clear()
    {
        _pendingHalf = '\0';
        Text = "";
    }

    private bool Add(string text)
    {
        if (Text.Length + text.Length > maxLength) return false;
        Text += text;
        return true;
    }
}
