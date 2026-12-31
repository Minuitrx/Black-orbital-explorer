namespace BlackOrbital.Core;

public enum PowerAction { Lock, Sleep, SignOut, Restart, ShutDown }

/// <summary>Fichiers du lanceur que l'utilisateur peut modifier ou lire.</summary>
public enum OwnFile { Scenarios, Settings, Journal, Notes }

/// <summary>Actions de Windows et outils d'administration, trouvés par la recherche.</summary>
public static class SystemCommands
{
    public static readonly IReadOnlyList<(LauncherCommand Command, CommandAction Action)> All = Present(
    [
        Power("lock", "Verrouiller", "Garde tout ouvert et demande le mot de passe", PowerAction.Lock),
        Power("veille", "Mettre en veille", "Le PC s’endort tout de suite", PowerAction.Sleep),
        Power("logoff", "Se déconnecter", "Ferme la session, après confirmation", PowerAction.SignOut),
        Power("reboot", "Redémarrer", "Après confirmation", PowerAction.Restart),
        Power("off", "Éteindre", "Après confirmation", PowerAction.ShutDown),

        Open("capture", "Capture d’écran", "Choisis une zone", "ms-screenclip:"),
        Open("ecran", "Affichage", "Résolution, fréquence, échelle", "ms-settings:display"),
        Open("son", "Son", "Sortie, micro, volume", "ms-settings:sound"),
        Open("wifi", "Réseau et Internet", "Wi-Fi, Ethernet, VPN", "ms-settings:network-status"),
        Open("bt", "Bluetooth et appareils", "Casque, souris, manette", "ms-settings:bluetooth"),
        Open("maj", "Mises à jour de Windows", "Cherche et installe", "ms-settings:windowsupdate"),
        Open("applis", "Applications installées", "Modifier ou désinstaller", "ms-settings:appsfeatures"),
        Open("demarrage", "Applications au démarrage", "Ce qui se lance avec Windows", "ms-settings:startupapps"),
        Open("imprimantes", "Imprimantes et scanners", "Ajouter ou retirer une imprimante", "ms-settings:printers"),
        Open("heure", "Date et heure", "Fuseau et synchronisation", "ms-settings:dateandtime"),
        Open("comptes", "Autres utilisateurs", "Comptes de ce PC", "ms-settings:otherusers"),
        Open("antivirus", "Sécurité Windows", "Antivirus et pare-feu", "windowsdefender:"),
        Open("infos", "Informations système", "Nom du PC, version de Windows", "ms-settings:about"),

        Open("taches", "Gestionnaire des tâches", "Processus et performances", "taskmgr.exe"),
        Open("services", "Services", "Console d’administration", "services.msc"),
        Open("evenements", "Observateur d’événements", "Journaux de Windows", "eventvwr.msc"),
        Open("periph", "Gestionnaire de périphériques", "Pilotes et matériel", "devmgmt.msc"),
        Open("disques", "Gestion des disques", "Partitions et volumes", "diskmgmt.msc"),
        Open("cartes", "Connexions réseau", "Cartes et adresses IP", "ncpa.cpl"),
        Open("regedit", "Éditeur du Registre", "À manier avec prudence", "regedit.exe"),
        Open("compmgmt", "Gestion de l’ordinateur", "Disques, services et journaux réunis", "compmgmt.msc"),
        Open("taskschd", "Planificateur de tâches", "Tâches automatiques", "taskschd.msc"),
        Open("wf", "Pare-feu avancé", "Règles entrantes et sortantes", "wf.msc"),
        Open("certmgr", "Certificats de l’utilisateur", "Magasins et autorités", "certmgr.msc"),
        Open("resmon", "Moniteur de ressources", "Qui utilise le disque, le réseau, la mémoire", "resmon.exe"),
        Open("msinfo32", "Résumé du système", "Carte mère, BIOS et pilotes", "msinfo32.exe"),
        Open("msconfig", "Configuration du système", "Démarrage et mode sans échec", "msconfig.exe"),
        Open("variables", "Variables d’environnement", "Path et les autres, dans l’onglet Avancé", "SystemPropertiesAdvanced.exe"),
        Open("gpedit", "Stratégie de groupe locale", "Règles de Windows sur ce PC", "gpedit.msc"),
        Open("secpol", "Stratégie de sécurité locale", "Mots de passe, audit et droits", "secpol.msc"),
        Open("lusrmgr", "Utilisateurs et groupes locaux", "Comptes locaux et leurs groupes", "lusrmgr.msc"),

        Edit("scenarios", "Modifier les scénarios", "Ce que lancent tes planètes", OwnFile.Scenarios),
        Edit("reglages", "Modifier les réglages du lanceur", "Raccourci, jeux, recherche web, fichiers", OwnFile.Settings),
        Edit("notes", "Mes notes", "Les lignes ajoutées avec « note … »", OwnFile.Notes),
        Edit("journal", "Journal du lanceur", "Actions, mesures et erreurs", OwnFile.Journal)
    ]);

    /// <summary>Retire les outils absents de ce Windows : l'édition Famille n'a pas les consoles de stratégie.</summary>
    private static List<(LauncherCommand, CommandAction)> Present((LauncherCommand, CommandAction)[] all)
    {
        if (!OperatingSystem.IsWindows()) return [.. all];
        string[] folders = [Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows)];
        return all.Where(c => c.Item2 is not CommandAction.Open open || open.Target.Contains(':') || folders.Any(f => File.Exists(Path.Combine(f, open.Target)))).ToList();
    }

    private static (LauncherCommand, CommandAction) Power(string key, string name, string description, PowerAction action) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Power(action));

    private static (LauncherCommand, CommandAction) Edit(string key, string name, string description, OwnFile file) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Edit(file));

    private static (LauncherCommand, CommandAction) Open(string key, string name, string description, string target) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Open(target));
}
