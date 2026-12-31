using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>
/// Un petit glossaire d'administration : « vlan », « c'est quoi le dhcp ». Écrit ici à la main, donc disponible sans réseau. Il ne répond qu'aux mots de
/// sa liste : le reste part en recherche web.
/// </summary>
public static partial class Glossary
{
    /// <param name="Names">Façons de l'écrire, séparées par « | ». La première s'affiche.</param>
    private sealed record Term(string Names, string Short, string Text);

    private static readonly Term[] s_terms =
    [
        // Réseau
        new("VLAN|802.1q|dot1q", "Réseau local virtuel", "Découpe un switch en plusieurs réseaux séparés. Chaque trame porte un numéro de 1 à 4094 (norme 802.1Q). Pour passer d’un VLAN à l’autre, il faut un routeur ou un switch de niveau 3."),
        new("Trunk|port trunk|mode trunk", "Lien qui transporte plusieurs VLAN", "Port de switch qui laisse passer plusieurs VLAN en marquant chaque trame de son numéro. Il relie deux switches, ou un switch et un routeur. Un port « access » n’appartient qu’à un seul VLAN."),
        new("DHCP|serveur dhcp", "Distribue les adresses IP", "Donne à chaque machine une adresse, un masque, une passerelle et des DNS, pour une durée appelée bail. L’échange se fait en quatre temps : Discover, Offer, Request, Acknowledge. Ports UDP 67 et 68."),
        new("Relais DHCP|dhcp relay|ip helper", "DHCP à travers un routeur", "Les demandes DHCP sont des diffusions : elles ne passent pas un routeur. Le relais les transmet au serveur d’un autre réseau. Sur Cisco : ip helper-address."),
        new("DNS|serveur dns", "Traduit les noms en adresses", "Donne l’adresse IP d’un nom comme srv01.lab.local. Port 53, en UDP surtout. Enregistrements courants : A (IPv4), AAAA (IPv6), CNAME (alias), MX (messagerie), PTR (l’inverse), SRV (services, indispensable à Active Directory), TXT."),
        new("Enregistrement SRV|srv record", "Trouve un service dans le DNS", "Dit quelle machine rend un service, et sur quel port. C’est ainsi qu’un poste trouve son contrôleur de domaine : _ldap._tcp.dc._msdcs suivi du domaine."),
        new("NAT", "Partage une adresse publique", "Remplace l’adresse privée d’une machine par celle du routeur pour sortir sur Internet. Le PAT, la forme la plus courante, distingue les machines par leur numéro de port."),
        new("ARP|table arp", "Trouve l’adresse MAC d’une IP", "Demande à tout le réseau local « qui a cette adresse IP ? » et note la réponse. arp -a montre la table. IPv6 utilise NDP à la place."),
        new("Adresse APIPA|apipa|169.254", "Adresse de secours en 169.254", "Windows s’en donne une quand aucun serveur DHCP n’a répondu. La machine ne joint alors que ses voisines. Vérifie le câble, le VLAN et le serveur DHCP."),
        new("Adresse privée|ip privee|adresse ip privee|rfc 1918|rfc1918", "Adresse qui ne sort pas sur Internet", "Trois plages sont réservées aux réseaux internes : 10.0.0.0/8, 172.16.0.0/12 et 192.168.0.0/16. Un routeur les remplace par son adresse publique pour sortir (NAT). 100.64.0.0/10 sert aux opérateurs."),
        new("Passerelle|gateway|passerelle par defaut", "La sortie du réseau", "Le routeur à qui une machine envoie tout ce qui n’est pas dans son propre réseau. Elle doit être dans le même sous-réseau que la machine."),
        new("STP|spanning tree|rstp", "Évite les boucles entre switches", "Bloque les liens en trop pour qu’il ne reste qu’un chemin, et les rouvre en cas de panne. Sans lui, une boucle fait tourner les diffusions sans fin et arrête le réseau. RSTP est la version rapide."),
        new("LACP|agregation de liens|etherchannel", "Plusieurs câbles en un seul lien", "Réunit plusieurs ports pour additionner leur débit et supporter la panne d’un câble. Une seule connexion ne dépasse pas le débit d’un câble."),
        new("OSPF", "Routage dynamique interne", "Les routeurs échangent l’état de leurs liens et calculent le chemin le moins coûteux. Convient aux réseaux d’entreprise. Protocole IP 89."),
        new("BGP", "Routage entre opérateurs", "Relie les grands réseaux qui forment Internet, chacun désigné par un numéro d’AS. Port TCP 179."),
        new("VRRP|hsrp", "Une passerelle qui survit à une panne", "Deux routeurs partagent une même adresse virtuelle. Si le premier tombe, l’autre la reprend, sans rien changer sur les postes. HSRP est la version de Cisco."),
        new("ACL|liste de controle d'acces", "Liste d’autorisations", "Sur un routeur, règles lues de haut en bas qui laissent passer ou bloquent. La première qui correspond gagne, et tout le reste est refusé. Sous Windows, liste des droits d’un fichier ou d’un objet."),
        new("QoS|qualite de service", "Priorité à certains flux", "Fait passer la voix ou la visio avant les gros téléchargements quand le lien est plein. Elle ne crée pas de débit."),
        new("MTU", "Taille maximale d’un paquet", "1500 octets en Ethernet, moins dans un VPN. Une MTU trop grande donne des sites qui s’ouvrent à moitié. Test sous Windows : ping -f -l 1472 suivi d’une adresse."),
        new("VPN", "Tunnel chiffré", "Relie un poste ou un site à un réseau à travers Internet. Les plus courants : IPsec, SSL/TLS, WireGuard, OpenVPN."),
        new("IPsec", "Chiffre au niveau IP", "Sert surtout aux VPN entre sites. IKE négocie les clés sur UDP 500, puis 4500 derrière un NAT. ESP (protocole IP 50) transporte les données chiffrées."),
        new("DMZ", "Zone entre Internet et le réseau interne", "Réseau à part pour les serveurs visibles d’Internet. S’ils sont piratés, un pare-feu les sépare encore du réseau interne."),
        new("Proxy", "Intermédiaire vers le web", "Sort sur Internet à la place des postes : il filtre, journalise et garde des pages en cache. Le proxy inverse fait le contraire : il reçoit les visiteurs à la place des serveurs web."),
        new("PoE|power over ethernet", "Alimente par le câble réseau", "Le switch donne le courant à une borne Wi-Fi, un téléphone ou une caméra. Au switch : 802.3af 15 W, 802.3at 30 W, 802.3bt jusqu’à 90 W par port."),
        new("SNMP", "Surveille les équipements", "Lit l’état des switches, imprimantes et serveurs. Port UDP 161, et 162 pour les alertes (traps). Prends la version 3 : les versions 1 et 2c envoient leur mot de passe en clair."),
        new("Syslog", "Centralise les journaux", "Envoie les messages des équipements et des Linux à un serveur. Port UDP 514. La gravité va de 0 (urgence) à 7 (débogage)."),
        new("NTP", "Met les machines à l’heure", "Port UDP 123. Dans un domaine, tout le monde suit l’émulateur PDC. Plus de 5 minutes d’écart empêchent Kerberos d’ouvrir une session."),
        new("TCP", "Transport avec accusé de réception", "Ouvre une connexion en trois temps (SYN, SYN-ACK, ACK), renvoie ce qui s’est perdu et remet dans l’ordre. Plus sûr, un peu plus lent qu’UDP."),
        new("UDP", "Transport sans accusé de réception", "Envoie sans connexion ni vérification. Rapide : DNS, DHCP, voix, jeux."),
        new("ICMP", "Messages de contrôle du réseau", "Utilisé par ping et tracert. Pas de port. Un pare-feu qui le bloque fait croire qu’une machine est éteinte."),
        new("RADIUS|802.1x", "Authentifie l’accès au réseau", "Une borne Wi-Fi, un switch ou un VPN demande au serveur si ce compte a le droit d’entrer. Ports UDP 1812 et 1813. Sous Windows Server, c’est le rôle NPS. 802.1X est la norme côté port ou Wi-Fi."),
        new("SSID", "Nom d’un réseau Wi-Fi", "Le nom que voient les appareils. Une borne peut en diffuser plusieurs, chacun relié à son VLAN."),
        new("WPA3|wpa2|wpa", "Sécurité du Wi-Fi", "WPA2 chiffre en AES. WPA3 résiste mieux aux mots de passe devinés hors ligne. En mode Entreprise, chacun entre avec son compte, grâce à RADIUS. WEP et TKIP sont cassés."),

        // Windows et Active Directory
        new("Active Directory|ad|ad ds|annuaire", "Annuaire des comptes et des machines", "Centralise utilisateurs, ordinateurs, groupes et règles d’un domaine Windows. Il s’appuie sur LDAP pour chercher, Kerberos pour authentifier et DNS pour se trouver."),
        new("Contrôleur de domaine|dc|controleur de domaine", "Serveur qui porte Active Directory", "Vérifie les mots de passe et applique les règles du domaine. Il en faut au moins deux : si le seul tombe, plus personne ne se connecte."),
        new("Forêt|foret|foret active directory", "L’ensemble le plus large d’Active Directory", "Contient un ou plusieurs domaines qui partagent le même schéma et se font confiance. C’est la vraie frontière de sécurité, pas le domaine."),
        new("OU|unite d'organisation|unité organisationnelle", "Dossier d’Active Directory", "Range les comptes et les machines. On y lie des GPO et on y délègue des droits. Un groupe donne des droits, une OU non."),
        new("GPO|strategie de groupe|strategies de groupe", "Réglages imposés aux postes", "Appliqués dans l’ordre : local, site, domaine, OU. Le dernier gagne, sauf « Appliqué » (Enforced). gpupdate /force les applique, gpresult /r montre celles qui sont reçues."),
        new("LDAP|ldaps", "Interroge un annuaire", "Protocole de recherche dans Active Directory ou OpenLDAP. Port 389, ou 636 chiffré (LDAPS). Exemple de nom : CN=Paul,OU=Support,DC=lab,DC=local."),
        new("Kerberos|tgt", "Authentifie par tickets", "Le contrôleur de domaine donne un ticket général (TGT), puis un ticket par service. Le mot de passe ne circule pas. Port 88. klist montre les tickets, et l’heure doit être juste à 5 minutes près."),
        new("NTLM", "Ancienne authentification de Windows", "Prend le relais quand Kerberos est impossible, par exemple par adresse IP. Plus faible : il se relaie et se casse. Microsoft le retire peu à peu."),
        new("SYSVOL", "Dossier partagé des contrôleurs de domaine", "Contient les fichiers des GPO et les scripts d’ouverture de session. Il se réplique entre contrôleurs par DFSR."),
        new("AGDLP", "Méthode pour donner des droits", "Comptes dans des groupes Globaux, eux-mêmes dans des groupes de Domaine Local, à qui on donne les Permissions. On change ensuite les membres sans toucher aux dossiers."),
        new("Droits NTFS|ntfs|permissions ntfs", "Droits sur les fichiers", "S’appliquent en local comme par le réseau. Avec les droits de partage, le plus restrictif des deux gagne. À niveau égal, un refus passe avant une autorisation. icacls les affiche."),
        new("SMB|cifs", "Partage de fichiers Windows", "Derrière \\\\serveur\\partage. Port TCP 445. SMB 1 doit rester désactivé : WannaCry passait par lui."),
        new("DFS", "Partages sous un seul chemin", "Un chemin comme \\\\lab.local\\commun cache le vrai serveur. DFS-R copie en plus les fichiers entre serveurs."),
        new("WSUS", "Mises à jour gérées en interne", "Télécharge les mises à jour une fois, puis les distribue aux postes après validation. Ports 8530, et 8531 chiffré."),
        new("Intune|mdm", "Gère les appareils depuis le cloud", "Règles, applis et effacement à distance des PC et des téléphones, sans domaine local. C’est l’outil de Microsoft. MDM est le nom général."),
        new("Entra ID|entra|azure ad", "Annuaire dans le cloud de Microsoft", "Nouveau nom d’Azure AD. Il gère les comptes Microsoft 365. Ni OU ni GPO. Entra Connect le relie à un Active Directory local."),
        new("LAPS", "Mot de passe administrateur unique par poste", "Change le mot de passe de l’administrateur local de chaque machine et le range dans l’annuaire. Un poste piraté n’ouvre plus les autres."),
        new("UAC|controle de compte utilisateur", "Demande avant d’agir en administrateur", "Même un administrateur travaille avec des droits ordinaires, et l’écran sombre demande avant de les élever."),
        new("BitLocker", "Chiffre le disque de Windows", "Protège les données d’un PC volé. La clé est dans la puce TPM. Garde la clé de récupération de 48 chiffres : elle est demandée après un changement de carte mère ou de BIOS. État : manage-bde -status."),
        new("TPM", "Puce qui garde des clés", "Garde les clés de BitLocker et de Windows Hello. La version 2.0 est demandée par Windows 11. tpm.msc montre la sienne."),
        new("Sysprep", "Prépare une image de Windows", "Retire ce qui est propre au PC, dont son SID, avant de copier son disque sur d’autres : sysprep /generalize /oobe /shutdown."),
        new("Hyper-V", "Machines virtuelles de Microsoft", "Intégré à Windows Pro et à Windows Server. Hyperviseur de type 1 : il tourne directement sur le matériel, sous Windows."),
        new("RDP|bureau a distance", "Bureau à distance", "Port 3389. Ne l’ouvre jamais directement sur Internet : passe par un VPN ou une passerelle. Tape « rdp » suivi d’une machine pour t’y connecter."),
        new("WinRM|psremoting", "PowerShell à distance", "Ports 5985, et 5986 chiffré. Enable-PSRemoting l’active, Enter-PSSession ouvre une session."),

        // Serveurs, stockage et sauvegarde
        new("RAID", "Plusieurs disques en un seul", "0 : rapide, aucune panne permise. 1 : miroir. 5 : une panne, 3 disques au moins. 6 : deux pannes, 4 au moins. 10 : miroirs réunis. Ce n’est pas une sauvegarde. Essaie « raid 5 4x4 to »."),
        new("NAS", "Serveur de fichiers en boîtier", "Partage des dossiers sur le réseau en SMB ou NFS. Un SAN, lui, donne des disques bruts."),
        new("SAN", "Réseau de stockage", "Donne aux serveurs des disques distants vus comme des disques locaux, par iSCSI ou fibre. Un NAS, lui, partage des fichiers."),
        new("iSCSI", "Un disque à travers le réseau", "Transporte les commandes d’un disque sur IP. Port TCP 3260. L’initiateur est le serveur, la cible (target) est la baie. Un LUN est un disque proposé."),
        new("LVM", "Volumes souples sous Linux", "Disques (PV) réunis en groupe (VG), découpé en volumes (LV) qu’on agrandit sans éteindre : lvextend -r."),
        new("Règle 3-2-1|3-2-1|321|sauvegarde 3-2-1", "Règle de sauvegarde", "3 copies des données, sur 2 supports différents, dont 1 hors du site. On ajoute souvent une copie hors ligne contre les rançongiciels, et zéro erreur à la restauration."),
        new("Sauvegarde incrémentale|incrementale|sauvegarde incrementale", "Ce qui a changé depuis la veille", "Ne copie que ce qui a changé depuis la dernière sauvegarde, quelle qu’elle soit. Rapide et légère. Pour restaurer, il faut la complète et toutes les incrémentales suivantes."),
        new("Sauvegarde différentielle|differentielle|sauvegarde differentielle", "Ce qui a changé depuis la complète", "Grossit chaque jour. Pour restaurer, la complète et la dernière différentielle suffisent."),
        new("RPO", "Perte de données acceptée", "Le temps maximal entre deux sauvegardes : avec un RPO de 4 h, on peut perdre 4 h de travail. Le RTO est la durée acceptée pour repartir."),
        new("RTO", "Durée d’arrêt acceptée", "Le temps maximal pour remettre le service en marche. Le RPO est la quantité de données qu’on accepte de perdre."),
        new("PRA|plan de reprise d'activite", "Repartir après un sinistre", "Décrit comment relancer l’informatique après un arrêt complet. Le PCA, lui, évite l’arrêt."),
        new("PCA|plan de continuite d'activite", "Continuer malgré un sinistre", "Garde les services essentiels debout pendant l’incident. Le PRA, lui, organise la reprise après l’arrêt."),
        new("Hyperviseur", "Fait tourner des machines virtuelles", "Type 1, directement sur le matériel : ESXi, Proxmox, Hyper-V. Type 2, dans un système : VirtualBox, VMware Workstation."),
        new("Snapshot|instantane", "Photo d’une machine virtuelle", "Permet de revenir en arrière avant une mise à jour. Ce n’est pas une sauvegarde : il dépend du disque d’origine et grossit. Supprime-le vite."),
        new("Conteneur", "Appli isolée, sans système complet", "Partage le noyau de la machine : démarre en une seconde et pèse peu. Une machine virtuelle, elle, a son propre système. Docker est l’outil le plus connu."),
        new("Docker", "Lance des conteneurs", "Une image décrit l’appli, un conteneur la fait tourner. docker ps les liste, docker compose up -d démarre ceux d’un fichier compose.yaml. Un volume garde les données."),
        new("VMDK|vhdx|qcow2", "Disque d’une machine virtuelle", "Un fichier qui contient tout son disque. VMDK chez VMware, VHDX chez Hyper-V, QCOW2 chez Proxmox et KVM."),

        // Sécurité et services
        new("MFA|2fa|double authentification", "Deux preuves pour entrer", "Mot de passe plus téléphone, clé ou empreinte. Arrête presque toutes les attaques par mot de passe volé. L’appli ou la clé valent mieux que le SMS."),
        new("Phishing|hameconnage", "Faux message qui vole un accès", "Regarde l’adresse exacte de l’expéditeur et du lien. En cas de clic : change le mot de passe, coupe les sessions, préviens le support. Signalement : signal-spam.fr."),
        new("Ransomware|rancongiciel", "Chiffre les fichiers contre rançon", "Débranche le réseau sans éteindre le PC, préviens, garde les traces. On repart d’une sauvegarde hors ligne. Aide : cybermalveillance.gouv.fr."),
        new("EDR", "Surveille le comportement des postes", "Voit une attaque à ce qu’elle fait, pas seulement à sa signature, et peut isoler le poste. Va plus loin qu’un antivirus."),
        new("SIEM", "Réunit et croise les journaux", "Rapproche les événements de toutes les machines pour repérer une attaque. Exemples : Wazuh, Splunk, Microsoft Sentinel."),
        new("SOC", "Équipe qui surveille la sécurité", "Analyse les alertes, souvent jour et nuit, et réagit aux incidents."),
        new("CVE", "Numéro d’une faille connue", "Comme CVE-2021-44228. La note CVSS va de 0 à 10 : au-dessus de 9, la faille est critique."),
        new("TLS|ssl", "Chiffre une connexion", "Le « s » de https. TLS 1.2 et 1.3 sont sûrs, SSL et les versions 1.0 et 1.1 sont à couper."),
        new("Certificat|x509|certificat ssl", "Preuve d’identité d’un serveur", "Lie une clé publique à un nom, signé par une autorité. Erreurs courantes : date dépassée, nom différent, autorité inconnue, chaîne incomplète. certmgr montre ceux du PC."),
        new("SPF", "Serveurs autorisés à envoyer tes e-mails", "Enregistrement TXT du domaine, comme v=spf1 include:… -all. Va avec DKIM, qui signe, et DMARC, qui dit quoi faire en cas d’échec."),
        new("DKIM", "Signe les e-mails", "Le serveur signe chaque message, et la clé publique est dans le DNS. Prouve qu’il vient du domaine et n’a pas changé."),
        new("DMARC", "Que faire d’un e-mail suspect", "Dit quoi faire si SPF et DKIM échouent : none, quarantine ou reject. Enregistrement TXT de _dmarc suivi du domaine."),
        new("SMTP", "Envoie les e-mails", "Port 25 entre serveurs, 587 ou 465 depuis un logiciel de messagerie. La réception passe par IMAP ou POP3."),
        new("IMAP|pop3", "Lit les e-mails", "IMAP (993) laisse les messages sur le serveur, visibles partout. POP3 (995) les télécharge."),
        new("SSH", "Terminal distant chiffré", "Port 22. Une clé vaut mieux qu’un mot de passe. SFTP et SCP copient des fichiers par le même chemin."),
        new("API", "Porte d’entrée pour les programmes", "Permet à un logiciel d’en interroger un autre, souvent en HTTPS avec des réponses en JSON."),

        // Support et poste de travail
        new("ITIL", "Bonnes pratiques du support", "Un incident se rétablit vite, un problème cherche la cause, un changement se prépare et se valide. Une demande n’est pas un incident."),
        new("SLA", "Engagement de service", "Délais promis : prise en charge, rétablissement, disponibilité. 99,9 % font près de 8 h 46 d’arrêt par an."),
        new("CMDB", "Inventaire relié du parc", "Matériels, logiciels, services, et leurs liens. GLPI en est un exemple. Sert à savoir ce qu’une panne touche."),
        new("GLPI", "Tickets et inventaire du parc", "Logiciel libre français : incidents, demandes, matériel, contrats. Son agent remonte l’inventaire des postes."),
        new("UEFI|bios", "Démarre le PC", "A remplacé le BIOS : disques GPT, Secure Boot, démarrage plus rapide. Depuis Windows : shutdown /r /fw /t 0 y entre au redémarrage."),
        new("GPT|mbr", "Découpage d’un disque", "GPT accepte plus de 2 To et 128 partitions, et va avec l’UEFI. MBR est l’ancien format, limité à 2 To et 4 partitions principales."),
        new("PXE", "Démarre par le réseau", "Le PC reçoit une adresse par DHCP puis télécharge de quoi installer Windows, avec WDS ou MDT par exemple."),
        new("SSD NVMe|nvme", "Disque rapide en M.2", "Parle directement au processeur par PCI Express. Bien plus rapide qu’un SSD SATA, limité vers 550 Mo/s. M.2 est la forme, pas la vitesse."),
        new("ECC", "Mémoire qui se corrige", "Répare une erreur d’un bit et en signale deux. Utile dans un serveur."),
        new("DDR5|ddr4", "Génération de mémoire vive", "Les barrettes DDR4 et DDR5 ne s’échangent pas. Active EXPO (AMD) ou XMP (Intel) dans le BIOS pour atteindre la vitesse annoncée.")
    ];

    private static readonly Dictionary<string, PlanetItem> s_byName = s_terms
        .SelectMany(t => t.Names.Split('|').Select(Key).Distinct().Select(name => (Name: name, Item: ToItem(t)))).ToDictionary(p => p.Name, p => p.Item, StringComparer.Ordinal);

    public static int Count => s_terms.Length;

    /// <summary>Toutes les façons d'appeler un terme.</summary>
    public static IEnumerable<string> Names => s_byName.Keys;

    /// <summary>La définition d'un terme de la liste, avec ou sans article. Null si le mot n'y est pas.</summary>
    public static IReadOnlyList<PlanetItem>? For(string query)
    {
        // « différence entre tcp et udp » ou « tcp vs udp » : les deux définitions, l'une sous l'autre.
        if (Pair().Match(Key(query)) is { Success: true } pair && For(pair.Groups["a"].Value) is { } first && For(pair.Groups["b"].Value) is { } second && first[0] != second[0]) return [.. first, .. second];
        if (query.Length is < 2 or > 48) return null;
        var key = Key(query);
        foreach (var start in (ReadOnlySpan<string>)["le ", "la ", "les ", "l'", "un ", "une ", "du ", "des "])
            if (key.StartsWith(start, StringComparison.Ordinal))
            {
                key = key[start.Length..];
                break;
            }
        return s_byName.TryGetValue(key, out var found) || key.EndsWith('s') && s_byName.TryGetValue(key[..^1], out found) ? [found] : null;
    }

    [GeneratedRegex(@"^((quelle est )?(la )?differences? (entre )?)?(?<a>\S.{0,46}?) (vs|ou|et|contre) (?<b>\S.{0,46}?)[ ?!.]*$", RegexOptions.CultureInvariant)]
    private static partial Regex Pair();

    private static string Key(string name) => FuzzyMatcher.Normalize(name);

    // Le texte entier s'affiche sous la ligne, et Entrée le copie.
    private static PlanetItem ToItem(Term term)
    {
        var name = term.Names.Split('|')[0];
        return new($"{name} · {term.Short}", "Entrée copie la définition", "Copier", $"{name} : {term.Text}");
    }
}
