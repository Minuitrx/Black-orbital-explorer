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
    private static readonly uint s_cloud = PInvoke.RegisterClipboardFormat("CanUploadToCloudClipboard");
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
    /// <param name="longest">Au-delà, le texte est ignoré sans être copié en mémoire.</param>
    public string? Read(int longest = int.MaxValue)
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
                if (end >= 0) text = text[..end];
                return text.Length > longest ? null : text.ToString();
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
    /// <param name="text">Texte à copier.</param>
    /// <param name="secret">Vrai pour demander à tous les historiques, celui de Windows et le nôtre compris, de ne pas le garder.</param>
    public bool Write(string text, bool secret = false)
    {
        if (!Open()) return false;
        try
        {
            PInvoke.EmptyClipboard();
            // Les marques d'abord : si l'une échoue, le secret n'est pas copié du tout.
            ReadOnlySpan<char> no = "\0\0"; // un entier à 0
            if (secret && !(Put(s_exclude, no) && Put(s_allowed, no) && Put(s_cloud, no))) return false;
            return Put(UnicodeText, text + '\0');
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    private static bool Put(uint format, ReadOnlySpan<char> content)
    {
        var handle = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)content.Length * sizeof(char));
        if (handle.IsNull) return false;
        content.CopyTo(new Span<char>(PInvoke.GlobalLock(handle), content.Length));
        PInvoke.GlobalUnlock(handle);
        // En cas de succès, la mémoire appartient à Windows : il ne faut plus la libérer.
        if (!PInvoke.SetClipboardData(format, (HANDLE)handle.Value).IsNull) return true;
        PInvoke.GlobalFree(handle);
        return false;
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
