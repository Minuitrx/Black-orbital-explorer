namespace BlackOrbital.Core;

public enum PowerAction { Lock, Sleep, Hibernate, SignOut, Restart, RestartToFirmware, ShutDown }

/// <summary>Fichiers du lanceur que l'utilisateur peut modifier ou lire.</summary>
public enum OwnFile { Scenarios, Settings, Journal, Notes }

/// <summary>Actions de Windows et outils d'administration, trouvés par la recherche.</summary>
public static class SystemCommands
{
    public static readonly IReadOnlyList<(LauncherCommand Command, CommandAction Action)> All = Present(
    [
        Power("lock", "Verrouiller", "Garde tout ouvert et demande le mot de passe", PowerAction.Lock),
        Power("veille", "Mettre en veille", "Le PC s’endort tout de suite", PowerAction.Sleep),
        Power("hibernation", "Mettre en veille prolongée", "Éteint le PC et retrouve tout au réveil", PowerAction.Hibernate, "hiberner", "veille prolongee"),
        Power("logoff", "Se déconnecter", "Ferme la session, après confirmation", PowerAction.SignOut),
        Power("reboot", "Redémarrer", "Après confirmation", PowerAction.Restart),
        Power("uefi", "Redémarrer dans le BIOS", "Après confirmation, puis l’accord administrateur de Windows", PowerAction.RestartToFirmware, "bios", "redemarrer dans le bios", "redemarrer dans l'uefi", "redemarre dans le bios"),
        Power("off", "Éteindre", "Après confirmation", PowerAction.ShutDown),

        Open("capture", "Capture d’écran", "Choisis une zone", "ms-screenclip:", "screenshot"),
        Open("ecran", "Affichage", "Résolution, fréquence, échelle", "ms-settings:display", "moniteur", "resolution", "hdr", "luminosite"),
        Open("frequence", "Fréquence de l’écran", "Hz et profondeur de couleur, écran par écran", "ms-settings:display-advanced", "frequence ecran", "hz", "taux de rafraichissement", "rafraichissement"),
        Open("camera", "Caméra", "Applis autorisées à filmer", "ms-settings:privacy-webcam", "webcam"),
        Open("son", "Son", "Sortie, micro, volume", "ms-settings:sound", "audio", "haut-parleurs", "casque", "micro"),
        Open("wifi", "Réseau et Internet", "Wi-Fi, Ethernet, VPN", "ms-settings:network-status", "internet", "ethernet"),
        Open("bt", "Bluetooth et appareils", "Casque, souris, manette", "ms-settings:bluetooth"),
        Open("maj", "Mises à jour de Windows", "Cherche et installe", "ms-settings:windowsupdate", "windows update", "mise a jour"),
        Open("applis", "Applications installées", "Modifier ou désinstaller", "ms-settings:appsfeatures", "desinstaller", "programmes", "appwiz"),
        Open("demarrage", "Applications au démarrage", "Ce qui se lance avec Windows", "ms-settings:startupapps", "programmes au demarrage", "applis au demarrage"),
        Open("imprimantes", "Imprimantes et scanners", "Ajouter ou retirer une imprimante", "ms-settings:printers", "printers"),
        Open("heure", "Date et heure", "Fuseau et synchronisation", "ms-settings:dateandtime", "fuseau horaire"),
        Open("comptes", "Autres utilisateurs", "Comptes de ce PC", "ms-settings:otherusers", "utilisateurs"),
        Open("antivirus", "Sécurité Windows", "Antivirus et pare-feu", "windowsdefender:", "defender"),
        Open("couleurs", "Couleurs de Windows", "Mode sombre ou clair", "ms-settings:colors", "mode sombre", "mode clair", "theme", "theme sombre", "theme clair"),
        Open("fond", "Fond d’écran", "Image, couleur ou diaporama", "ms-settings:personalization-background", "wallpaper"),
        Open("alimentation", "Alimentation et mise en veille", "Quand l’écran et le PC s’endorment", "ms-settings:powersleep", "energie", "batterie"),
        Open("notifs", "Notifications", "Applis autorisées, ne pas déranger", "ms-settings:notifications", "ne pas deranger"),
        Open("souris", "Souris", "Vitesse, boutons, défilement", "ms-settings:mousetouchpad", "sensibilite souris", "sensibilite de la souris"),
        Open("clavier", "Saisie et clavier", "Correction, suggestions, claviers", "ms-settings:typing"),
        Open("langue", "Langue et région", "Langue de Windows, clavier, formats", "ms-settings:regionlanguage", "region"),
        Open("veilleuse", "Éclairage nocturne", "Moins de bleu le soir", "ms-settings:nightlight", "night light", "lumiere bleue"),
        Open("defaut", "Applications par défaut", "Navigateur, photos, PDF", "ms-settings:defaultapps", "navigateur par defaut"),
        Open("stockage", "Stockage", "Place utilisée et nettoyage de Windows", "ms-settings:storagesense"),
        Open("vpn", "VPN", "Ajouter ou connecter un VPN", "ms-settings:network-vpn"),
        Open("avion", "Mode avion", "Coupe le Wi-Fi et le Bluetooth", "ms-settings:network-airplanemode"),
        Open("horloge", "Horloge", "Alarmes, minuteurs et chronomètre de Windows", "ms-clock:", "alarme", "minuteur", "chronometre", "reveil"),
        Open("proxy", "Proxy", "Serveur et script de configuration", "ms-settings:network-proxy"),
        Open("depannage", "Résolution des problèmes", "Les outils de réparation de Windows", "ms-settings:troubleshoot"),
        Open("recuperation", "Récupération", "Réinitialiser, démarrage avancé", "ms-settings:recovery", "reinitialiser"),
        Open("activation", "Activation de Windows", "État et clé de produit", "ms-settings:activation", "licence"),
        Open("parametres", "Paramètres de Windows", "Tous les réglages", "ms-settings:", "settings"),
        Open("panneau", "Panneau de configuration", "Les anciens réglages de Windows", "control.exe"),
        Open("infos", "Informations système", "Nom du PC, version de Windows", "ms-settings:about"),

        Open("taches", "Gestionnaire des tâches", "Processus et performances", "taskmgr.exe", "processus"),
        Open("services", "Services", "Console d’administration", "services.msc"),
        Open("evenements", "Observateur d’événements", "Journaux de Windows", "eventvwr.msc"),
        Open("periph", "Gestionnaire de périphériques", "Pilotes et matériel", "devmgmt.msc"),
        Open("disques", "Gestion des disques", "Partitions et volumes", "diskmgmt.msc", "partitions", "gerer les disques"),
        Open("cartes", "Connexions réseau", "Cartes et adresses IP", "ncpa.cpl", "carte reseau"),
        Open("regedit", "Éditeur du Registre", "À manier avec prudence", "regedit.exe"),
        Open("compmgmt", "Gestion de l’ordinateur", "Disques, services et journaux réunis", "compmgmt.msc"),
        Open("taskschd", "Planificateur de tâches", "Tâches automatiques", "taskschd.msc"),
        Open("wf", "Pare-feu avancé", "Règles entrantes et sortantes", "wf.msc", "firewall"),
        Open("certmgr", "Certificats de l’utilisateur", "Magasins et autorités", "certmgr.msc"),
        Open("resmon", "Moniteur de ressources", "Qui utilise le disque, le réseau, la mémoire", "resmon.exe"),
        Open("msinfo32", "Résumé du système", "Carte mère, BIOS et pilotes", "msinfo32.exe"),
        Open("msconfig", "Configuration du système", "Démarrage et mode sans échec", "msconfig.exe"),
        Open("variables", "Variables d’environnement", "Path et les autres, dans l’onglet Avancé", "SystemPropertiesAdvanced.exe", "path"),
        Open("fonctionnalites", "Fonctionnalités de Windows", "Hyper-V, WSL, SMB 1, .NET 3.5", "OptionalFeatures.exe", "activer hyper-v", "hyper-v", "wsl"),
        Open("gpedit", "Stratégie de groupe locale", "Règles de Windows sur ce PC", "gpedit.msc"),
        Open("secpol", "Stratégie de sécurité locale", "Mots de passe, audit et droits", "secpol.msc"),
        Open("lusrmgr", "Utilisateurs et groupes locaux", "Comptes locaux et leurs groupes", "lusrmgr.msc"),

        Open("dl", "Téléchargements", "Ton dossier", "shell:Downloads", "downloads"),
        Open("docs", "Documents", "Ton dossier", "shell:Personal"),
        Open("bureau", "Bureau", "Le dossier, pas l’écran", "shell:Desktop", "desktop"),
        Open("images", "Images", "Ton dossier", "shell:My Pictures", "photos"),
        Open("captures", "Dossier des captures d’écran", "Dans tes images", "shell:Screenshots", "screenshots"),
        Open("corbeille", "Corbeille", "Voir ou récupérer ce qui a été supprimé", "shell:RecycleBinFolder", "poubelle"),
        Open("appdata", "AppData", "Les réglages de tes applis", "shell:AppData"),
        Open("temp", "Fichiers temporaires", "Le dossier Temp de ta session", "%TEMP%\\"),
        Open("autostart", "Dossier de démarrage", "Un raccourci posé ici se lance avec Windows", "shell:Startup"),
        Open("system32", "System32", "Le dossier de Windows, à ne pas modifier", @"%SystemRoot%\System32\"),
        Open("etc", "Dossier du fichier hosts", "À modifier en administrateur", @"%SystemRoot%\System32\drivers\etc\", "hosts"),

        Tool("flushdns", "Vider le cache DNS", "ipconfig /flushdns"),
        Tool("gpupdate", "Appliquer les stratégies de groupe", "gpupdate /force"),
        Tool("sfc", "Réparer les fichiers de Windows", "sfc /scannow", admin: true),
        Tool("dism", "Réparer l’image de Windows", "DISM /Online /Cleanup-Image /RestoreHealth", admin: true),
        Tool("chkdsk", "Vérifier le disque, sans rien modifier", "chkdsk", admin: true),
        Tool("upgrade", "Applis à mettre à jour", "winget upgrade", aliases: "mise a jour des applis"),

        Edit("scenarios", "Modifier les scénarios", "Ce que lancent tes planètes", OwnFile.Scenarios),
        Edit("reglages", "Modifier les réglages du lanceur", "Raccourci, jeux, recherche web, fichiers", OwnFile.Settings),
        Edit("notes", "Mes notes", "Les lignes ajoutées avec « note … »", OwnFile.Notes),
        Open("version", "Versions du lanceur", "La page GitHub où télécharger la dernière", "https://github.com/Minuitrx/Black-orbital-explorer/releases", "mise a jour du lanceur", "telecharger le lanceur"),
        Edit("journal", "Journal du lanceur", "Actions, mesures et erreurs", OwnFile.Journal)
    ]);

    /// <summary>Retire les outils absents de ce Windows : l'édition Famille n'a pas les consoles de stratégie.</summary>
    private static List<(LauncherCommand, CommandAction)> Present((LauncherCommand, CommandAction)[] all)
    {
        if (!OperatingSystem.IsWindows()) return [.. all];
        string[] folders = [Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows)];
        return all.Where(c => c.Item2 is not CommandAction.Open open || open.Target.Contains(':') || open.Target.StartsWith('%') || folders.Any(f => File.Exists(Path.Combine(f, open.Target)))).ToList();
    }

    private static (LauncherCommand, CommandAction) Power(string key, string name, string description, PowerAction action, params string[] aliases) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description) { Aliases = aliases }, new CommandAction.Power(action));

    private static (LauncherCommand, CommandAction) Edit(string key, string name, string description, OwnFile file) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Edit(file));

    /// <summary>Un outil se trouve aussi par le nom de son fichier : « eventvwr », « ncpa », « devmgmt ».</summary>
    private static (LauncherCommand, CommandAction) Open(string key, string name, string description, string target, params string[] aliases)
    {
        if (System.IO.Path.GetExtension(target) is ".exe" or ".msc" or ".cpl") aliases = [.. aliases, System.IO.Path.GetFileNameWithoutExtension(target)];
        return (new(LauncherCommand.SystemPrefix + key, key, name, description) { Aliases = aliases }, new CommandAction.Open(target));
    }

    /// <summary>Une commande toute prête, lancée dans un terminal qui reste ouvert.</summary>
    private static (LauncherCommand, CommandAction) Tool(string key, string name, string line, bool admin = false, params string[] aliases) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, admin ? $"{line} · Ctrl + Maj + Entrée, en administrateur" : line) { Verb = "Exécuter", Aliases = aliases }, new CommandAction.Terminal(line));
}
