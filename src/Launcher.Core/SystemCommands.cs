namespace BlackOrbital.Core;

public enum PowerAction { Lock, Sleep, SignOut, Restart, ShutDown }

/// <summary>Fichiers du lanceur que l'utilisateur peut modifier ou lire.</summary>
public enum OwnFile { Scenarios, Settings, Journal }

/// <summary>Actions de Windows et outils d'administration, trouvés par la recherche.</summary>
public static class SystemCommands
{
    public static readonly IReadOnlyList<(LauncherCommand Command, CommandAction Action)> All =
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
        Open("infos", "Informations système", "Nom du PC, version de Windows", "ms-settings:about"),

        Open("taches", "Gestionnaire des tâches", "Processus et performances", "taskmgr.exe"),
        Open("services", "Services", "Console d’administration", "services.msc"),
        Open("evenements", "Observateur d’événements", "Journaux de Windows", "eventvwr.msc"),
        Open("periph", "Gestionnaire de périphériques", "Pilotes et matériel", "devmgmt.msc"),
        Open("disques", "Gestion des disques", "Partitions et volumes", "diskmgmt.msc"),
        Open("cartes", "Connexions réseau", "Cartes et adresses IP", "ncpa.cpl"),
        Open("regedit", "Éditeur du Registre", "À manier avec prudence", "regedit.exe"),

        Edit("scenarios", "Modifier les scénarios", "Ce que lancent tes planètes", OwnFile.Scenarios),
        Edit("reglages", "Modifier les réglages du lanceur", "Raccourci, jeux, recherche web, fichiers", OwnFile.Settings),
        Edit("journal", "Journal du lanceur", "Actions, mesures et erreurs", OwnFile.Journal)
    ];

    private static (LauncherCommand, CommandAction) Power(string key, string name, string description, PowerAction action) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Power(action));

    private static (LauncherCommand, CommandAction) Edit(string key, string name, string description, OwnFile file) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Edit(file));

    private static (LauncherCommand, CommandAction) Open(string key, string name, string description, string target) =>
        (new(LauncherCommand.SystemPrefix + key, key, name, description), new CommandAction.Open(target));
}
