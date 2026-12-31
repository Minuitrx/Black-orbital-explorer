using System.Globalization;
using System.Text.RegularExpressions;

namespace BlackOrbital.Core;

/// <summary>Une erreur ou un avertissement donné par un compilateur.</summary>
/// <param name="File">Chemin entier du fichier, ou vide.</param>
/// <param name="Line">Ligne, ou 0.</param>
/// <param name="Code">Code comme « CS1002 », ou vide.</param>
public sealed record BuildProblem(bool IsError, string File, int Line, string Code, string Message);

/// <summary>Résultat d'une compilation, prêt à afficher dans sa planète.</summary>
/// <param name="At">Heure de départ.</param>
/// <param name="Tail">Dernières lignes écrites, montrées quand un échec n'a donné aucune erreur reconnue.</param>
public sealed record BuildReport(DateTime At, TimeSpan Took, int ExitCode, IReadOnlyList<BuildProblem> Problems, IReadOnlyList<string> Tail)
{
    /// <summary>Valeur de la ligne qui lance la compilation.</summary>
    public const string Start = "build:lancer";

    public int Errors => Problems.Count(p => p.IsError);

    /// <summary>Ce que montre la planète avant la première compilation.</summary>
    public static IReadOnlyList<PlanetItem> Ready(BuildStep step) => [new("Compiler maintenant", step.Command is null ? step.Target : $"{step.Command} · {step.Target}", "Compiler", Start)];

    public static IReadOnlyList<PlanetItem> Running(DateTime since) => [new("Compilation en cours…", $"Commencée à {since:HH:mm:ss}. Tu peux fermer : le résultat restera ici", "", "")];

    /// <summary>La compilation n'a pas pu commencer.</summary>
    public static BuildReport Impossible(DateTime at, string why) => new(at, TimeSpan.Zero, -1, [new(true, "", 0, "", why)], []);

    public IReadOnlyList<PlanetItem> ToItems()
    {
        int errors = Errors, warnings = Problems.Count - errors;
        var done = ExitCode == 0 && errors == 0;
        var title = done ? $"Réussie en {Lasting(Took)}" : errors > 0 ? Count(errors, "erreur") : $"Échec, code {ExitCode}";
        var details = new List<string> { $"À {At:HH:mm}" };
        if (!done && Took > TimeSpan.Zero) details.Add($"en {Lasting(Took)}");
        if (warnings > 0) details.Add(Count(warnings, "avertissement"));
        details.Add("Entrée recommence");
        var items = new List<PlanetItem> { new(title, string.Join(" · ", details), "Relancer", Start) };
        items.AddRange(Problems.OrderByDescending(p => p.IsError).Select(Row));
        if (!done && errors == 0) items.AddRange(Tail.Select(line => new PlanetItem(line, "Dernières lignes écrites", "", "") { Full = line }));
        return items;

        static string Count(int number, string word) => $"{number} {word}{(number > 1 ? "s" : "")}";
    }

    private static PlanetItem Row(BuildProblem problem)
    {
        var place = problem.File.Length == 0 ? "" : problem.File[(problem.File.LastIndexOfAny(['\\', '/']) + 1)..] + (problem.Line > 0 ? $", ligne {problem.Line}" : "");
        string[] parts = [problem.IsError ? "" : "Avertissement", place, problem.Code];
        var message = problem.Message.Length == 0 ? problem.Code : problem.Message;
        return new(message, string.Join(" · ", parts.Where(p => p.Length > 0)), problem.File.Length > 0 ? "Ouvrir" : "", problem.File.Length > 0 ? $"{problem.File}|{problem.Line}" : "")
        {
            Aside = place.Length > 0 ? place : problem.Code,
            Full = string.Join('\n', new[] { problem.Code.Length > 0 ? $"{problem.Code} : {message}" : message, problem.File.Length > 0 ? problem.File + (problem.Line > 0 ? $"({problem.Line})" : "") : "" }.Where(l => l.Length > 0))
        };
    }

    private static string Lasting(TimeSpan time) => time.TotalMinutes >= 1 ? $"{(int)time.TotalMinutes} min {time.Seconds:00} s"
        : time.TotalSeconds >= 10 ? $"{time.TotalSeconds:0} s" : $"{time.TotalSeconds.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR"))} s";

    /// <summary>Vrai si ce chemin peut se compiler : un dossier, un projet .NET ou un script.</summary>
    public static bool CanBuild(string path) => path.EndsWith('\\') || Extension(path) is "" or ".sln" or ".slnx" or ".csproj" or ".ps1" or ".bat" or ".cmd";

    /// <summary>La commande habituelle pour ce projet, d'après les fichiers de son dossier. Null si rien n'est reconnu.</summary>
    /// <param name="file">Fichier visé, ou null pour le dossier entier.</param>
    /// <param name="names">Noms des fichiers du dossier.</param>
    public static string? CommandFor(string? file, IReadOnlyCollection<string> names)
    {
        const string dotnet = "dotnet build --nologo -v quiet";
        if (file is not null)
        {
            var quoted = $"'{file.Replace("'", "''").Replace("’", "’’")}'";
            return Extension(file) switch { ".sln" or ".slnx" or ".csproj" => $"{dotnet} {quoted}", ".ps1" or ".bat" or ".cmd" => $"& (Join-Path . {quoted})", _ => null };
        }
        // Un script de compilation écrit exprès passe avant tout.
        if (Has("build.ps1")) return @".\build.ps1";
        if (Has("build.bat")) return @".\build.bat";
        if (Has("build.cmd")) return @".\build.cmd";
        if (names.Any(n => Extension(n) is ".sln" or ".slnx" or ".csproj")) return dotnet;
        if (Has("gradlew.bat")) return @".\gradlew.bat build --console=plain";
        if (Has("pom.xml")) return "mvn --batch-mode package";
        if (Has("Cargo.toml")) return "cargo build";
        if (Has("package.json")) return "npm run build";
        if (Has("platformio.ini")) return "pio run";
        if (Has("CMakeLists.txt")) return "cmake --build build";
        return Has("Makefile") ? "make" : null;

        bool Has(string name) => names.Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    private static string Extension(string path)
    {
        var name = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? "" : name[dot..].ToLowerInvariant();
    }
}

/// <summary>Lit la sortie d'un compilateur au fil de l'eau : MSBuild, TypeScript, GCC, Clang, Java, Kotlin et Rust.</summary>
/// <param name="folder">Dossier du projet, pour compléter les chemins courts.</param>
public sealed partial class BuildReader(string folder)
{
    private const int MaxProblems = 300, MaxTail = 12;
    private readonly List<BuildProblem> _problems = [];
    private readonly HashSet<BuildProblem> _seen = [];
    private readonly Queue<string> _tail = new();
    private readonly Lock _gate = new();
    private BuildProblem? _waiting; // Rust donne l'emplacement sur la ligne suivante

    /// <summary>Peut être appelé depuis deux fils : la sortie normale et celle des erreurs.</summary>
    public void Add(string? line)
    {
        if (line is null) return;
        line = Colors().Replace(line, "").TrimEnd();
        if (line.Length is 0 or > 4000) return;
        lock (_gate)
        {
            _tail.Enqueue(line.Trim());
            if (_tail.Count > MaxTail) _tail.Dequeue();
            if (_waiting is { } waiting)
            {
                if (RustPlace().Match(line) is { Success: true } place)
                {
                    Keep(waiting with { File = Full(place.Groups["file"].Value), Line = Number(place) });
                    _waiting = null;
                    return;
                }
                if (Rust().IsMatch(line) || Classic().IsMatch(line)) Flush();
            }
            if (Classic().Match(line) is { Success: true } classic) Keep(Read(classic));
            else if (Unix().Match(line) is { Success: true } unix) Keep(Read(unix));
            else if (Kotlin().Match(line) is { Success: true } kotlin) Keep(new(kotlin.Groups["kind"].Value == "e", Full(kotlin.Groups["file"].Value), Number(kotlin), "", kotlin.Groups["text"].Value.Trim()));
            else if (NoLine().Match(line) is { Success: true } general) Keep(Read(general));
            else if (Rust().Match(line) is { Success: true } rust) _waiting = new(rust.Groups["kind"].Value == "error", "", 0, rust.Groups["code"].Value, rust.Groups["text"].Value.Trim());
        }
    }

    public BuildReport Finish(DateTime at, TimeSpan took, int exitCode)
    {
        lock (_gate)
        {
            Flush();
            return new(at, took, exitCode, [.. _problems], [.. _tail]);
        }
    }

    private void Flush()
    {
        if (_waiting is { } waiting) Keep(waiting);
        _waiting = null;
    }

    // Un compilateur répète souvent ses erreurs dans son résumé.
    private void Keep(BuildProblem problem)
    {
        if (_problems.Count < MaxProblems && _seen.Add(problem)) _problems.Add(problem);
    }

    private BuildProblem Read(Match match)
    {
        var file = match.Groups["file"].Value.Trim();
        var kind = match.Groups["kind"].Value;
        var isPath = file.AsSpan().IndexOfAny('\\', '/', '.') >= 0; // « MSBUILD » et « CSC » ne sont pas des fichiers
        return new(!kind.StartsWith("warn", StringComparison.OrdinalIgnoreCase) && !kind.StartsWith("avert", StringComparison.OrdinalIgnoreCase), isPath ? Full(file) : "", Number(match), match.Groups["code"].Value, match.Groups["text"].Value.Trim());
    }

    private static int Number(Match match) => int.TryParse(match.Groups["line"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var line) ? line : 0;

    private string Full(string file)
    {
        file = file.Replace('/', '\\');
        if (file.StartsWith(@"\\?\", StringComparison.Ordinal)) file = file[4..];
        if (file.Length > 1 && file[1] == ':' || file.StartsWith('\\')) return file;
        if (file.StartsWith(@".\", StringComparison.Ordinal)) file = file[2..];
        return $"{folder.TrimEnd('\\')}\\{file}";
    }

    [GeneratedRegex(@"\x1B\[[0-9;?]*[A-Za-z]", RegexOptions.CultureInvariant)]
    private static partial Regex Colors();

    // C:\app\Program.cs(12,5): error CS1002: ; attendu [C:\app\app.csproj]
    [GeneratedRegex(@"^\s*(?<file>\S.*?)\((?<line>\d+)(,\d+)*\)\s*:\s*(?<kind>(fatal )?error|warning)\s+(?<code>[A-Z]+\d+)\s*:\s*(?<text>.*?)(\s+\[[^\[\]]+\])?$", RegexOptions.CultureInvariant)]
    private static partial Regex Classic();

    // C:\app\app.csproj : error NU1101: paquet introuvable
    [GeneratedRegex(@"^\s*(?<file>\S.*?)\s*:\s+(?<kind>(fatal )?error|warning)\s+(?<code>[A-Z]+\d+)\s*:\s*(?<text>.*?)(\s+\[[^\[\]]+\])?$", RegexOptions.CultureInvariant)]
    private static partial Regex NoLine();

    // src/main.c:12:5: error: expected ';'
    [GeneratedRegex(@"^\s*(?<file>([A-Za-z]:)?[^:\s][^:]*):(?<line>\d+):(\d+:)?\s*(?<kind>(fatal )?error|warning|erreur( fatale)?|avertissement|attention)\s*:\s*(?<text>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Unix();

    // e: file:///C:/app/Main.kt:12:5 Unresolved reference
    [GeneratedRegex(@"^(?<kind>[ew]): (file:///)?(?<file>.+?\.kts?):(?<line>\d+)(:\d+)?:?\s+(?<text>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Kotlin();

    // error[E0425]: cannot find value `x`, puis « --> src\main.rs:4:5 »
    [GeneratedRegex(@"^(?<kind>error|warning)(\[(?<code>\w+)\])?: (?<text>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Rust();

    [GeneratedRegex(@"^\s*--> (?<file>.+?):(?<line>\d+):\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex RustPlace();
}
