using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.Graphics.Dwm;
using global::Windows.Win32.UI.WindowsAndMessaging;

namespace BlackOrbital.Windows;

/// <summary>Fenêtres qui ont leur bouton dans la barre des tâches. Seul le titre public est demandé à Windows : aucun processus n'est ouvert.</summary>
public static unsafe class WindowList
{
    private const int MaxTitle = 256;

    /// <summary>Fenêtres ouvertes, prêtes à chercher. Celles d'un jeu n'y sont jamais.</summary>
    public static IReadOnlyList<LauncherCommand> Read(GameWatcher games)
    {
        var processes = new Dictionary<uint, string>();
        foreach (var (id, name) in GameWatcher.List()) processes[id] = name;
        var found = new List<LauncherCommand>();
        var title = stackalloc char[MaxTitle];
        foreach (var window in OnTaskbar())
        {
            if (!processes.TryGetValue(OwnerOf(window), out var process) || games.IsGame(process) || IsCloaked(window)) continue;
            var length = PInvoke.GetWindowText((HWND)window, title, MaxTitle);
            if (length > 0) found.Add(LauncherCommand.ForWindow(window, new string(title, 0, length), Path.GetFileNameWithoutExtension(process)));
        }
        return found;
    }

    /// <summary>Montre une fenêtre, et la sort de la barre des tâches si elle y est réduite. Faux si elle a disparu.</summary>
    public static bool Show(nint window)
    {
        if (!PInvoke.IsWindow((HWND)window)) return false;
        if (PInvoke.IsIconic((HWND)window)) PInvoke.ShowWindowAsync((HWND)window, SHOW_WINDOW_CMD.SW_RESTORE);
        return PInvoke.SetForegroundWindow((HWND)window);
    }

    internal static List<nint> OnTaskbar()
    {
        var windows = new List<nint>();
        var handle = GCHandle.Alloc(windows);
        try
        {
            PInvoke.EnumWindows(&Collect, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
        return windows;
    }

    internal static uint OwnerOf(nint window)
    {
        uint owner;
        PInvoke.GetWindowThreadProcessId((HWND)window, &owner);
        return owner;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static BOOL Collect(HWND window, LPARAM state)
    {
        if (PInvoke.IsWindowVisible(window) && IsOnTaskbar(window)) ((List<nint>)GCHandle.FromIntPtr(state.Value).Target!).Add((nint)window.Value);
        return true;
    }

    /// <summary>
    /// Vrai pour une fenêtre qui a son bouton dans la barre des tâches. Le bureau et la barre elle-même appartiennent aussi à
    /// l'explorateur : leur demander de se fermer proposerait d'éteindre le PC.
    /// </summary>
    private static bool IsOnTaskbar(HWND window)
    {
        if (window == PInvoke.GetShellWindow()) return false;
        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        if (style.HasFlag(WINDOW_EX_STYLE.WS_EX_APPWINDOW)) return true;
        return !style.HasFlag(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) && PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull;
    }

    /// <summary>Une appli du Store suspendue garde une fenêtre « visible » que personne ne voit.</summary>
    private static bool IsCloaked(nint window)
    {
        uint cloaked = 0;
        return PInvoke.DwmGetWindowAttribute((HWND)window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }
}
