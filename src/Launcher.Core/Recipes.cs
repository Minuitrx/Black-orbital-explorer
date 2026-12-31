using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>
/// Les commandes du métier, Windows, Linux et Cisco, trouvées avec des mots simples : « débloquer un compte ad », « commande partage », « services linux ».
/// Entrée copie la commande, jamais ne la lance : les mots en capitales, comme NOM ou SERVEUR, sont à remplacer d'abord.
/// </summary>
public static class Recipes
{
    /// <param name="Title">Ce que fait la commande. Ses mots servent aussi à la trouver.</param>
    /// <param name="Words">Autres mots pour la trouver.</param>
    /// <param name="Note">À savoir avant de la lancer.</param>
    private sealed record Recipe(string Title, string Words, string Note, string Command);

    private const string Ad = "Module Active Directory", Admin = "En administrateur";

    private static readonly Recipe[] s_windows =
    [
        // Active Directory
        new("Débloquer un compte AD", "deverrouiller utilisateur unlock active directory", Ad, "Unlock-ADAccount NOM"),
        new("Comptes AD verrouillés", "liste bloque utilisateur locked active directory", Ad, "Search-ADAccount -LockedOut | Select-Object Name, SamAccountName, LastLogonDate"),
        new("Réinitialiser un mot de passe AD", "reset changer mdp utilisateur compte active directory", Ad, "Set-ADAccountPassword NOM -Reset -NewPassword (Read-Host -AsSecureString 'Nouveau mot de passe')"),
        new("Imposer un nouveau mot de passe à la prochaine connexion", "forcer changement changer mdp ad ouverture session", Ad, "Set-ADUser NOM -ChangePasswordAtLogon $true"),
        new("Désactiver un compte AD", "bloquer utilisateur active directory depart", Ad, "Disable-ADAccount NOM"),
        new("Réactiver un compte AD", "activer utilisateur active directory", Ad, "Enable-ADAccount NOM"),
        new("Créer un compte AD", "ajouter nouveau nouvel utilisateur active directory", Ad, "New-ADUser -Name 'PRENOM NOM' -SamAccountName NOM -UserPrincipalName NOM@DOMAINE -AccountPassword (Read-Host -AsSecureString 'Mot de passe') -Enabled $true"),
        new("Ajouter à un groupe AD", "mettre membre utilisateur compte active directory", Ad, "Add-ADGroupMember GROUPE -Members NOM"),
        new("Groupes d'un compte AD", "liste utilisateur appartient active directory", Ad, "Get-ADPrincipalGroupMembership NOM | Select-Object Name"),
        new("Membres d'un groupe AD", "liste utilisateur active directory", Ad, "Get-ADGroupMember GROUPE | Select-Object Name, SamAccountName"),
        new("Comptes AD inactifs depuis 90 jours", "liste vieux utilisateur active directory", Ad, "Search-ADAccount -AccountInactive -TimeSpan 90.00:00:00 -UsersOnly | Select-Object Name, LastLogonDate"),
        new("Exporter les comptes AD en CSV", "liste utilisateur excel active directory", Ad, "Get-ADUser -Filter * | Select-Object Name, SamAccountName, Enabled | Export-Csv \"$HOME\\comptes.csv\" -NoTypeInformation -Encoding UTF8 -Delimiter ';'"),
        new("Joindre un domaine", "rejoindre ajouter pc poste ordinateur ad active directory", $"{Admin} · le PC redémarre", "Add-Computer -DomainName DOMAINE -Restart"),
        new("Réparer la relation d'approbation", "confiance domaine poste pc canal securise trust", Admin, "Test-ComputerSecureChannel -Repair -Credential (Get-Credential)"),
        new("Contrôleur de domaine utilisé", "trouver dc quel ad active directory", "Sur un poste du domaine", "nltest /dsgetdc:DOMAINE"),
        new("État de la réplication AD", "verifier replication controleur domaine active directory", "Sur un contrôleur de domaine", "repadmin /replsummary"),
        new("Rapport des stratégies de groupe", "gpo applique gpresult html verifier strategie", "S'ouvre dans le navigateur", "gpresult /h \"$env:TEMP\\gpo.html\" /f; Start-Process \"$env:TEMP\\gpo.html\""),

        // Réseau
        new("Mettre une adresse IP fixe", "statique changer configurer ip carte reseau", Admin, "New-NetIPAddress -InterfaceAlias 'Ethernet' -IPAddress 192.168.1.10 -PrefixLength 24 -DefaultGateway 192.168.1.1"),
        new("Changer les serveurs DNS", "configurer mettre modifier carte reseau", Admin, "Set-DnsClientServerAddress -InterfaceAlias 'Ethernet' -ServerAddresses 192.168.1.1"),
        new("Repasser en DHCP", "remettre passer mettre activer automatique ip dns carte reseau", Admin, "Set-NetIPInterface -InterfaceAlias 'Ethernet' -Dhcp Enabled; Set-DnsClientServerAddress -InterfaceAlias 'Ethernet' -ResetServerAddresses"),
        new("Renouveler l'adresse IP", "bail dhcp release renew relancer", "Coupe le réseau un instant", "ipconfig /release; ipconfig /renew"),
        new("Trouver qui utilise un port", "quel processus programme occupe pid tcp", "", "Get-Process -Id (Get-NetTCPConnection -LocalPort 443).OwningProcess"),
        new("Ports à l'écoute", "ouvert liste tcp netstat", "", "Get-NetTCPConnection -State Listen | Sort-Object LocalPort"),
        new("Ouvrir un port du pare-feu", "autoriser regle firewall parefeu entrant", Admin, "New-NetFirewallRule -DisplayName 'NOM' -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow"),
        new("Connecter un lecteur réseau", "monter mapper partage lettre net use", "", "net use Z: \\\\SERVEUR\\PARTAGE /persistent:yes"),
        new("Créer un partage réseau", "partager dossier smb", Admin, "New-SmbShare -Name PARTAGE -Path 'C:\\DOSSIER' -FullAccess 'DOMAINE\\GROUPE'"),
        new("Fichiers ouverts sur un partage", "liste reseau smb qui utilise", $"{Admin}, sur le serveur", "Get-SmbOpenFile | Select-Object ClientUserName, Path"),
        new("Activer le Bureau à distance", "autoriser rdp", Admin, "Set-ItemProperty 'HKLM:\\System\\CurrentControlSet\\Control\\Terminal Server' fDenyTSConnections 0; Enable-NetFirewallRule -Group '@FirewallAPI.dll,-28752'"),
        new("Ouvrir une session PowerShell distante", "connecter serveur winrm distance", "WinRM doit être actif en face", "Enter-PSSession SERVEUR"),
        new("Mot de passe d'un Wi-Fi enregistré", "afficher voir retrouver mdp cle wifi", "Un réseau déjà connu de ce PC", "netsh wlan show profile name=\"NOM\" key=clear"),

        // Poste et serveur
        new("Renommer le PC", "changer nom ordinateur poste serveur", $"{Admin} · le PC redémarre", "Rename-Computer -NewName NOM -Restart"),
        new("Numéro de série du PC", "ordinateur poste serial bios", "", "(Get-CimInstance Win32_BIOS).SerialNumber"),
        new("Dernier démarrage du PC", "date redemarrage uptime ordinateur serveur", "", "(Get-CimInstance Win32_OperatingSystem).LastBootUpTime"),
        new("Redémarrer un service", "relancer arreter windows", Admin, "Restart-Service NOM"),
        new("Dernières erreurs du système", "voir evenement journal windows critique", "", "Get-WinEvent -FilterHashtable @{LogName='System'; Level=1,2} -MaxEvents 20"),
        new("Derniers écrans bleus", "bsod liste journal crash plantage", "", "Get-WinEvent -FilterHashtable @{LogName='System'; ProviderName='Microsoft-Windows-WER-SystemErrorReporting'} -MaxEvents 5 | Format-List TimeCreated, Message"),
        new("Qui est connecté", "session ouverte utilisateur liste serveur", "Absent de Windows Famille", "quser"),
        new("Créer un compte local", "ajouter nouveau utilisateur", Admin, "New-LocalUser NOM -Password (Read-Host -AsSecureString 'Mot de passe')"),
        new("Ajouter un administrateur local", "mettre admin groupe utilisateur compte", Admin, "Add-LocalGroupMember -SID S-1-5-32-544 -Member NOM"),
        new("Réparer les fichiers de Windows", "sfc dism corrompu systeme image", $"{Admin} · plusieurs minutes", "DISM /Online /Cleanup-Image /RestoreHealth; sfc /scannow"),
        new("Clé de récupération BitLocker", "afficher voir retrouver disque chiffre", Admin, "(Get-BitLockerVolume C:).KeyProtector"),
        new("Débloquer la file d'impression", "vider imprimante spouleur spooler bloque", $"{Admin} · efface les impressions en attente", "Stop-Service Spooler; Remove-Item \"$env:windir\\System32\\spool\\PRINTERS\\*\" -Force; Start-Service Spooler"),
        new("Empreinte d'un fichier", "hash sha256 verifier iso telechargement", "", "Get-FileHash 'C:\\FICHIER.iso'"),
        new("Taille d'un dossier en Go", "poids place espace", "", "(Get-ChildItem 'C:\\DOSSIER' -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1GB"),
        new("Droits NTFS d'un dossier", "voir permission acl fichier", "", "icacls 'C:\\DOSSIER'"),
        new("Donner des droits NTFS sur un dossier", "ajouter permission acl modification groupe", "Modification, sous-dossiers compris", "icacls 'C:\\DOSSIER' /grant 'DOMAINE\\GROUPE:(OI)(CI)M'"),
        new("Copier un dossier avec robocopy", "sauvegarder fichiers serveur migration", "N'efface rien à l'arrivée", "robocopy 'C:\\SOURCE' 'D:\\COPIE' /E /R:2 /W:5"),
        new("Autoriser les scripts PowerShell", "execution policy bloque desactive ps1", "Pour ton compte seulement", "Set-ExecutionPolicy RemoteSigned -Scope CurrentUser")
    ];

    private static readonly Recipe[] s_linux =
    [
        new("Adresses IP sous Linux", "reseau carte interface voir", "", "ip -br a"),
        new("Passerelle et routes sous Linux", "reseau route voir table", "", "ip route"),
        new("Ports à l'écoute sous Linux", "ouvert liste tcp udp ss netstat", "", "sudo ss -tulpn"),
        new("État d'un service Linux", "voir statut status systemctl systemd demarre", "", "systemctl status NOM"),
        new("Redémarrer un service Linux", "relancer systemctl systemd", "", "sudo systemctl restart NOM"),
        new("Lancer un service Linux au démarrage", "activer demarrer enable systemctl systemd", "Et tout de suite", "sudo systemctl enable --now NOM"),
        new("Services Linux en échec", "liste plante erreur failed systemctl systemd", "", "systemctl --failed"),
        new("Journal d'un service Linux", "log logs erreur voir journalctl systemd", "", "sudo journalctl -u NOM --since '1 hour ago'"),
        new("Journal Linux en direct", "log logs suivre temps reel journalctl", "Ctrl + C pour arrêter", "sudo journalctl -f"),
        new("Espace disque sous Linux", "place libre reste df", "", "df -h"),
        new("Ce qui remplit un disque Linux", "taille dossier poids place espace du", "", "sudo du -xh --max-depth=1 / | sort -h"),
        new("Gros fichiers sous Linux", "trouver taille lourd find go", "Plus de 1 Go", "sudo find / -xdev -type f -size +1G -exec ls -lh {} +"),
        new("Chercher un texte dans des fichiers Linux", "trouver mot dossier grep", "", "grep -rn 'TEXTE' DOSSIER"),
        new("Mettre à jour Debian ou Ubuntu", "linux mise maj apt paquet update upgrade", "", "sudo apt update && sudo apt upgrade"),
        new("Version de Linux", "distribution debian ubuntu quelle", "", "cat /etc/os-release"),
        new("Créer un utilisateur Linux", "ajouter nouveau compte adduser", "Debian et Ubuntu", "sudo adduser NOM"),
        new("Donner sudo à un utilisateur Linux", "administrateur admin root droit ajouter groupe", "À la prochaine connexion", "sudo usermod -aG sudo NOM"),
        new("Changer le propriétaire d'un dossier Linux", "droit permission chown fichier", "Sous-dossiers compris", "sudo chown -R NOM:GROUPE DOSSIER"),
        new("Ouvrir un port du pare-feu Linux", "autoriser regle firewall parefeu ufw", "ufw", "sudo ufw allow 443/tcp"),
        new("Créer une clé SSH", "linux generer cle publique keygen", "", "ssh-keygen -t ed25519"),
        new("Installer une clé SSH sur un serveur", "linux copier cle envoyer deposer", "", "ssh-copy-id NOM@SERVEUR"),
        new("Copier un fichier par SSH", "linux envoyer transferer scp serveur", "", "scp FICHIER NOM@SERVEUR:/DOSSIER/"),
        new("Monter un partage Windows sous Linux", "smb cifs reseau connecter", "Paquet cifs-utils", "sudo mount -t cifs //SERVEUR/PARTAGE /mnt -o username=NOM"),
        new("Créer une archive tar.gz", "linux compresser zipper dossier", "", "tar -czf ARCHIVE.tar.gz DOSSIER"),
        new("Extraire une archive tar.gz", "linux decompresser ouvrir dezipper", "", "tar -xzf ARCHIVE.tar.gz"),
        new("Tâches planifiées sous Linux", "cron crontab programmer automatique", "« cron */5 * * * * » ici lit une ligne", "crontab -e")
    ];

    private static readonly Recipe[] s_cisco =
    [
        new("État des ports Cisco", "interface switch routeur ip voir brief", "", "show ip interface brief"),
        new("Liste des VLAN Cisco", "voir switch port", "", "show vlan brief"),
        new("Trunks Cisco", "voir switch port vlan liste", "", "show interfaces trunk"),
        new("Table MAC d'un switch Cisco", "adresse trouver port machine", "", "show mac address-table"),
        new("Voisins d'un switch Cisco", "cdp equipement branche routeur", "", "show cdp neighbors detail"),
        new("Table de routage Cisco", "route routeur voir", "", "show ip route"),
        new("Baux DHCP d'un routeur Cisco", "bail voir liste adresse", "", "show ip dhcp binding"),
        new("Voir la configuration Cisco", "config switch routeur running afficher", "", "show running-config"),
        new("Enregistrer la configuration Cisco", "config switch routeur sauvegarder write startup", "Sinon elle est perdue au redémarrage", "copy running-config startup-config"),
        new("Créer un VLAN Cisco", "ajouter switch nouveau", "", "configure terminal\nvlan 10\nname NOM\nend"),
        new("Mettre un port Cisco dans un VLAN", "access switch interface configurer", "", "configure terminal\ninterface gigabitEthernet 0/1\nswitchport mode access\nswitchport access vlan 10\nend"),
        new("Mettre un port Cisco en trunk", "switch interface vlan configurer", "", "configure terminal\ninterface gigabitEthernet 0/1\nswitchport mode trunk\nswitchport trunk allowed vlan 10,20\nend"),
        new("Donner une adresse IP à une interface Cisco", "routeur configurer mettre port", "", "configure terminal\ninterface gigabitEthernet 0/0\nip address 192.168.1.1 255.255.255.0\nno shutdown\nend"),
        new("Route par défaut Cisco", "routeur statique ajouter passerelle", "", "configure terminal\nip route 0.0.0.0 0.0.0.0 192.168.1.254\nend"),
        new("Ports Cisco coupés par sécurité", "err disabled errdisable switch bloque", "Un shutdown puis un no shutdown les relance", "show interfaces status err-disabled")
    ];

    // Mots qui ne disent pas quelle commande.
    private static readonly HashSet<string> s_small =
        ["un", "une", "le", "la", "les", "l", "d", "de", "du", "des", "mon", "ma", "mes", "sur", "dans", "a", "au", "aux", "en", "je", "pour", "faire", "fait", "on", "est", "avec", "qui", "et", "par"];

    private static readonly (Recipe Recipe, HashSet<string> Words)[] s_known = [.. s_windows.Concat(s_linux).Concat(s_cisco).Select(r => (r, Split($"{r.Title} {r.Words}").Select(Stem).ToHashSet()))];

    /// <summary>Les commandes PowerShell, pour les vérifier.</summary>
    public static IEnumerable<string> Commands => s_windows.Select(r => r.Command);

    /// <summary>Les commandes Linux, pour les vérifier.</summary>
    public static IEnumerable<string> LinuxCommands => s_linux.Select(r => r.Command);

    /// <summary>
    /// Les commandes qui répondent à tous les mots. « commande … » et « comment … » acceptent un seul mot, même commencé. Sans eux, il faut au moins
    /// deux mots entiers. Null si aucune ne convient.
    /// </summary>
    public static IReadOnlyList<PlanetItem>? For(string query)
    {
        if (query.Length is < 4 or > 80) return null;
        var words = Split(query);
        var asked = words is ["commande" or "commandes" or "comment" or "powershell", _, ..];
        if (asked) words = words[1..];
        if (asked && words is ["powershell", _, ..]) words = words[1..];
        // « qui utilise le port 8080 » : le numéro ne sert pas à trouver la commande, il prend sa place dedans.
        var port = words.FirstOrDefault(w => ushort.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0);
        words = [.. words.Where(w => !s_small.Contains(w) && w != port)];
        if (words.Length < (asked ? 1 : 2)) return null;
        var stems = words.Select(Stem).ToArray();
        // Le titre qui reprend le plus de mots de la demande passe devant.
        var found = s_known.Where(k => stems.All(s => k.Words.Contains(s) || asked && s.Length > 1 && k.Words.Any(w => w.StartsWith(s, StringComparison.Ordinal))))
            .OrderByDescending(k => Split(k.Recipe.Title).Select(Stem).Count(stems.Contains)).Select(k => ToItem(k.Recipe, port)).ToList();
        return found.Count > 0 && (port is null || found.Any(f => f.Value.Contains($"-LocalPort {port}", StringComparison.Ordinal) || f.Value.Contains($"allow {port}/", StringComparison.Ordinal))) ? found : null;
    }

    private static string[] Split(string text) => FuzzyMatcher.Normalize(text).Split([' ', '\'', '’', '-', '?', '.', ',', '/'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>« débloquer », « débloque » et « débloqués » ont le même début : « debloqu ».</summary>
    private static string Stem(string word)
    {
        foreach (var end in (ReadOnlySpan<string>)["ees", "er", "ez", "es", "ee", "e", "s", "r"])
            if (word.Length - end.Length >= 4 && word.EndsWith(end, StringComparison.Ordinal)) return word[..^end.Length];
        return word;
    }

    // La commande s'affiche en entier sous la liste, et Entrée la copie.
    private static PlanetItem ToItem(Recipe recipe, string? port) => new(recipe.Title,
        recipe.Note.Length > 0 ? recipe.Note : s_linux.Contains(recipe) ? "Commande Linux" : s_cisco.Contains(recipe) ? "Commande Cisco" : "Commande PowerShell", "Copier",
        port is null ? recipe.Command : recipe.Command.Replace("-LocalPort 443", $"-LocalPort {port}", StringComparison.Ordinal).Replace("-LocalPort 8080", $"-LocalPort {port}", StringComparison.Ordinal).Replace("allow 443/", $"allow {port}/", StringComparison.Ordinal));
}
