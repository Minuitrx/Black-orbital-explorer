using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Aide-mémoire Windows : événements à chercher dans les journaux, et identifiants de sécurité (SID) connus.</summary>
public static partial class QuickAnswers
{
    private const string Security = "Security", System_ = "System", Application = "Application", PowerShell = "Microsoft-Windows-PowerShell/Operational",
        Sessions = "Microsoft-Windows-TerminalServices-LocalSessionManager/Operational", RemoteDesktop = "Microsoft-Windows-TerminalServices-RemoteConnectionManager/Operational";

    private static readonly (int Id, string Log, string Text)[] s_events =
    [
        (7, System_, "Disque : bloc défectueux"), (11, System_, "Disque : erreur du contrôleur"), (19, System_, "Mise à jour Windows installée"), (20, System_, "Mise à jour Windows échouée"),
        (21, Sessions, "Bureau à distance : session ouverte"), (24, Sessions, "Bureau à distance : session déconnectée"), (25, Sessions, "Bureau à distance : session reprise"),
        (41, System_, "Redémarrage sans arrêt propre : coupure, blocage ou écran bleu"), (51, System_, "Disque : erreur pendant une opération de pagination"),
        (55, System_, "NTFS : système de fichiers abîmé, lancer chkdsk"), (129, System_, "Disque : contrôleur réinitialisé, ne répondait plus"), (153, System_, "Disque : opération relancée"),
        (219, System_, "Un pilote n'a pas pu se charger"), (1000, Application, "Une appli a planté"), (1001, System_, "Écran bleu : code d'arrêt et fichier de vidage"),
        (1002, Application, "Une appli ne répondait plus"), (1014, System_, "DNS : délai de résolution dépassé"), (1026, Application, "Une appli .NET a planté, avec le détail de l'erreur"),
        (1033, Application, "Logiciel installé par Windows Installer"), (1034, Application, "Logiciel désinstallé par Windows Installer"), (1074, System_, "Arrêt ou redémarrage demandé, avec le nom de l'utilisateur ou du programme"),
        (1102, Security, "Journal de sécurité effacé"), (1129, System_, "Stratégie de groupe non appliquée : contrôleur de domaine injoignable"), (1149, RemoteDesktop, "Bureau à distance : connexion réseau acceptée, avec l'adresse d'origine"),
        (4101, System_, "Le pilote d'affichage ne répondait plus et a redémarré"), (4104, PowerShell, "PowerShell : contenu d'un script exécuté"), (4199, System_, "Conflit d'adresse IP"),
        (4624, Security, "Ouverture de session réussie"), (4625, Security, "Échec d'ouverture de session"), (4634, Security, "Session fermée"), (4647, Security, "Déconnexion demandée par l'utilisateur"),
        (4648, Security, "Connexion avec d'autres identifiants, comme runas"), (4663, Security, "Accès à un fichier ou à un objet audité"), (4672, Security, "Session ouverte avec des droits d'administrateur"),
        (4688, Security, "Programme lancé"), (4697, Security, "Service installé"), (4698, Security, "Tâche planifiée créée"), (4699, Security, "Tâche planifiée supprimée"),
        (4702, Security, "Tâche planifiée modifiée"), (4719, Security, "Stratégie d'audit modifiée"), (4720, Security, "Compte créé"), (4722, Security, "Compte activé"),
        (4723, Security, "Changement de mot de passe par l'utilisateur"), (4724, Security, "Mot de passe réinitialisé par un administrateur"), (4725, Security, "Compte désactivé"),
        (4726, Security, "Compte supprimé"), (4728, Security, "Membre ajouté à un groupe global"), (4729, Security, "Membre retiré d'un groupe global"),
        (4732, Security, "Membre ajouté à un groupe local"), (4733, Security, "Membre retiré d'un groupe local"), (4738, Security, "Compte modifié"), (4740, Security, "Compte verrouillé, avec le nom du PC d'origine"),
        (4756, Security, "Membre ajouté à un groupe universel"), (4757, Security, "Membre retiré d'un groupe universel"), (4767, Security, "Compte déverrouillé"),
        (4768, Security, "Kerberos : ticket d'ouverture de session (TGT) demandé"), (4769, Security, "Kerberos : ticket de service demandé"), (4771, Security, "Kerberos : préauthentification échouée, souvent un mauvais mot de passe"),
        (4776, Security, "NTLM : identifiants vérifiés"), (4778, Security, "Session reconnectée"), (4779, Security, "Session déconnectée"), (4800, Security, "Poste verrouillé"), (4801, Security, "Poste déverrouillé"),
        (5136, Security, "Active Directory : objet modifié"), (5140, Security, "Partage réseau ouvert"), (5145, Security, "Droits vérifiés sur un fichier partagé"),
        (5719, System_, "NETLOGON : aucun contrôleur de domaine joignable"), (6005, System_, "Démarrage de Windows : le journal commence"), (6006, System_, "Arrêt normal de Windows : le journal se termine"),
        (6008, System_, "L'arrêt précédent n'était pas prévu"), (6013, System_, "Durée de fonctionnement, en secondes"), (7000, System_, "Un service n'a pas démarré"),
        (7001, System_, "Un service attend un autre service qui n'a pas démarré"), (7009, System_, "Un service a mis trop de temps à répondre au démarrage"), (7023, System_, "Un service s'est arrêté sur une erreur"),
        (7031, System_, "Un service s'est arrêté tout seul, et Windows réagit"), (7034, System_, "Un service s'est arrêté tout seul"), (7036, System_, "Un service a démarré ou s'est arrêté"),
        (7040, System_, "Type de démarrage d'un service modifié"), (7045, System_, "Service installé"), (10016, System_, "DCOM : autorisation refusée, presque toujours sans conséquence")
    ];

    private static readonly (string Sid, string Name)[] s_sids =
    [
        ("S-1-0-0", "Personne"), ("S-1-1-0", "Tout le monde"), ("S-1-2-0", "Local"), ("S-1-3-0", "Créateur propriétaire"), ("S-1-3-1", "Groupe créateur"), ("S-1-5-2", "Réseau"),
        ("S-1-5-3", "Tâche planifiée (batch)"), ("S-1-5-4", "Interactif"), ("S-1-5-6", "Service"), ("S-1-5-7", "Ouverture de session anonyme"), ("S-1-5-9", "Contrôleurs de domaine d'entreprise"),
        ("S-1-5-10", "L'objet lui-même (Self)"), ("S-1-5-11", "Utilisateurs authentifiés"), ("S-1-5-14", "Session interactive à distance"), ("S-1-5-17", "IUSR, compte anonyme d'IIS"),
        ("S-1-5-18", "Système"), ("S-1-5-19", "Service local"), ("S-1-5-20", "Service réseau"), ("S-1-5-32-544", "Administrateurs"), ("S-1-5-32-545", "Utilisateurs"), ("S-1-5-32-546", "Invités"),
        ("S-1-5-32-547", "Utilisateurs avec pouvoir"), ("S-1-5-32-548", "Opérateurs de compte"), ("S-1-5-32-549", "Opérateurs de serveur"), ("S-1-5-32-550", "Opérateurs d'impression"),
        ("S-1-5-32-551", "Opérateurs de sauvegarde"), ("S-1-5-32-555", "Utilisateurs du Bureau à distance"), ("S-1-5-32-556", "Opérateurs de configuration réseau"), ("S-1-5-32-568", "IIS_IUSRS"),
        ("S-1-5-32-573", "Lecteurs des journaux d'événements"), ("S-1-5-32-578", "Administrateurs Hyper-V"), ("S-1-5-32-580", "Utilisateurs de gestion à distance"),
        ("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464", "TrustedInstaller"), ("S-1-15-2-1", "Tous les packages d'application"), ("S-1-16-4096", "Niveau d'intégrité faible"),
        ("S-1-16-8192", "Niveau d'intégrité moyen"), ("S-1-16-12288", "Niveau d'intégrité élevé, un administrateur"), ("S-1-16-16384", "Niveau d'intégrité système")
    ];

    /// <summary>Fin du SID des comptes et groupes créés avec chaque domaine ou chaque PC.</summary>
    private static readonly (int Rid, string Name)[] s_domainIds =
    [
        (500, "Administrateur"), (501, "Invité"), (502, "krbtgt"), (503, "Compte par défaut"), (512, "Admins du domaine"), (513, "Utilisateurs du domaine"), (514, "Invités du domaine"), (515, "Ordinateurs du domaine"),
        (516, "Contrôleurs de domaine"), (517, "Éditeurs de certificats"), (518, "Administrateurs du schéma"), (519, "Administrateurs de l'entreprise"), (520, "Propriétaires créateurs de la stratégie de groupe"),
        (521, "Contrôleurs de domaine en lecture seule"), (525, "Utilisateurs protégés")
    ];

    /// <summary>« event 4625 » donne le sens et la commande qui le cherche. « event verrouillé » retrouve le numéro.</summary>
    private static List<PlanetItem>? Event(string query)
    {
        var match = EventText().Match(query);
        if (!match.Success) return null;
        var wanted = FuzzyMatcher.Normalize(match.Groups["what"].Value);
        if (int.TryParse(wanted, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            var known = s_events.FirstOrDefault(e => e.Id == number);
            if (known.Text is null) return null;
            var command = $"Get-WinEvent -FilterHashtable @{{LogName='{known.Log}'; Id={number}}} -MaxEvents 20 | Format-List TimeCreated, Message";
            return
            [
                new(known.Text, $"Événement {number} · journal {LogName(known.Log)}", Copy, $"Événement {number} : {known.Text}"),
                new("Commande PowerShell", known.Log == Security ? "Les 20 derniers. Demande un terminal administrateur" : "Les 20 derniers", Copy, command)
            ];
        }
        var words = wanted.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var found = s_events.Where(e => words.All(w => FuzzyMatcher.Normalize($"{e.Text} {LogName(e.Log)}").Contains(w, StringComparison.Ordinal)))
            .Select(e => new PlanetItem($"{e.Id} · {e.Text}", $"Journal {LogName(e.Log)}", "Voir", $"event {e.Id}", Use: ItemUse.Try)).ToList();
        return found.Count > 0 ? found : null;

        static string LogName(string log) => log switch { Security => "Sécurité", System_ => "Système", Application => "Application", _ => log.Replace("Microsoft-Windows-", "") };
    }

    /// <summary>Un SID collé, ou « sid administrateurs ».</summary>
    private static List<PlanetItem>? SecurityId(string query)
    {
        var match = SidText().Match(query);
        if (!match.Success) return null;
        if (!match.Groups["sid"].Success)
        {
            var wanted = FuzzyMatcher.Normalize(match.Groups["name"].Value);
            var found = s_sids.Where(s => FuzzyMatcher.Normalize(s.Name).Contains(wanted, StringComparison.Ordinal)).Select(s => Row(s.Sid, s.Name))
                .Concat(s_domainIds.Where(d => FuzzyMatcher.Normalize(d.Name).Contains(wanted, StringComparison.Ordinal)).Select(d => new PlanetItem($"S-1-5-21-…-{d.Rid}", $"{d.Name} · se termine toujours par {d.Rid}", Copy, $"-{d.Rid}")))
                .ToList();
            return found.Count > 0 ? found : null;
        }
        var sid = match.Groups["sid"].Value.ToUpperInvariant();
        if (s_sids.FirstOrDefault(s => s.Sid == sid) is { Name: { } name }) return [Row(name, sid)];
        if (!match.Groups["rid"].Success || !uint.TryParse(match.Groups["rid"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var rid)) return null;
        var account = s_domainIds.FirstOrDefault(d => d.Rid == rid).Name ?? (rid >= 1000 ? $"Compte ou groupe créé ensuite, n° {rid}" : null);
        return account is null ? null
            : [Row(account, "Compte ou groupe d'un domaine ou d'un PC"), Row(sid[..sid.LastIndexOf('-')], "SID du domaine ou du PC"),
                new("Commande PowerShell", "Le nom exact du compte", Copy, $"([Security.Principal.SecurityIdentifier]'{sid}').Translate([Security.Principal.NTAccount]).Value")];
    }

    [GeneratedRegex(@"^(event|eventid|evt|[eé]v[eéè]nements?)\s+(?<what>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EventText();

    [GeneratedRegex(@"^(sid\s+)?(?<sid>S-1-5-21-\d{1,10}-\d{1,10}-\d{1,10}-(?<rid>\d{1,10})|S-1-\d{1,2}(-\d{1,10}){1,14})$|^sid\s+(?<name>\p{L}.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SidText();
}
