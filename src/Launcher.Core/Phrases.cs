using System.Text;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>
/// Traduit une phrase, comme « mets le son à 30 », vers la saisie que le lanceur connaît, « volume 30 ». Ce sont des tournures écrites ici :
/// aucune intelligence artificielle, rien n'est envoyé. Une phrase inconnue reste une recherche.
/// </summary>
public static partial class Phrases
{
    private const int MaxLength = 200;

    /// <summary>Une traduction possible.</summary>
    /// <param name="Query">Saisie équivalente.</param>
    /// <param name="Web">Vrai si la phrase demande une page web : une recherche est alors la bonne réponse.</param>
    /// <param name="Question">Vrai si seule une réponse convient : « c'est quoi un vlan » ne lance pas Valorant.</param>
    public readonly record struct Meaning(string Query, bool Web = false, bool Question = false);

    /// <summary>Traductions possibles, la plus précise d'abord. Vide si la phrase ne ressemble à rien de connu.</summary>
    public static IEnumerable<Meaning> Read(string typed)
    {
        if (typed.Length > MaxLength || QueryEditor.IsFull(typed)) yield break; // une phrase coupée pourrait dire autre chose
        var (text, original) = Trim(Fold(typed), typed);
        if (text.Length < typed.Trim().Length && original.Length > 0) yield return new(original);
        if (InDigits(text) is { } sum) yield return new(sum);
        foreach (var (rule, meaning, web, question) in s_rules)
        {
            if (rule.Match(text) is not { Success: true } match) continue;
            var query = Slot().Replace(meaning, slot =>
            {
                var group = match.Groups[slot.Groups["name"].Value];
                // Les mots viennent de la saisie d'origine, avec ses majuscules et ses accents.
                return group.Success ? slot.Groups["name"].Value == "s" ? SiteKey(group.Value) : original.Substring(group.Index, group.Length).Trim() : slot.Groups["else"].Value;
            }).Trim();
            yield return new(query, web || rule == Go && WebSearch.AddressOf(query[(query.IndexOf(' ') + 1)..]) is not null, question);
        }
    }

    /// <summary>« combien font 10 fois 5 » : « 10 * 5 ». Null s'il reste autre chose que des nombres et des signes.</summary>
    private static string? InDigits(string text)
    {
        if (!MathWord().IsMatch(text)) return null;
        text = MathWord().Replace(SumStart().Replace(text, ""), m => m.Value switch { "plus" => "+", "moins" => "-", "puissance" => "^", "fois" or "multiplie par" => "*", _ => "/" });
        return OnlyMath().IsMatch(text) ? text : null;
    }

    [GeneratedRegex(@"\b(plus|moins|fois|multiplie par|divise par|puissance)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MathWord();

    [GeneratedRegex(@"^(combien (font|fait|ca fait)|ca fait combien|calcule[rz]?|(quel est )?le resultat de) ", RegexOptions.CultureInvariant)]
    private static partial Regex SumStart();

    [GeneratedRegex(@"^\d[\d ,.()%+*/^-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex OnlyMath();

    private static string SiteKey(string name) => name switch { "youtube" => "yt", "github" => "gh", "wikipedia" => "wiki", "google maps" or "maps" => "maps", _ => "so" };

    /// <summary>Retire la politesse : « tu peux … s'il te plaît ? ».</summary>
    private static (string Text, string Original) Trim(string text, string original)
    {
        while (true)
        {
            var start = text.Length - text.TrimStart().Length;
            var end = text.TrimEnd().Length;
            if (Before.Match(text) is { Success: true, Length: > 0 } before) start = Math.Max(start, before.Length);
            if (After.Match(text) is { Success: true, Length: > 0 } after) end = Math.Min(end, after.Index);
            if (start >= end) return ("", "");
            if (start == 0 && end == text.Length) return (text, original);
            (text, original) = (text[start..end], original[start..end]);
        }
    }

    /// <summary>Minuscules sans accents, une lettre pour une lettre : une place dans ce texte est la même dans la saisie.</summary>
    private static string Fold(string text) => string.Create(text.Length, text, static (folded, source) =>
    {
        for (var i = 0; i < source.Length; i++)
            folded[i] = source[i] is '’' ? '\'' : char.IsSurrogate(source[i]) ? source[i] : char.IsWhiteSpace(source[i]) ? ' '
                : char.ToLowerInvariant(char.IsAscii(source[i]) ? source[i] : source[i].ToString().Normalize(NormalizationForm.FormD)[0]);
    });

    private static readonly (Regex Rule, string Meaning, bool Web, bool Question)[] s_rules =
    [
        (Volume, "volume {n}", false, false),
        (Louder, "volume +{n|10}", false, false),
        (Quieter, "volume -{n|10}", false, false),
        (Sound, "muet", false, false),
        (PowerOff, "off", false, false),
        (Reboot, "reboot", false, false),
        (Lock, "lock", false, false),
        (Sleep, "veille", false, false),
        (SignOut, "logoff", false, false),
        (ClockIn, "heure {x}", false, false),
        (Clock, "maintenant", false, false),
        (Today, "aujourd'hui", false, false),
        (Week, "semaine", false, false),
        (WhichDay, "jours avant {x}", false, false),
        (Kill, "ferme {x}", false, false),
        (Slow, "taches", false, false),
        (Online, "wifi", false, false),
        (Speed, "speedtest.net", true, false),
        (Uninstall, "applis", false, false),
        (Hosts, "masque {x}", false, false),
        (PortOf, "port {x}", false, false),
        (NewId, "uuid", false, false),
        (Until, "jours avant {x}", false, false),
        (Holidays, "feries {x|}", false, false),
        (HowMany, "{x} en {u}", false, true),
        (Radio, "ouvre {x}", false, false),
        (Airplane, "avion", false, false),
        (Alarm, "horloge", false, false),
        (Sum, "{x}", false, false),
        (Convert, "{x}", false, false),
        (Address, "ip", false, false),
        (Gateway, "ip", false, false),
        (Home, "{x}.com", true, false),
        (SiteThen, "{s} {x}", true, false),
        (TranslateTo, "trad {x} en {l}", true, false),
        (Updates, "maj", false, false),
        (Translate, "trad {x}", true, false),
        (SaidIn, "trad {x} en {l}", true, false),
        (Site, "{s} {x}", true, false),
        (SiteFirst, "{s} {x}", true, false),
        (Web, "{x}", true, false),
        (Password, "mdp {n|}", false, false),
        (Play, "lance {x}", false, false),
        (Mode, "{x}", false, false),
        (ModeNamed, "{x}", false, false),
        (Shot, "capture", false, false),
        (Code, "erreur {x}", false, false),
        (Hex, "erreur {x}", false, false),
        (Port, "port {x}", false, false),
        (Note, "note {x}", false, false),
        (NoteThat, "note {x}", false, false),
        (Help, "?", false, false),
        (Room, "clean", false, false),
        (Copied, "clip", false, false),
        (PartOf, "{x}", false, false),
        (Specs, "pc", false, false),
        (Latest, "recents", false, false),
        (Downloaded, "recents downloads", false, false),
        (Code2d, "qr {x}", false, false),
        (Bin, "corbeille", false, false),
        (Install, "installe {x}", false, false),
        (Go, "ouvre {x}", false, false),
        (OpenThe, "ouvre {x}", false, false),
        (Show, "ouvre {x}", false, false),
        (Remote, "rdp {x}", false, false),
        (TestPort, "tnc {x} {n}", false, false),
        (Discount, "{x}-{n}%", false, false),
        (DiscountAfter, "{x}-{n}%", false, false),
        (FromHex, "0x{x}", false, false),
        (FromBinary, "0b{x}", false, false),
        (Uptime, "uptime", false, false),
        (Half, "({x})/2", false, false),
        (Third, "({x})/3", false, false),
        (Quarter, "({x})/4", false, false),
        (Double, "({x})*2", false, false),
        (Triple, "({x})*3", false, false),
        (Root, "racine({x})", false, false),
        (Percent, "({x})*100", false, false),
        (CopyTime, "{x} à {n}", false, false),
        (Stamp, "epoch {x}", false, false),
        (HttpCode, "http {x}", false, false),
        (Mine, "{x}", false, false),
        (What, "{x}", false, true)
    ];

    // « {n|10} » : le groupe n de la phrase, ou 10 s'il manque.
    [GeneratedRegex(@"\{(?<name>\w)(\|(?<else>[^}]*))?\}", RegexOptions.CultureInvariant)]
    private static partial Regex Slot();

    [GeneratedRegex(@"^((est[ -]ce que )?(tu (peux|pourrais|veux bien)|peux[ -]tu|pourrais[ -]tu|(est[ -]ce que )?je (peux|voudrais|veux|dois)|j'aimerais( bien)?|j'ai envie de|il faut|faut|dis[ -]moi|dit[ -]moi|hey|ok|(salut|bonjour)(?! en )|stp|s'il te plait|vas[ -]y|allez)[ ,]+)", RegexOptions.CultureInvariant)]
    private static partial Regex Before { get; }

    [GeneratedRegex(@"([ ,]+(stp|svp|s'il te plait|s'il vous plait|please|merci|maintenant|tout de suite)|\s*[?!.]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex After { get; }

    [GeneratedRegex(@"^(met(s|tre)?|regle|passe)r? (le )?(son|volume) (a|sur) (?<n>\d{1,3})( ?%| pour ?cent)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Volume { get; }

    [GeneratedRegex(@"^(monte|augmente)r? (un peu )?(le )?(son|volume)( de (?<n>\d{1,3})( ?%)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Louder { get; }

    [GeneratedRegex(@"^(baisse|diminue|reduire|reduis)r? (un peu )?(le )?(son|volume)( de (?<n>\d{1,3})( ?%)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Quieter { get; }

    [GeneratedRegex(@"^(remet(s|tre)|retabli[rs]|reactive|active|enleve|eteins)r? le (son|volume)$", RegexOptions.CultureInvariant)]
    private static partial Regex Sound { get; }

    [GeneratedRegex(@"^(eteins?|eteindre|arrete|arreter) (le |mon |l')?(pc|ordi|ordinateur|machine)$", RegexOptions.CultureInvariant)]
    private static partial Regex PowerOff { get; }

    [GeneratedRegex(@"^(redemarre|relance)r? (le |mon |l')?(pc|ordi|ordinateur|machine|windows)$", RegexOptions.CultureInvariant)]
    private static partial Regex Reboot { get; }

    [GeneratedRegex(@"^verrouille(r)? (le |mon |la |ma |l')?(pc|ordi|ordinateur|session|ecran)$", RegexOptions.CultureInvariant)]
    private static partial Regex Lock { get; }

    [GeneratedRegex(@"^(met(s|tre)? (le |mon |l')?(pc |ordi |ordinateur )?en veille|endors (le |mon |l')?(pc|ordi|ordinateur))$", RegexOptions.CultureInvariant)]
    private static partial Regex Sleep { get; }

    [GeneratedRegex(@"^(deconnecte[ -]moi|(ferme|fermer) (la|ma) session|me deconnecter)$", RegexOptions.CultureInvariant)]
    private static partial Regex SignOut { get; }

    [GeneratedRegex(@"^((il est )?quelle heure( est[ -]il| il est)?|(il est )?l'heure) (a|au|en) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ClockIn { get; }

    [GeneratedRegex(@"^((il est )?quelle heure( est[ -]il| il est)?|l'heure( qu'il est)?|heure actuelle|quelle heure il est)$", RegexOptions.CultureInvariant)]
    private static partial Regex Clock { get; }

    [GeneratedRegex(@"^(quel jour (on est|est[ -]on|sommes[ -]nous|est[ -]ce)( aujourd'hui)?|(on est|c'est) quel jour|on est le combien|(quelle est )?la date( du jour)?|date du jour|date d'aujourd'hui)$", RegexOptions.CultureInvariant)]
    private static partial Regex Today { get; }

    [GeneratedRegex(@"^((on est )?(en )?quelle semaine( on est| est[ -]on| sommes[ -]nous)?|(quel est le )?numero de( la)? semaine|semaine actuelle)$", RegexOptions.CultureInvariant)]
    private static partial Regex Week { get; }

    [GeneratedRegex(@"^(quel jour (est|sera|tombe|tombera)|(les |le |nombre de )?jours? restants? (avant|jusqu'au?)) (le |la |l')?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex WhichDay { get; }

    [GeneratedRegex(@"^(tue[rz]?|kill|stoppe[rz]?) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Kill { get; }

    [GeneratedRegex(@"^((pourquoi )?(mon |le |ce )?(pc|ordi|ordinateur|windows) (est (tres |trop |si )?lent|rame|lag|bug|plante|freeze|chauffe)|(qu'est[ -]ce qui|quoi) (ralentit|fait ramer) (mon |le )?(pc|ordi))$", RegexOptions.CultureInvariant)]
    private static partial Regex Slow { get; }

    [GeneratedRegex(@"^((ma |la |etat de la |probleme de )?connexion( a)? ?(internet|reseau|wifi)|(je n'ai |j'ai )?(plus|pas) (d'internet|de reseau|de wifi|internet))$", RegexOptions.CultureInvariant)]
    private static partial Regex Online { get; }

    [GeneratedRegex(@"^((test|teste|tester|mesure) (de |ma |la |le |mon )?(vitesse|debit|connexion)( internet)?|speed ?test|debit internet)$", RegexOptions.CultureInvariant)]
    private static partial Regex Speed { get; }

    [GeneratedRegex(@"^(desinstalle[rz]?|supprime[rz]?) (un |une |le |des )?(programme|logiciel|appli|application)s?$", RegexOptions.CultureInvariant)]
    private static partial Regex Uninstall { get; }

    [GeneratedRegex(@"^combien (d'|de )(hotes?|adresses?|machines?|ips?|pc|postes?) (dans|pour|sur|en|avec)( un| une| le)? ?(reseau |masque )?(?<x>/\d{1,2})$", RegexOptions.CultureInvariant)]
    private static partial Regex Hosts { get; }

    [GeneratedRegex(@"^(quel(s)? (est |sont )?(le |les )?|c'est quoi )?ports? (utilise|utilisent|a|prend|pour|de|du|d') ?(le |la |l')?(?<x>[a-z][\w-]*)( utilise)?$", RegexOptions.CultureInvariant)]
    private static partial Regex PortOf { get; }

    [GeneratedRegex(@"^((genere|cree|donne|fais)[rz]?([ -]moi)? )(un |une )?(uuid|guid)$", RegexOptions.CultureInvariant)]
    private static partial Regex NewId { get; }

    [GeneratedRegex(@"^(combien de jours (avant|jusqu'au?|d'ici( au?)?)|dans combien de (jours|temps)( c'est| est| tombe)?|c'est quand|quand (est|tombe)) (le |la |l')?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Until { get; }

    [GeneratedRegex(@"^((les |prochains? |quels sont les )*jours? feries?( de| en)?( (?<x>\d{4}))?|prochain ferie)$", RegexOptions.CultureInvariant)]
    private static partial Regex Holidays { get; }

    [GeneratedRegex(@"^combien (de |d')(?<u>\S+) (en|dans|font|fait|pour|=) (?<x>\d\S* ?\S+)$", RegexOptions.CultureInvariant)]
    private static partial Regex HowMany { get; }

    [GeneratedRegex(@"^(coupe|active|desactive|allume|eteins|arrete)[rz]? (le )?(?<x>wifi|bluetooth)$", RegexOptions.CultureInvariant)]
    private static partial Regex Radio { get; }

    [GeneratedRegex(@"^((active|desactive|coupe|met(s|tre)?)[rz]? )?(en |le )?mode avion$", RegexOptions.CultureInvariant)]
    private static partial Regex Airplane { get; }

    [GeneratedRegex(@"^((met(s|tre)?|lance|cree|regle|fais)[rz]?([ -]moi)? )?(une? |le |l')?(alarme|reveil|minuteur|minuterie|timer|chrono|chronometre)( (de|a|pour|dans|sur) .+| \d.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Alarm { get; }

    [GeneratedRegex(@"^(combien (font|fait|ca fait|vaut|valent)|ca fait combien|calcule[rz]?|(quel est )?le (resultat|calcul) de) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Sum { get; }

    [GeneratedRegex(@"^(converti[rs]|conversion( de)?) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Convert { get; }

    [GeneratedRegex(@"^((c'est quoi|quel(le)? est|quels sont|trouve) )?(mon |l'|ma |mes )?(adresses? )?(ip|mac)( locales?)?( (du|de ce|de mon) pc)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Address { get; }

    [GeneratedRegex(@"^((c'est quoi|quel(le)?s? (est|sont)|trouve|affiche) )?(mon |ma |mes )(serveurs? )?(dns|passerelle)( reseau| par defaut)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Gateway { get; }

    [GeneratedRegex(@"^((ouvre|va sur|aller sur|va|lance|affiche) )?(?<x>youtube|github|gmail|google|netflix|reddit|linkedin|outlook|amazon|twitch)$", RegexOptions.CultureInvariant)]
    private static partial Regex Home { get; }

    [GeneratedRegex(@"^(ouvre|va sur|aller sur) (?<s>youtube|github|wikipedia|google maps|stack ?overflow) (et|pour|puis) (y )?(cherche[rz]?|recherche[rz]?|regarde[rz]?|trouve[rz]?|mets|mettre|ecoute[rz]?) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex SiteThen { get; }

    [GeneratedRegex(@"^(traduis|traduire|traduction) (en|vers l'|vers le) ?(?<l>[a-z]+) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex TranslateTo { get; }

    [GeneratedRegex(@"^(met(s|tre)?[rz]? a jour|(lance|fais|cherche)[rz]? les mises a jour( de)?) (windows|(le |mon )?(pc|ordi))$", RegexOptions.CultureInvariant)]
    private static partial Regex Updates { get; }

    [GeneratedRegex(@"^(traduis|traduire|traduction( de)?) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Translate { get; }

    [GeneratedRegex(@"^(comment (on )?dit(-on)? )?(?!(films?|series?|livres?|chansons?|musiques?|cours|sites?|notices?|manuels?|jeux?|versions?|clavier|windows|passer|mettre|mets|notes?|recettes?|paroles|sous-titres?|videos?|parler)\b)(?<x>\S.*) en (?<l>anglais|francais|espagnol|allemand|italien|portugais|neerlandais|japonais|chinois|arabe|russe)$", RegexOptions.CultureInvariant)]
    private static partial Regex SaidIn { get; }

    [GeneratedRegex(@"^(cherche[rz]? |recherche[rz]? )?(?<x>\S.*?) (sur|dans) (?<s>youtube|github|wikipedia|google maps|maps|stack ?overflow)$", RegexOptions.CultureInvariant)]
    private static partial Regex Site { get; }

    [GeneratedRegex(@"^(cherche[rz]? sur |recherche[rz]? sur |va sur |ouvre )?(?<s>youtube|github|wikipedia|google maps|stack ?overflow) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex SiteFirst { get; }

    [GeneratedRegex(@"^(cherche|recherche|google)[rz]? (sur (google|internet|le web|le net) )?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Web { get; }

    [GeneratedRegex(@"^((genere|cree|donne|fais|invente)[rz]?([ -]moi)? )?(un |le )?(nouveau )?(mot de passe|mdp)( aleatoire| fort| solide| securise)*( (de |a |avec )?(?<n>\d{1,3})( caracteres| lettres)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Password { get; }

    [GeneratedRegex(@"^(joue|jouer|on joue|jouons|partie de) (a |au |aux )?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Play { get; }

    [GeneratedRegex(@"^((passe|met(s|tre)?|active|lance|entre)[rz]?([ -](toi|moi))? )(en |le |en mode |le mode )(mode )?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Mode { get; }

    [GeneratedRegex(@"^(passe|met(s|tre)?|active|lance|entre)[rz]?([ -](toi|moi))? (en |le )?(?<x>mode \S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ModeNamed { get; }

    [GeneratedRegex(@"^((prends?|prendre|fais|faire) )?(une |un |la )?(capture|screen|screenshot|copie d'ecran|capture d'ecran)( de l'ecran| d'ecran)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Shot { get; }

    [GeneratedRegex(@"^((c'est quoi|que veut dire|que signifie|ca veut dire quoi|qu'est[ -]ce que( c'est( que)?)?|explique([ -]moi)?|signification( de)?) )?(l'|le |la |un |une |cette )?(erreur |code |code erreur |code d'erreur )(windows )?(?<x>0x[0-9a-f]{1,8}|-?\d{1,10})$", RegexOptions.CultureInvariant)]
    private static partial Regex Code { get; }

    [GeneratedRegex(@"^(c'est quoi|que veut dire|que signifie|ca veut dire quoi|explique([ -]moi)?) (?<x>0x[0-9a-f]{1,8})$", RegexOptions.CultureInvariant)]
    private static partial Regex Hex { get; }

    [GeneratedRegex(@"^((c'est quoi |c'est |quel est |quel |a quoi sert )(le )?|le )ports? (pour |utilise par |de |du |d'|numero )?(le |la |l')?(?<x>\S+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Port { get; }

    [GeneratedRegex(@"^((ajoute|cree|prends|ecris|fais|met)[rz]?[ -]?(moi )?(ca )?)?(une |en |dans mes )?notes? ?: ?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Note { get; }

    [GeneratedRegex(@"^((ajoute|cree|prends|ecris|fais)[rz]?([ -]moi)? (une |en )note|note([ -]moi)? que|note[ -]moi|ajoute a mes notes) (que |de |d')?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex NoteThat { get; }

    [GeneratedRegex(@"^(aide[ -]moi|help|au secours|(que|qu'est[ -]ce que tu) (sais|peux)([ -]tu)? faire|(tu sais|tu peux) faire quoi|comment ca marche|(liste des |les )commandes|(tu es|t'es|qui) (qui|es[ -]tu)|c'est quoi ce truc)$", RegexOptions.CultureInvariant)]
    private static partial Regex Help { get; }

    [GeneratedRegex(@"^((libere|fais|faire|liberer) de (la place|l'espace)( disque| sur le disque)?|(nettoie|nettoyer)( (le |mon )?(pc|disque|ordi))?|taille (du|de mon) disque|(qu'est[ -]ce qui|quoi) prend de la place|disque plein|espace disque|place (restante|disponible)|il (me )?reste combien (de place|d'espace)|combien (il |d'espace il |de place il )?(me )?reste(-t-il)?( de place| d'espace)?( sur (le|mon) (disque|pc))?)$", RegexOptions.CultureInvariant)]
    private static partial Regex Room { get; }

    [GeneratedRegex(@"^((le )?dernier (texte )?copie|(mon |le )?presse[ -]papiers?|(l')?historique( du presse[ -]papiers?)?|(qu'est[ -]ce que|ce que) j'ai copie)$", RegexOptions.CultureInvariant)]
    private static partial Regex Copied { get; }

    [GeneratedRegex(@"^(c'est quoi |quel(le)? (est )?|combien (j'ai )?de |modele de )?(le |la |mon |ma |l')?(?<x>cpu|gpu|ram|processeur|carte graphique|memoire vive|carte mere)( (de|du) (mon |ce )?(pc|ordi)| j'ai| ai[ -]je)?$", RegexOptions.CultureInvariant)]
    private static partial Regex PartOf { get; }

    [GeneratedRegex(@"^(ma config(uration)?|(les )?(infos?|specs|configuration|config|caracteristiques|fiche) (du|de mon|de ce) (pc|ordi)|(quelle|c'est quoi ma) ((est |c'est )?(ma |la )?)?(carte graphique|version de windows)( j'ai| ai[ -]je)?|(quel( est mon| est le)?|c'est quoi mon) processeur( j'ai| ai[ -]je)?|combien( j'ai)? de (ram|memoire)( vive)?( j'ai| ai[ -]je)?|(quelle|c'est quoi|quel) (est )?(ma |mon |la )?(carte graphique|gpu|cpu|carte mere|version de windows|quantite de ram)|version (de|du) windows|nom (du|de mon|de ce) (pc|ordi|poste)|mon pc)$", RegexOptions.CultureInvariant)]
    private static partial Regex Specs { get; }

    [GeneratedRegex(@"^((mes |les )?derniers? (fichiers?|documents?)( modifies?| ouverts?)?|(mes |les )?fichiers? recents?)$", RegexOptions.CultureInvariant)]
    private static partial Regex Latest { get; }

    [GeneratedRegex(@"^((mes |les |le )?derniers? telechargements?|(mes |les |le )?derniers? fichiers? telecharges?)$", RegexOptions.CultureInvariant)]
    private static partial Regex Downloaded { get; }

    [GeneratedRegex(@"^((fais|cree|genere|affiche|montre)[rz]?([ -]moi)? )?(un |le )?qr ?code (de |du |pour |avec |vers )?(le |la |l')?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Code2d { get; }

    [GeneratedRegex(@"^(vide|vider|ouvre) (la |ma )?corbeille$", RegexOptions.CultureInvariant)]
    private static partial Regex Bin { get; }

    [GeneratedRegex(@"^(telecharge|telecharger|download|installer|install) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Install { get; }

    [GeneratedRegex(@"^(va|aller|emmene[ -]moi|direction) (sur|dans|a|au) (le site |la page |le dossier |les? )?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Go { get; }

    [GeneratedRegex(@"^(ouvre|ouvrir|affiche|afficher|montre|montrer|lance|lancer|trouve|trouver|ou (est|sont|se trouvent?))([ -]moi)? (le |la |les |l'|mon |ma |mes )?(dossier|parametres?|reglages?|options?|appli|application|logiciel|programme|jeu|fichier|site|page|console|outil)( (de |du |des |d'))? ?(le |la |les |l')?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex OpenThe { get; }

    [GeneratedRegex(@"^((affiche|montre|trouve|cherche|donne|demarre|execute)[rz]?|ou (est|sont|se trouvent?))([ -]moi)? (le |la |les |l'|mon |ma |mes )?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Show { get; }

    [GeneratedRegex(@"^(bureau a distance|connecte[ -](toi|moi)|connexion a distance|connexion(?= (a |sur |vers |avec )?[\w.-]*[\d.-])|prends la main|prendre la main) (a |sur |vers |avec )?(?<x>[\w.-]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Remote { get; }

    [GeneratedRegex(@"^(teste[rz]?|verifie[rz]?|est[ -]ce que|regarde si)? ?(le )?port (?<n>\d{1,5}) (est ouvert |marche |repond )?(sur|de|vers) (?<x>[\w.-]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex TestPort { get; }

    [GeneratedRegex(@"^(?<n>\d[\d,.]*) ?% de (reduction|remise|rabais|moins) (sur|de) (?<x>\d[\d,.]*)( ?€| euros?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Discount { get; }

    [GeneratedRegex(@"^(?<x>\d[\d,.]*)( ?€| euros?)? (avec|moins) (?<n>\d[\d,.]*) ?%( de (reduction|remise|rabais))?$", RegexOptions.CultureInvariant)]
    private static partial Regex DiscountAfter { get; }

    [GeneratedRegex(@"^(?<x>[0-9a-f]*[a-f][0-9a-f]*) en decimal$", RegexOptions.CultureInvariant)]
    private static partial Regex FromHex { get; }

    [GeneratedRegex(@"^(?<x>[01]{4,64}) en decimal$", RegexOptions.CultureInvariant)]
    private static partial Regex FromBinary { get; }

    [GeneratedRegex(@"^(uptime|(depuis (quand|combien de temps) )?(le |mon |ce )?(pc|ordi|ordinateur) (est|tourne)( allume)?( depuis (quand|combien de temps))?|(mon )?temps d'allumage)$", RegexOptions.CultureInvariant)]
    private static partial Regex Uptime { get; }

    [GeneratedRegex(@"^(la |le )?moitie d(e |')(?<x>\d[\d ,.]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Half { get; }

    [GeneratedRegex(@"^(le |un )?tiers d(e |')(?<x>\d[\d ,.]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Third { get; }

    [GeneratedRegex(@"^(le |un )?quart d(e |')(?<x>\d[\d ,.]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Quarter { get; }

    [GeneratedRegex(@"^(le )?double d(e |')(?<x>\d[\d ,.]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Double { get; }

    [GeneratedRegex(@"^(le )?triple d(e |')(?<x>\d[\d ,.]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Triple { get; }

    [GeneratedRegex(@"^(la )?racine( carree)? d(e |')(?<x>\d[\d ,.]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Root { get; }

    [GeneratedRegex(@"^(?<x>\d[\d ,.()+*/-]*) en (%|pour ?cent(age)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex Percent { get; }

    [GeneratedRegex(@"^(temps|duree) (de |d')?(copie|transfert|telechargement)?( de| pour)? ?(?<x>\d[\d,.]* ?[kmgt]i?o) (a |en |sur )?(?<n>\d[\d,.]* ?[kmg](bps|bit/s|bits?|o/s|b/s))$", RegexOptions.CultureInvariant)]
    private static partial Regex CopyTime { get; }

    [GeneratedRegex(@"^timestamp (?<x>\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Stamp { get; }

    [GeneratedRegex(@"^(code|erreur|statut) http (?<x>\d{3})$", RegexOptions.CultureInvariant)]
    private static partial Regex HttpCode { get; }

    [GeneratedRegex(@"^(mes|mon|ma) (?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Mine { get; }

    [GeneratedRegex(@"^(c'est quoi|c quoi|cest quoi|kesako|kezako|def|a quoi (sert|servent|ca sert)|que veut dire|que signifie|ca veut dire quoi|qu'est[ -]ce que( c'est( que)?)?|explique([ -]moi)?|definition( de)?) (l'|le |la |les |un |une |des )?(?<x>\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex What { get; }
}
