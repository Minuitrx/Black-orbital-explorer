using System.Runtime.InteropServices;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.System.Memory;

namespace BlackOrbital.Windows;

/// <summary>
/// Écoute le presse-papiers. Windows prévient à chaque copie : aucune boucle, aucune touche lue ni simulée.
/// </summary>
/// <param name="window">Fenêtre qui reçoit les signaux.</param>
public sealed unsafe class ClipboardWatcher(nint window)
{
    private const uint UnicodeText = 13; // CF_UNICODETEXT
    private const int Attempts = 5;

    // Formats posés par les gestionnaires de mots de passe pour demander l'oubli.
    private static readonly uint s_exclude = PInvoke.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    private static readonly uint s_ignore = PInvoke.RegisterClipboardFormat("Clipboard Viewer Ignore");
    private static readonly uint s_allowed = PInvoke.RegisterClipboardFormat("CanIncludeInClipboardHistory");
    private bool _listening;

    public void Start()
    {
        if (!_listening) _listening = PInvoke.AddClipboardFormatListener((HWND)window);
    }

    public void Stop()
    {
        if (_listening) PInvoke.RemoveClipboardFormatListener((HWND)window);
        _listening = false;
    }

    /// <summary>Lit le texte copié. Retourne null s'il n'y a pas de texte, ou si l'appli source demande de l'oublier.</summary>
    public string? Read()
    {
        if (!PInvoke.IsClipboardFormatAvailable(UnicodeText)) return null;
        if (!Open()) return null;
        try
        {
            // Vérifié une fois ouvert : le contenu ne peut plus changer entre le contrôle et la lecture.
            if (PInvoke.IsClipboardFormatAvailable(s_exclude) || PInvoke.IsClipboardFormatAvailable(s_ignore) || IsHistoryRefused()) return null;
            var handle = (HGLOBAL)PInvoke.GetClipboardData(UnicodeText).Value;
            if (handle.IsNull) return null;
            var data = (char*)PInvoke.GlobalLock(handle);
            if (data == null) return null;
            try
            {
                var text = new ReadOnlySpan<char>(data, (int)Math.Min(int.MaxValue, PInvoke.GlobalSize(handle) / sizeof(char)));
                var end = text.IndexOf('\0');
                return (end < 0 ? text : text[..end]).ToString();
            }
            finally
            {
                PInvoke.GlobalUnlock(handle);
            }
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>Place un texte dans le presse-papiers. Retourne faux si une autre appli le bloque.</summary>
    public bool Write(string text)
    {
        if (!Open()) return false;
        try
        {
            var size = (nuint)(text.Length + 1) * sizeof(char);
            var handle = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, size);
            if (handle.IsNull) return false;
            var data = (char*)PInvoke.GlobalLock(handle);
            text.CopyTo(new Span<char>(data, text.Length));
            data[text.Length] = '\0';
            PInvoke.GlobalUnlock(handle);
            PInvoke.EmptyClipboard();
            // En cas de succès, la mémoire appartient à Windows : il ne faut plus la libérer.
            if (!PInvoke.SetClipboardData(UnicodeText, (HANDLE)handle.Value).IsNull) return true;
            PInvoke.GlobalFree(handle);
            return false;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    private bool Open()
    {
        // Une autre appli peut tenir le presse-papiers quelques millisecondes.
        for (var i = 0; i < Attempts; i++)
        {
            if (PInvoke.OpenClipboard((HWND)window)) return true;
            Thread.Sleep(4);
        }
        return false;
    }

    private static bool IsHistoryRefused()
    {
        if (!PInvoke.IsClipboardFormatAvailable(s_allowed)) return false;
        var handle = (HGLOBAL)PInvoke.GetClipboardData(s_allowed).Value;
        if (handle.IsNull || PInvoke.GlobalSize(handle) < sizeof(int)) return true;
        var value = (int*)PInvoke.GlobalLock(handle);
        if (value == null) return true;
        var refused = *value == 0;
        PInvoke.GlobalUnlock(handle);
        return refused;
    }
}
