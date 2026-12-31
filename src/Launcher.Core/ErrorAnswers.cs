using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Codes d'erreur de Windows et réponses HTTP, traduits en clair.</summary>
public static partial class QuickAnswers
{
    private const uint Win32Result = 0x80070000; // Une erreur Windows ordinaire rangée dans un HRESULT.

    private const int TitleLength = 40; // Ce qui tient à côté du bouton « Copier ».

    /// <summary>Codes que Windows ne sait pas expliquer lui-même : ouverture de session, plantage, Windows Update et DISM.</summary>
    private static readonly Dictionary<uint, string> s_codes = new()
    {
        [0xC0000005] = "Accès à une zone mémoire interdite : le programme a planté",
        [0xC0000017] = "Mémoire insuffisante",
        [0xC0000022] = "Accès refusé",
        [0xC000005E] = "Aucun contrôleur de domaine disponible pour ouvrir la session",
        [0xC0000064] = "Ouverture de session : ce compte n'existe pas",
        [0xC000006A] = "Ouverture de session : mauvais mot de passe",
        [0xC000006D] = "Ouverture de session : nom ou mot de passe incorrect",
        [0xC000006E] = "Ouverture de session : refusée par une restriction du compte",
        [0xC000006F] = "Ouverture de session : en dehors des heures autorisées",
        [0xC0000070] = "Ouverture de session : poste non autorisé pour ce compte",
        [0xC0000071] = "Ouverture de session : mot de passe expiré",
        [0xC0000072] = "Ouverture de session : compte désactivé",
        [0xC000007B] = "Fichier invalide : souvent une DLL 32 bits avec un programme 64 bits, ou l'inverse",
        [0xC00000FD] = "Pile dépassée : le programme a planté",
        [0xC0000133] = "Horloge trop décalée avec le contrôleur de domaine",
        [0xC0000135] = "Une DLL nécessaire est introuvable",
        [0xC0000142] = "Une DLL n'a pas pu démarrer",
        [0xC000015B] = "Ouverture de session : type de connexion non accordé à ce compte",
        [0xC0000193] = "Ouverture de session : compte expiré",
        [0xC0000224] = "Ouverture de session : mot de passe à changer à la première connexion",
        [0xC0000234] = "Ouverture de session : compte verrouillé",
        [0xC0000374] = "Mémoire du programme corrompue : il a planté",
        [0xC0000409] = "Arrêt immédiat demandé par le programme, ou pile corrompue",
        [0x80240022] = "Windows Update : toutes les mises à jour ont échoué",
        [0x8024001E] = "Windows Update : le service s'est arrêté",
        [0x8024002E] = "Windows Update : désactivé par une stratégie",
        [0x8024401C] = "Windows Update : le serveur n'a pas répondu à temps (HTTP 408)",
        [0x80244017] = "Windows Update : accès refusé par le serveur (HTTP 401)",
        [0x80244018] = "Windows Update : accès interdit par le serveur (HTTP 403)",
        [0x80244019] = "Windows Update : fichier introuvable sur le serveur (HTTP 404)",
        [0x80244022] = "Windows Update : serveur indisponible (HTTP 503)",
        [0x8024402C] = "Windows Update : nom du serveur ou du proxy introuvable",
        [0x800F081F] = "DISM : fichiers source introuvables, à indiquer avec /Source",
        [0x800F0922] = "DISM : l'installation d'un composant a échoué"
    };

    private static readonly Dictionary<int, string> s_http = new()
    {
        [200] = "Réussi", [201] = "Créé", [204] = "Réussi, sans contenu", [301] = "Déplacé pour toujours", [302] = "Redirigé pour l'instant",
        [304] = "Inchangé : la copie en cache reste bonne", [307] = "Redirigé pour l'instant, même méthode", [308] = "Déplacé pour toujours, même méthode",
        [400] = "Requête mal formée", [401] = "Identification nécessaire", [403] = "Accès interdit", [404] = "Page introuvable", [405] = "Méthode non autorisée",
        [407] = "Identification nécessaire auprès du proxy", [408] = "Requête trop lente", [409] = "Conflit avec l'état actuel", [410] = "Supprimé pour toujours",
        [413] = "Contenu envoyé trop gros", [414] = "Adresse trop longue", [415] = "Format non pris en charge", [418] = "Je suis une théière", [422] = "Contenu invalide",
        [429] = "Trop de requêtes", [500] = "Erreur interne du serveur", [501] = "Fonction absente du serveur", [502] = "Mauvaise réponse du serveur derrière la passerelle",
        [503] = "Service indisponible", [504] = "Le serveur derrière la passerelle ne répond pas", [505] = "Version de HTTP refusée"
    };

    /// <summary>« erreur 5 », « erreur 0x80070005 », « erreur -2147024891 » ou « http 503 ».</summary>
    /// <param name="describe">Donne le message de Windows pour un code. Remplacé dans les tests.</param>
    public static IReadOnlyList<PlanetItem>? Error(string query, Func<int, string> describe)
    {
        if (HttpText().Match(query) is { Success: true } web) return Http(int.Parse(web.Groups["n"].Value, CultureInfo.InvariantCulture)) is { } status ? [status] : null;

        var match = ErrorText().Match(query);
        if (!match.Success || !TryCode(match, out var code)) return null;
        // 0x80070005 et 5 sont la même erreur, écrite par deux outils différents.
        var plain = (code & 0xFFFF0000) == Win32Result ? code & 0xFFFF : code;
        var rows = new List<PlanetItem>();
        if (Meaning(plain, describe) is { } meaning)
        {
            rows.Add(Sentence(meaning, "Ce que veut dire ce code"));
            if (plain <= 0xFFFF)
            {
                rows.Add(Row(plain.ToString(CultureInfo.InvariantCulture), "Code Windows"));
                if (plain != 0) rows.Add(Row(Hex(Win32Result | plain), "Même erreur, en code complet"));
            }
            else
            {
                rows.Add(Row(Hex(plain), "Code complet"));
                rows.Add(Row(unchecked((int)plain).ToString(CultureInfo.InvariantCulture), "Même code, en décimal"));
            }
        }
        if (match.Groups["word"].Success && code <= 599 && Http((int)code) is { } page) rows.Add(page);
        return rows.Count > 0 ? rows : null;

        static string Hex(uint value) => $"0x{value:X8}";
    }

    /// <summary>Une phrase trop longue pour le titre continue sur la ligne du dessous. Entrée la copie toujours en entier.</summary>
    private static PlanetItem Sentence(string text, string description)
    {
        if (text.Length <= TitleLength) return Row(text, description);
        // « Accès interdit : le programme a planté » se coupe mieux aux deux-points qu'au milieu de la phrase.
        if (text.IndexOf(" : ", StringComparison.Ordinal) is > 0 and <= TitleLength and var colon) return new(text[..colon], text[(colon + 3)..], Copy, text);
        var cut = text.LastIndexOf(' ', TitleLength);
        return cut <= 0 ? Row(text, description) : new(text[..cut], text[(cut + 1)..], Copy, text);
    }

    private static string? Meaning(uint code, Func<int, string> describe)
    {
        if (s_codes.TryGetValue(code, out var known)) return known;
        var text = Spaces().Replace(describe(unchecked((int)code)), " ").Trim();
        // .NET répond ainsi quand Windows ne connaît pas le code.
        return text.Length == 0 || text.StartsWith("Unknown error", StringComparison.OrdinalIgnoreCase) ? null : text;
    }

    private static PlanetItem? Http(int status) => s_http.TryGetValue(status, out var text) ? Row($"{status} · {text}", "Réponse d'un serveur web") : null;

    private static bool TryCode(Match match, out uint code)
    {
        if (match.Groups["hex"].Success) return uint.TryParse(match.Groups["hex"].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code);
        code = 0;
        if (!long.TryParse(match.Groups["n"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) || number is < int.MinValue or > uint.MaxValue) return false;
        code = unchecked((uint)number);
        return true;
    }

    private static string SystemMessage(int code) => Marshal.GetPInvokeErrorMessage(code);

    // Sans le mot « erreur », seul un code complet est reconnu : 0xff reste un nombre à convertir.
    [GeneratedRegex(@"^((?<word>erreurs?|error|err|code)\s+(0x(?<hex>[0-9a-f]{1,8})|(?<n>-?\d{1,10}))|0x(?<hex>[8c][0-9a-f]{7}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ErrorText();

    [GeneratedRegex(@"^https?\s+(?<n>\d{3})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HttpText();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
