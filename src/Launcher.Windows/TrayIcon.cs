using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.UI.Shell;
using global::Windows.Win32.UI.WindowsAndMessaging;

namespace BlackOrbital.Windows;

public readonly record struct MenuEntry(uint Id, string Text, bool Checked = false, bool Default = false, bool Enabled = true)
{
    public static readonly MenuEntry Separator = new(0, "");
}

/// <summary>Icône près de l'horloge, avec son menu.</summary>
/// <param name="window">Fenêtre qui reçoit les clics et les choix du menu (WM_COMMAND).</param>
/// <param name="message">Message envoyé à chaque clic.</param>
public sealed unsafe class TrayIcon(nint window, uint message) : IDisposable
{
    private const uint IconId = 1;
    private const int IconResource = 32512; // icône de l'exécutable, placée ici par le compilateur C#

    /// <summary>Affiche l'icône ou change son texte. Retourne faux si la barre des tâches n'est pas prête.</summary>
    public bool Show(string status)
    {
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
        data.uCallbackMessage = message;
        data.hIcon = Icon();
        data.szTip = $"{AppInfo.Name}\n{status}";
        return PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data) || PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, &data);
    }

    /// <summary>Un clic sur l'avis de <see cref="Tell"/>.</summary>
    public const uint TipClicked = PInvoke.WM_USER + 5; // NIN_BALLOONUSERCLICK

    /// <summary>Un avis de Windows, sans son. Windows le garde pour lui quand « Ne pas déranger » est actif.</summary>
    public bool Tell(string title, string text)
    {
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_INFO;
        data.dwInfoFlags = NOTIFY_ICON_INFOTIP_FLAGS.NIIF_NOSOUND | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_RESPECT_QUIET_TIME;
        data.szInfoTitle = title;
        data.szInfo = text;
        return PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data);
    }

    public void ShowMenu(IEnumerable<MenuEntry> entries)
    {
        var menu = PInvoke.CreatePopupMenu();
        try
        {
            foreach (var entry in entries)
            {
                if (entry.Id == 0)
                {
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));
                    continue;
                }
                var flags = MENU_ITEM_FLAGS.MF_STRING | (entry.Checked ? MENU_ITEM_FLAGS.MF_CHECKED : 0) | (entry.Enabled ? 0 : MENU_ITEM_FLAGS.MF_GRAYED);
                fixed (char* text = entry.Text) PInvoke.AppendMenu(menu, flags, entry.Id, text);
                if (entry.Default) PInvoke.SetMenuDefaultItem(menu, entry.Id, 0);
            }
            System.Drawing.Point point;
            PInvoke.GetCursorPos(&point);
            // Sans cela, le menu ne se fermerait pas quand on clique ailleurs.
            PInvoke.SetForegroundWindow((HWND)window);
            PInvoke.TrackPopupMenuEx(menu, (uint)TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON, point.X, point.Y, (HWND)window, null);
        }
        finally
        {
            PInvoke.DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        var data = Describe();
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, &data);
    }

    private NOTIFYICONDATAW Describe() => new() { cbSize = (uint)sizeof(NOTIFYICONDATAW), hWnd = (HWND)window, uID = IconId };

    private static HICON Icon()
    {
        // Taille 0 et LR_DEFAULTSIZE : Windows choisit la bonne image du fichier .ico.
        var icon = PInvoke.LoadImage(PInvoke.GetModuleHandle(default(PCWSTR)), (char*)IconResource, GDI_IMAGE_TYPE.IMAGE_ICON, 0, 0,
            IMAGE_FLAGS.LR_DEFAULTSIZE | IMAGE_FLAGS.LR_SHARED);
        return icon.IsNull ? PInvoke.LoadIcon(default, PInvoke.IDI_APPLICATION) : (HICON)icon.Value;
    }
}
