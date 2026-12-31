using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>
/// Saisies qui désignent directement un endroit ou une machine : « C:\Windows\Temp », « \\serveur\partage », « rdp srv01 », « ping 1.1.1.1 ».
/// Rien n'est vérifié pendant la frappe : chercher un serveur enverrait des requêtes sur le réseau à chaque lettre.
/// </summary>
public static partial class DirectCommands
{
    private const string InTerminal = "Dans un terminal PowerShell";

    /// <summary>Un emplacement de Windows, comme dans la fenêtre Exécuter. Null si la saisie n'en est pas un.</summary>
    public static LauncherCommand? Path(string query)
    {
        if (QueryEditor.IsFull(query)) return null; // un chemin coupé désignerait autre chose
        var path = query.Trim().Trim('"').Trim(); // « Copier en tant que chemin » ajoute des guillemets
        if (path.StartsWith("~\\", StringComparison.Ordinal) || path.StartsWith("~/", StringComparison.Ordinal)) path = "%USERPROFILE%" + path[1..];
        if (!PathText().IsMatch(path)) return null;
        if (!path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) path = path.Replace('/', '\\');
        if (path.Length == 2) path += '\\'; // « d: » seul ouvrirait le dernier dossier visité de ce disque
        return new(LauncherCommand.PathPrefix + path, "", path, path.StartsWith(@"\\", StringComparison.Ordinal) ? "Sur le réseau" : "Sur ce PC");
    }

    /// <summary>Une connexion ou un test vers une machine. Null si la saisie n'en est pas un.</summary>
    public static LauncherCommand? Machine(string query)
    {
        var match = MachineText().Match(query.Trim());
        if (!match.Success) return null;
        string tool = match.Groups["tool"].Value.ToLowerInvariant(), host = match.Groups["host"].Value, user = match.Groups["user"].Value;
        var hasPort = match.Groups["port"].Success;
        if (host.Length > 253 || hasPort && !IsPort(match.Groups["port"].Value) || user.Length > 0 && tool != "ssh") return null;
        var port = match.Groups["port"].Value;
        return tool switch
        {
            "rdp" => new(LauncherCommand.RemotePrefix + host + (hasPort ? $":{port}" : ""), "", $"Bureau à distance vers {host}", hasPort ? $"Port {port}" : "Avec l'outil de Windows")
                { Verb = "Connecter" },
            "ssh" => Terminal($"ssh {user}{host}{(hasPort ? $" -p {port}" : "")}"),
            "dns" => hasPort ? null : Terminal($"Resolve-DnsName {host}"),
            "traceroute" => hasPort ? null : Terminal($"tracert {host}"),
            "tnc" => Terminal($"Test-NetConnection {host}{(hasPort ? $" -Port {port}" : "")}"),
            _ => hasPort ? null : Terminal($"{tool} {host}")
        };

        static LauncherCommand Terminal(string line) => new(LauncherCommand.TerminalPrefix + line, "", line, InTerminal);
        static bool IsPort(string text) => int.Parse(text, CultureInfo.InvariantCulture) is > 0 and <= 65535;
    }

    /// <summary>« ipconfig /all » ou « Get-Service » : un outil de Windows reconnu à son nom, comme après le signe >. Null sinon.</summary>
    public static LauncherCommand? Tool(string query)
    {
        if (QueryEditor.IsFull(query) || !ToolText().IsMatch(query)) return null;
        var line = query.Trim();
        return new(LauncherCommand.TerminalPrefix + line, "", line, $"{InTerminal}. Ctrl + Maj + Entrée : en administrateur");
    }

    /// <summary>« installe vlc » : winget l'installe ou le cherche, sous les yeux de l'utilisateur. Vide si la saisie n'en parle pas.</summary>
    public static IReadOnlyList<LauncherCommand> Install(string query)
    {
        var match = InstallText().Match(query);
        if (!match.Success || QueryEditor.IsFull(query)) return [];
        var name = match.Groups["name"].Value.Trim();
        var quoted = name.Contains(' ') ? $"\"{name}\"" : name;
        return [Winget("install", $"Installer {name}", "Installer"), Winget("search", $"Chercher {name} dans winget", "Chercher")];

        LauncherCommand Winget(string what, string title, string verb) =>
            new($"{LauncherCommand.TerminalPrefix}winget {what} {quoted}", "", title, $"winget {what} {quoted}, dans un terminal") { Verb = verb };
    }

    /// <summary>« hash C:\iso\win.iso » : l'empreinte SHA-256 d'un fichier, à comparer à celle du site. Null si la saisie n'en est pas un.</summary>
    public static LauncherCommand? Hash(string query)
    {
        const string word = "hash ";
        query = query.TrimStart();
        if (QueryEditor.IsFull(query) || !query.StartsWith(word, StringComparison.OrdinalIgnoreCase) || Path(query[word.Length..]) is not { } file) return null;
        var path = file.Id[LauncherCommand.PathPrefix.Length..];
        if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return null;
        // Entre apostrophes, PowerShell ne lit rien d'autre que le chemin. Une variable de Windows, elle, doit être remplacée avant.
        var literal = $"'{path.Replace("'", "''").Replace("’", "’’")}'";
        if (path.Contains('%')) literal = $"([Environment]::ExpandEnvironmentVariables({literal}))";
        var line = $"(Get-FileHash -LiteralPath {literal}).Hash";
        return new(LauncherCommand.TerminalPrefix + line, "", $"Empreinte SHA-256 de {path[(path.LastIndexOf('\\') + 1)..]}", InTerminal) { Verb = "Calculer" };
    }

    /// <summary>« note rappeler Paul » : une ligne à ajouter aux notes. Null sans texte, ou s'il a pu être coupé.</summary>
    public static LauncherCommand? Note(string query)
    {
        const string word = "note ";
        query = query.TrimStart();
        if (QueryEditor.IsFull(query) || !query.StartsWith(word, StringComparison.OrdinalIgnoreCase) || query[word.Length..].TrimStart(' ', ':').TrimEnd() is not { Length: > 0 } text) return null;
        return new(LauncherCommand.NotePrefix + text, "", text, "Ajouté à tes notes, avec la date") { Verb = "Noter" };
    }

    /// <summary>« volume 30 », « volume +10 », « muet », ou « volume » seul pour choisir. Vide si la saisie ne parle pas du son.</summary>
    public static IReadOnlyList<LauncherCommand> Volume(string query)
    {
        var match = VolumeText().Match(query);
        if (!match.Success) return [];
        if (match.Groups["mute"].Success) return [Mute()];
        if (!match.Groups["n"].Success) return match.Groups["word"].Value.Equals("son", StringComparison.OrdinalIgnoreCase) ? [] : [Mute(), Level(25), Level(50), Level(75), Level(100)];
        var (sign, percent) = (match.Groups["sign"].Value, int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture));
        if (percent > 100) return [];
        return [sign.Length == 0 ? Level(percent)
            : new($"{LauncherCommand.VolumePrefix}{sign}{percent}", "", sign == "+" ? $"Monter le son de {percent} %" : $"Baisser le son de {percent} %", "Volume général de Windows") { Verb = "Régler" }];

        static LauncherCommand Level(int percent) => new($"{LauncherCommand.VolumePrefix}{percent}", "", $"Volume à {percent} %", "Volume général de Windows") { Verb = "Régler" };
        static LauncherCommand Mute() => new(LauncherCommand.VolumePrefix + LauncherCommand.Mute, "", "Couper le son, ou le remettre", "Volume général de Windows") { Verb = "Basculer" };
    }

    [GeneratedRegex(@"^\s*((?<mute>muet|mute|coupe(r)? le son)|(?<word>volume|vol|son)(\s*(à\s*)?(?<sign>[+-])?\s*(?<n>\d{1,3})\s*%?)?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VolumeText();

    [GeneratedRegex(@"^([a-z]:([\\/][^<>|""?*]*)?|\\\\[^\\/<>|""?*]+([\\/][^<>|""?*]*)?|%[a-z_][a-z0-9_()]*%([\\/][^<>|""?*]*)?|shell:[a-z0-9 :{}-]+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PathText();

    // Des mots courants, comme « net » ou « route », doivent être suivis d'une vraie option. « sc » manque exprès : dans PowerShell, il écrit un fichier.
    [GeneratedRegex(@"^\s*((ipconfig|systeminfo|netstat|whoami|hostname|gpresult|gpupdate|sfc|dism|chkdsk|robocopy|getmac|pathping|nbtstat|netsh|winget|tasklist|quser|nltest|klist|certutil|w32tm|wevtutil|powercfg|driverquery|schtasks|dcdiag|repadmin|arp|wsl)(\.exe)?(\s.*)?|net\s+(user|use|view|share|start|stop|localgroup|group|accounts|session|statistics|time)\b.*|route\s+(print|add|delete|change)\b.*|(get|test|resolve|find|measure)-[a-z]+(\s.*)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ToolText();

    // Rien qui puisse devenir une option ou une autre commande.
    [GeneratedRegex(@"^\s*installer?\s+((le|la|les)\s+|l['’])?(?<name>[\p{L}0-9][\p{L}0-9 .+_-]{0,60})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InstallText();

    // Lettres, chiffres, point, tiret et souligné seulement, jamais un tiret en tête : rien ici ne peut devenir une option ou une autre commande.
    [GeneratedRegex(@"^(?<tool>rdp|ssh|ping|tracert|traceroute|nslookup|dns|tnc)\s+(?<user>[a-z0-9_][a-z0-9._-]*@)?(?<host>[a-z0-9_]([a-z0-9._-]*[a-z0-9_])?)((:|\s+(-p\s+)?)(?<port>\d{1,5}))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MachineText();
}
