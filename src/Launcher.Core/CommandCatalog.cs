using System.Globalization;

namespace BlackOrbital.Core;

/// <summary>Ce qu'une planète fait de sa cible.</summary>
public enum AssignKind { Open, Text, Build }

/// <summary>Ce qu'une commande fait vraiment.</summary>
public abstract record CommandAction
{
    /// <summary>Le raccourci officiel Riot du menu Démarrer, rien d'autre.</summary>
    public sealed record Valorant : CommandAction;

    /// <summary>Remet un texte de l'historique dans le presse-papiers. Aucune touche n'est simulée.</summary>
    public sealed record CopyItem : CommandAction;

    /// <summary>Ouvre une appli, un fichier ou une adresse.</summary>
    public sealed record Open(string Target) : CommandAction;

    public sealed record RunScenario(Scenario Scenario) : CommandAction;

    /// <summary>Lance une ligne de commande tapée. Elle n'est jamais journalisée.</summary>
    public sealed record Terminal(string Line) : CommandAction;

    /// <summary>Ouvre un emplacement tapé. Il n'est jamais journalisé.</summary>
    public sealed record OpenPath(string Target) : CommandAction;

    /// <summary>Ouvre le Bureau à distance de Windows vers une machine, « srv01 » ou « srv01:3390 ».</summary>
    public sealed record RemoteDesktop(string Host) : CommandAction;

    /// <summary>Passe à une fenêtre déjà ouverte.</summary>
    public sealed record SwitchTo(nint Window) : CommandAction;

    /// <summary>Demande à des fenêtres de se fermer, comme un clic sur la croix. Rien n'est tué.</summary>
    public sealed record CloseWindows(IReadOnlyList<nint> Windows) : CommandAction;

    /// <summary>Règle le volume de Windows.</summary>
    /// <param name="Percent">Volume voulu, ou écart si <paramref name="Relative"/> est vrai. Null : coupe ou remet le son.</param>
    public sealed record Volume(int? Percent, bool Relative) : CommandAction;

    /// <summary>Ajoute une ligne aux notes. Elle n'est jamais journalisée.</summary>
    public sealed record Note(string Text) : CommandAction;

    /// <summary>Montre ce qui remplit le disque. Aucun fichier n'est supprimé par le lanceur.</summary>
    public sealed record Storage : CommandAction;

    /// <summary>Compile un projet, et montre ses erreurs dans la planète.</summary>
    public sealed record Build(BuildStep Step) : CommandAction;

    /// <summary>Ouvre un fichier du lanceur dans le Bloc-notes.</summary>
    public sealed record Edit(OwnFile File) : CommandAction;

    public sealed record Power(PowerAction Action) : CommandAction;

    /// <summary>Ouvre une adresse dans le navigateur. Elle peut contenir la saisie : elle n'est jamais journalisée.</summary>
    public sealed record Browse(string Address) : CommandAction;

    /// <summary>Règle ce qu'une planète ouvre, dans le fichier de scénarios.</summary>
    /// <param name="Name">Nom de ce qu'elle ouvrira.</param>
    /// <param name="Add">Vrai pour ajouter une étape, faux pour remplacer les étapes actuelles.</param>
    /// <param name="Kind">Ce que la planète fera de <paramref name="Target"/>.</param>
    public sealed record Assign(string Key, string Name, string Target, bool Add, AssignKind Kind = AssignKind.Open) : CommandAction
    {
        /// <summary>« Ouvrir Spotify », pour la question posée avant de remplacer.</summary>
        public string Summary => $"{Kind switch { AssignKind.Text => "Copier", AssignKind.Build => "Compiler", _ => "Ouvrir" }} {Name}";
    }

    /// <summary>La planète attend encore ses étapes dans le fichier de scénarios.</summary>
    public sealed record NotConfigured : CommandAction;
}

/// <summary>
/// Assemble les sept planètes d'origine et les scénarios du fichier. Un scénario qui porte la clé d'une planète la remplace,
/// les autres se trouvent par la recherche.
/// </summary>
public sealed class CommandCatalog
{
    /// <summary>Raccourci réservé au presse-papiers.</summary>
    public const string ClipboardKey = "clip";

    private readonly Dictionary<string, CommandAction> _actions = new(StringComparer.Ordinal);

    public CommandCatalog(IReadOnlyList<Scenario> scenarios)
    {
        var byKey = scenarios.ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);
        var planets = new List<LauncherCommand>();
        foreach (var planet in BuiltInCommands.All)
        {
            // Valorant et le presse-papiers ont un comportement fixe : aucun scénario ne peut les détourner.
            CommandAction? fixedAction = planet.Key switch
            {
                "val" => new CommandAction.Valorant(),
                ClipboardKey => new CommandAction.CopyItem(),
                _ => null
            };
            if (fixedAction is null && byKey.Remove(planet.Key, out var scenario))
            {
                planets.Add(Add(scenario));
                continue;
            }
            byKey.Remove(planet.Key);
            var command = planet.Key switch
            {
                "val" => planet with { Description = "Lance le jeu par son raccourci Riot", Details = ["Le lanceur s’endort dès que le jeu s’ouvre"] },
                ClipboardKey => planet with { Verb = "Ouvrir", Details = ["Rien de copié pour l’instant"] },
                "clean" => planet with { Verb = "Ouvrir", Description = "Montre ce qui remplit ton disque" },
                _ => planet with
                {
                    Verb = "Configurer", Description = "Choisis ce qu’elle doit ouvrir",
                    Details = planet.Key == Assignment.BuildKey ? [$"Tape « {planet.Key} = » suivi du dossier de ton projet", "Entrée le compilera, et les erreurs s’afficheront ici", "« scenarios » ouvre le fichier, pour choisir la commande"] : [$"Tape « {planet.Key} = » suivi d’une appli, d’un fichier ou d’un site", $"« {planet.Key} + » en ajoute un autre", "« scenarios » ouvre le fichier, pour les scripts et le reste"]
                }
            };
            _actions[command.Id] = fixedAction ?? (planet.Key == "clean" ? new CommandAction.Storage() : new CommandAction.NotConfigured());
            planets.Add(command);
        }
        Planets = planets;
        var extras = scenarios.Where(s => byKey.ContainsKey(s.Key)).Select(Add).ToList();
        foreach (var (command, action) in SystemCommands.All)
        {
            // Un scénario personnel qui porte la même clé passe avant.
            if (byKey.ContainsKey(command.Key)) continue;
            _actions[command.Id] = action;
            extras.Add(command);
        }
        Extras = extras;
    }

    public IReadOnlyList<LauncherCommand> Planets { get; }
    public IReadOnlyList<LauncherCommand> Extras { get; }

    public CommandAction ActionOf(LauncherCommand command)
    {
        if (command.IsAssignment)
        {
            var (sign, rest) = (command.Id[LauncherCommand.AssignPrefix.Length], command.Id[(LauncherCommand.AssignPrefix.Length + 1)..]);
            var colon = rest.IndexOf(':');
            var target = rest[(colon + 1)..];
            var kind = target[0] switch { Assignment.TextMark => AssignKind.Text, Assignment.BuildMark => AssignKind.Build, _ => AssignKind.Open };
            return new CommandAction.Assign(rest[..colon], command.Name, kind == AssignKind.Open ? target : target[1..], sign == '+', kind);
        }
        if (command.IsNote) return new CommandAction.Note(command.Id[LauncherCommand.NotePrefix.Length..]);
        if (command.IsVolume)
        {
            var level = command.Id[LauncherCommand.VolumePrefix.Length..];
            return level == LauncherCommand.Mute ? new CommandAction.Volume(null, false)
                : new CommandAction.Volume(int.Parse(level, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture), level[0] is '+' or '-');
        }
        if (command.IsClosing)
            return new CommandAction.CloseWindows(command.Id[LauncherCommand.ClosePrefix.Length..].Split(',').Select(w => nint.Parse(w, CultureInfo.InvariantCulture)).ToList());
        if (command.IsApp) return new CommandAction.Open(command.Id[LauncherCommand.AppPrefix.Length..]);
        if (command.IsFile) return new CommandAction.Open(command.Id[LauncherCommand.FilePrefix.Length..]);
        if (command.IsWindow) return new CommandAction.SwitchTo(nint.Parse(command.Id.AsSpan(LauncherCommand.WindowPrefix.Length), CultureInfo.InvariantCulture));
        if (command.IsTerminal) return new CommandAction.Terminal(command.Id[LauncherCommand.TerminalPrefix.Length..]);
        if (command.IsPath) return new CommandAction.OpenPath(command.Id[LauncherCommand.PathPrefix.Length..]);
        if (command.IsRemote) return new CommandAction.RemoteDesktop(command.Id[LauncherCommand.RemotePrefix.Length..]);
        if (command.IsWeb) return new CommandAction.Browse(command.Id[LauncherCommand.WebPrefix.Length..]);
        return _actions.TryGetValue(command.Id, out var action) ? action : new CommandAction.NotConfigured();
    }

    /// <summary>Ce que Ctrl + C copie pour une ligne : un chemin, une adresse, un titre. Null s'il n'y a rien d'utile à copier.</summary>
    public string? TextOf(LauncherCommand command) => ActionOf(command) switch
    {
        CommandAction.Open open when command.IsApp || command.IsFile => open.Target,
        CommandAction.OpenPath path => path.Target,
        CommandAction.Terminal terminal => terminal.Line,
        CommandAction.Browse web => web.Address,
        CommandAction.RemoteDesktop remote => remote.Host,
        CommandAction.RunScenario run => run.Scenario.TextToCopy,
        CommandAction.SwitchTo => command.Name,
        _ => null
    };

    private LauncherCommand Add(Scenario scenario)
    {
        var command = scenario.ToCommand() with { Details = scenario.Steps.Select(Describe).ToList() };
        if (scenario.Steps is [BuildStep build])
        {
            _actions[command.Id] = new CommandAction.Build(build);
            return command with { Verb = "Compiler", IsAlone = true };
        }
        _actions[command.Id] = new CommandAction.RunScenario(scenario);
        return command;
    }

    private static string Describe(ScenarioStep step) => step switch
    {
        OpenStep open => $"Ouvrir {ShortName(open.Target)}",
        CloseStep close => $"Fermer {close.Process}",
        CopyStep copy => $"Copier {ClipboardHistory.Preview(copy.Text)}",
        BuildStep build => $"Compiler {build.Target}",
        ScriptStep { Confirm: true } script => $"Lancer {script.Path}, après confirmation",
        ScriptStep script => $"Lancer {script.Path}",
        _ => ""
    };

    /// <summary>« Spotify » pour un raccourci ou une appli du Store : leur chemin n'apprend rien.</summary>
    private static string ShortName(string target)
    {
        if (target.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase)) return target[(target.LastIndexOfAny(['!', '\\']) + 1)..];
        return target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? target[(target.LastIndexOf('\\') + 1)..^4] : target;
    }
}
