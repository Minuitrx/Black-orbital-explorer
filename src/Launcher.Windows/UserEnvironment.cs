using System.Security.Principal;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;

namespace BlackOrbital.Windows;

/// <summary>
/// Variables d'environnement transmises aux applis lancées. Un programme garde celles de son démarrage : sans relecture, un terminal ouvert
/// d'ici ignorerait un PATH modifié depuis par une installation.
/// </summary>
public static unsafe class UserEnvironment
{
    private static HashSet<string> s_known = [];

    /// <summary>Reprend les variables actuelles de l'utilisateur. Retourne le nombre de variables changées, ou -1 si Windows refuse.</summary>
    public static int Refresh()
    {
        using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query | TokenAccessLevels.Duplicate);
        void* block;
        if (!PInvoke.CreateEnvironmentBlock(&block, (HANDLE)identity.Token, false)) return -1;
        try
        {
            var changed = 0;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Suite de « NOM=valeur », chacune finie par un zéro. Une ligne vide termine le bloc.
            for (var line = (char*)block; *line != '\0';)
            {
                var text = new string(line);
                line += text.Length + 1;
                var equal = text.IndexOf('=');
                if (equal <= 0) continue; // « =C:=C:\ » : dossier courant d'un disque, réservé à Windows
                var (name, value) = (text[..equal], text[(equal + 1)..]);
                names.Add(name);
                if (Environment.GetEnvironmentVariable(name) == value) continue;
                Environment.SetEnvironmentVariable(name, value);
                changed++;
            }
            // Seules les variables venues d'une lecture précédente sont retirées : les autres peuvent venir du programme qui a lancé celui-ci.
            foreach (var gone in s_known.Where(name => !names.Contains(name)))
            {
                Environment.SetEnvironmentVariable(gone, null);
                changed++;
            }
            s_known = names;
            return changed;
        }
        finally
        {
            PInvoke.DestroyEnvironmentBlock(block);
        }
    }
}
