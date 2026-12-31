using BlackOrbital.Core;

namespace BlackOrbital.Tests;

public class BuildTests
{
    private static BuildReport Read(int code, params string[] lines)
    {
        var reader = new BuildReader(@"C:\projet");
        foreach (var line in lines) reader.Add(line);
        return reader.Finish(new(2027, 1, 3, 14, 5, 0), TimeSpan.FromSeconds(3.24), code);
    }

    [Theory]
    [InlineData(@"C:\projet\Program.cs(12,5): error CS1002: ; attendu [C:\projet\app.csproj]", true, @"C:\projet\Program.cs", 12, "CS1002", "; attendu")]
    [InlineData(@"  C:\Jeux (x86)\a.cs(3,1): warning CS0168: variable inutile [C:\a.csproj]", false, @"C:\Jeux (x86)\a.cs", 3, "CS0168", "variable inutile")]
    [InlineData("src/app.ts(4,9): error TS2322: Type 'string' is not assignable to type 'number'.", true, @"C:\projet\src\app.ts", 4, "TS2322", "Type 'string' is not assignable to type 'number'.")]
    [InlineData(@"C:\projet\app.csproj : error NU1101: Paquet introuvable [C:\projet\app.sln]", true, @"C:\projet\app.csproj", 0, "NU1101", "Paquet introuvable")]
    [InlineData("MSBUILD : error MSB1003: Aucun projet", true, "", 0, "MSB1003", "Aucun projet")]
    [InlineData("LINK : fatal error LNK1104: cannot open file 'a.lib'", true, "", 0, "LNK1104", "cannot open file 'a.lib'")]
    [InlineData("src/main.c:12:5: error: expected ';' before 'return'", true, @"C:\projet\src\main.c", 12, "", "expected ';' before 'return'")]
    [InlineData("C:/projet/src/main.cpp:7:3: warning: unused variable", false, @"C:\projet\src\main.cpp", 7, "", "unused variable")]
    [InlineData(@"C:\projet\src\Main.java:9: error: ';' expected", true, @"C:\projet\src\Main.java", 9, "", "';' expected")]
    [InlineData(@"C:\projet\src\Main.java:9: erreur: ';' attendu", true, @"C:\projet\src\Main.java", 9, "", "';' attendu")]
    [InlineData("e: file:///C:/projet/Main.kt:12:5 Unresolved reference: x", true, @"C:\projet\Main.kt", 12, "", "Unresolved reference: x")]
    [InlineData("\e[31msrc/main.c:1:2: error: rouge\e[0m", true, @"C:\projet\src\main.c", 1, "", "rouge")]
    public void Une_erreur_est_lue_quel_que_soit_le_compilateur(string line, bool isError, string file, int number, string code, string message) =>
        Assert.Equal(new BuildProblem(isError, file, number, code, message), Assert.Single(Read(1, line).Problems));

    [Fact]
    public void Rust_donne_l_emplacement_sur_la_ligne_suivante()
    {
        var report = Read(101, "error[E0425]: cannot find value `x` in this scope", @" --> src\main.rs:4:5", "  |", "warning: unused import", "error: could not compile `app`");
        Assert.Equal(new BuildProblem(true, @"C:\projet\src\main.rs", 4, "E0425", "cannot find value `x` in this scope"), report.Problems[0]);
        Assert.Equal([true, false, true], report.Problems.Select(p => p.IsError));
    }

    [Theory]
    [InlineData("  Program.cs -> C:\\projet\\bin\\app.dll")]
    [InlineData("    0 Error(s)")]
    [InlineData("Build succeeded.")]
    [InlineData("Aucune erreur : tout va bien")]
    [InlineData("12:30:15: tout va bien")]
    [InlineData("")]
    [InlineData(null)]
    public void Une_ligne_ordinaire_n_est_pas_une_erreur(string? line) => Assert.Empty(Read(0, line!).Problems);

    [Fact]
    public void Le_resume_ne_compte_pas_deux_fois_la_meme_erreur()
    {
        const string line = @"C:\projet\a.cs(1,1): error CS0001: x [C:\projet\a.csproj]";
        Assert.Equal(1, Read(1, line, line).Errors);
    }

    [Fact]
    public void Les_erreurs_passent_avant_les_avertissements()
    {
        var items = Read(1, @"C:\projet\a.cs(1,1): warning CS0168: petit", @"C:\projet\b.cs(2,1): error CS1002: grave").ToItems();
        Assert.Equal(["1 erreur", "grave", "petit"], items.Select(i => i.Name));
        Assert.Equal("À 14:05 · en 3,2 s · 1 avertissement · Entrée recommence", items[0].Description);
        Assert.Equal(("b.cs, ligne 2 · CS1002", "Ouvrir", @"C:\projet\b.cs|2"), (items[1].Description, items[1].Action, items[1].Value));
        Assert.Equal(["", "b.cs, ligne 2", "a.cs, ligne 1"], items.Select(i => i.Aside));
        Assert.Equal("Avertissement · a.cs, ligne 1 · CS0168", items[2].Description);
        Assert.Equal("CS1002 : grave\nC:\\projet\\b.cs(2)", items[1].Full);
    }

    [Fact]
    public void Une_reussite_le_dit() => Assert.Equal("Réussie en 3,2 s", Assert.Single(Read(0, "Build succeeded.").ToItems()).Name);

    [Fact]
    public void Un_echec_sans_erreur_reconnue_montre_les_dernieres_lignes()
    {
        var items = Read(2, "npm ERR! missing script: build").ToItems();
        Assert.Equal(["Échec, code 2", "npm ERR! missing script: build"], items.Select(i => i.Name));
        Assert.Equal("", items[1].Value);
    }

    [Theory]
    [InlineData("dotnet build --nologo -v quiet", "app.csproj", "package.json")]
    [InlineData(@".\build.ps1", "app.sln", "Build.ps1")]
    [InlineData(@".\gradlew.bat build --console=plain", "gradlew.bat", "build.gradle")]
    [InlineData("cargo build", "Cargo.toml")]
    [InlineData("npm run build", "package.json")]
    [InlineData(null, "lisezmoi.txt")]
    public void La_commande_se_devine_d_apres_les_fichiers(string? expected, params string[] names) => Assert.Equal(expected, BuildReport.CommandFor(null, names));

    [Fact]
    public void Le_nom_d_un_fichier_ne_peut_pas_sortir_de_ses_guillemets()
    {
        Assert.Equal("dotnet build --nologo -v quiet 'l''appli.sln'", BuildReport.CommandFor("l'appli.sln", []));
        Assert.Equal("& (Join-Path . 'a’’; calc.ps1')", BuildReport.CommandFor("a’; calc.ps1", [])); // PowerShell lit ’ comme une apostrophe
        Assert.Null(BuildReport.CommandFor("photo.png", []));
    }

    [Fact]
    public void Un_projet_a_compiler_est_la_seule_etape()
    {
        const string head = "\"key\": \"build\", \"name\": \"P\", \"color\": \"#19FF8C\", \"glow\": \"#0077B3\"";
        Assert.Contains("seule étape", ScenarioFile.Parse($$"""[ { {{head}}, "steps": [ { "action": "build", "target": "C:\\p" }, { "action": "open", "target": "a" } ] } ]""").Errors[0]);
        var scenario = Assert.Single(ScenarioFile.Parse($$"""[ { {{head}}, "steps": [ { "action": "build", "target": "C:\\p", "command": "make" } ] } ]""").Scenarios);
        var catalog = new CommandCatalog([scenario]);
        var planet = catalog.Planets.Single(p => p.Key == "build");
        Assert.Equal(new CommandAction.Build(new(@"C:\p", "make")), catalog.ActionOf(planet));
        Assert.Equal("Compiler", planet.Verb);
    }

    [Fact]
    public void La_planete_compile_un_dossier_et_ouvre_le_reste()
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras);
        var offers = engine.Search(@"build = C:\Projets\Robot").Select(r => (CommandAction.Assign)catalog.ActionOf(r.Command)).ToList();
        Assert.Equal([AssignKind.Build, AssignKind.Open], offers.Select(o => o.Kind));
        Assert.Equal((@"C:\Projets\Robot", @"Compiler C:\Projets\Robot"), (offers[0].Target, offers[0].Summary));
        Assert.Equal(AssignKind.Open, ((CommandAction.Assign)catalog.ActionOf(Assert.Single(engine.Search(@"meta = C:\Projets\Robot")).Command)).Kind);

        var read = ScenarioFile.Parse(Assignment.Write("[]", offers[0])!).Scenarios;
        Assert.Equal(new BuildStep(@"C:\Projets\Robot"), Assert.Single(read[0].Steps));

        // Rien ne s'ajoute à un projet à compiler : « build + » n'a pas de sens ici.
        catalog = new(read);
        engine = new(catalog.Planets, usage, catalog.Extras);
        Assert.DoesNotContain(engine.Search(@"build + C:\autre"), r => r.Command.IsAssignment);
    }
}

public class BuildNoiseTests
{
    [Fact]
    public void Aucune_ligne_de_compilateur_ne_plante_ni_ne_bloque()
    {
        string[] pieces = ["error", "warning", ":", "(", ")", "12", ",5", " ", "C:\\a", "\\", "/", "src", ".cs", ".kt", "e: ", "file:///", " --> ", "CS1002", "[", "]", "\e[31m", "\e[", "fatal ", "a", "é", "🚀", "\uD83D", "\t", "|", "99999999999", "erreur", "`x`", "..", "\\\\?\\"];
        var random = new Random(20270103);
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        for (var i = 0; i < 2000; i++)
        {
            var reader = new BuildReader(@"C:\p");
            var lines = Enumerable.Range(0, 12).Select(_ => string.Concat(Enumerable.Range(0, random.Next(0, 14)).Select(_ => pieces[random.Next(pieces.Length)]))).ToList();
            foreach (var line in lines) reader.Add(line);
            var items = reader.Finish(DateTime.UnixEpoch, TimeSpan.FromSeconds(i), i % 3).ToItems();
            Assert.Equal(BuildReport.Start, items[0].Value);
            Assert.All(items, item => Assert.NotNull(item.Name));
        }
        // Une ligne très longue faite pour ralentir les expressions régulières.
        foreach (var unit in new[] { "(", "a:", " : error ", "(1", "error ", " --> a:1", "a(1): " })
        {
            var reader = new BuildReader(@"C:\p");
            reader.Add(string.Concat(Enumerable.Repeat(unit, 3900 / unit.Length)));
        }
        Assert.True(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds < 20, "La lecture d'une compilation est trop lente.");
    }
}

public class HiddenNameTests
{
    [Theory]
    [InlineData("mode", "Couleurs de Windows", "mode sombre")]
    [InlineData("eventvwr", "Observateur d’événements", "eventvwr")]
    [InlineData("son", "Son", "")] // le nom affiché suffit
    [InlineData("couleurs", "Couleurs de Windows", "")]
    public void Une_ligne_dit_par_quel_autre_nom_elle_a_ete_trouvee(string typed, string name, string aside)
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var session = new LauncherSession(new SearchEngine(catalog.Planets, usage, catalog.Extras), usage);
        session.Show();
        session.Type(typed);
        Assert.Equal(aside, session.Rows.Single(r => r.Name == name).Aside);
    }
}

public class PlainRequestTests
{
    [Theory]
    [InlineData("mon pc est lent", "taches")]
    [InlineData("combien il me reste de place", "clean")]
    [InlineData("connexion internet", "wifi")]
    [InlineData("je n'ai plus internet", "wifi")]
    [InlineData("desinstaller un programme", "applis")]
    public void Un_probleme_dit_simplement_mene_au_bon_outil(string typed, string key) => Assert.Equal(key, Session(typed).Results[0].Command.Key);

    [Theory]
    [InlineData("quel est mon dns")]
    [InlineData("ma passerelle")]
    public void Les_adresses_du_pc_se_demandent_par_leur_nom(string typed) => Assert.Contains(Phrases.Read(typed), m => m.Query == "ip");

    [Fact]
    public void Tuer_une_appli_demande_seulement_sa_fermeture()
    {
        var session = Session("tue bloc", LauncherCommand.ForWindow(12, "Sans titre - Bloc-notes", "notepad.exe"));
        Assert.IsType<CommandAction.CloseWindows>(new CommandCatalog([]).ActionOf(session.Results[0].Command));
    }

    [Fact]
    public void Une_fete_accepte_son_annee()
    {
        Assert.Equal("725 jours", QuickAnswers.Calendar("jours avant noel 2028", new(2026, 12, 31))![0].Name);
        Assert.Equal("87 jours", QuickAnswers.Calendar("jours avant paques 2027", new(2026, 12, 31))![0].Name);
        Assert.Null(QuickAnswers.Calendar("jours avant noel 9999", new(2026, 12, 31)));
    }

    private static LauncherSession Session(string typed, params LauncherCommand[] windows)
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras);
        engine.SetWindows(SearchList.From(windows));
        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type(typed);
        return session;
    }
}
