using BlackOrbital.Core;

namespace BlackOrbital.Tests;

internal sealed class FakeClock : TimeProvider
{
    public DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

public class CalculatorTests
{
    [Theory]
    [InlineData("45*1.2", "54")]
    [InlineData("45 x 1,2", "54")]
    [InlineData("0.1+0.2", "0.3")]
    [InlineData("2+3*4", "14")]
    [InlineData("(2+3)*-4", "-20")]
    [InlineData("10/4", "2.5")]
    [InlineData("8-3-2", "3")]
    [InlineData("20% de 150", "30")]
    [InlineData("150+20%", "180")]
    [InlineData("150 - 20%", "120")]
    [InlineData("100+10%+10%", "121")]
    [InlineData("50%*8", "4")]
    [InlineData("10+50%*4", "12")]
    [InlineData("(10+20%)+1", "13")]
    [InlineData("2^10", "1024")]
    [InlineData("-2^2", "-4")]
    [InlineData("2^-1", "0.5")]
    [InlineData("2^3^2", "512")]
    public void Calcule(string input, string expected)
    {
        Assert.True(Calculator.TryEvaluate(input, out var value));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("-5")]
    [InlineData("dev")]
    [InlineData("1/0")]
    [InlineData("(1+2")]
    [InlineData("1+")]
    [InlineData("1.2.3+1")]
    [InlineData("20%")]
    [InlineData("%5+1")]
    [InlineData("2^0.5")]
    [InlineData("9^999")]
    [InlineData("0^-1")]
    [InlineData("2^99999999")]
    [InlineData("9999999999999999999999999999*99")]
    public void Refuse(string input) => Assert.False(Calculator.TryEvaluate(input, out _));

    [Fact]
    public void Refuse_une_saisie_demesuree() => Assert.False(Calculator.TryEvaluate(new string('(', 100_000), out _));

    [Fact]
    public void Formate_en_francais() => Assert.Equal("2,5", Calculator.Format(2.5m));
}

public class SearchTests
{
    private static readonly LauncherCommand[] Commands =
    [
        new("app:val", "val", "Valorant"),
        new("sc:dev", "dev", "Mode dev"),
        new("sc:focus", "focus", "Mode focus"),
        new("sc:clean", "clean", "Libérer de l’espace"),
        new("app:vsc", "vsc", "Visual Studio Code"),
        new("app:dev", "devtools", "Dev Tools")
    ];

    private static string? Best(string q, UsageTracker? usage = null) =>
        new SearchEngine(Commands, usage ?? new UsageTracker(new FakeClock())).Search(q).FirstOrDefault()?.Command.Id;

    [Theory]
    [InlineData("val", "app:val")]
    [InlineData("LIBERER", "sc:clean")]
    [InlineData("espace", "sc:clean")]
    [InlineData("vlrt", "app:val")]
    [InlineData("studio", "app:vsc")]
    [InlineData("l'espace", "sc:clean")]
    [InlineData("Libérer de l'espace", "sc:clean")]
    public void Trouve(string q, string id) => Assert.Equal(id, Best(q));

    [Fact]
    public void Ne_trouve_rien_pour_une_saisie_absurde() => Assert.Null(Best("zzzz"));

    [Theory]
    [InlineData('\uD83D')]
    [InlineData('\uDE80')]
    public void Une_moitie_d_emoji_ne_plante_pas(char half)
    {
        Assert.Null(Best(half.ToString()));
        Assert.Null(Best("val" + half));
    }

    [Fact]
    public void L_usage_departage()
    {
        var usage = new UsageTracker(new FakeClock());
        for (var i = 0; i < 5; i++) usage.Record("sc:focus");
        Assert.Equal("sc:focus", Best("mode", usage));
        Assert.Equal("sc:dev", Best("mode"));
    }

    [Fact]
    public void Le_raccourci_exact_gagne_sur_l_usage()
    {
        var usage = new UsageTracker(new FakeClock());
        for (var i = 0; i < 100; i++) usage.Record("app:dev");
        Assert.Equal("sc:dev", Best("dev", usage));
    }
}

public class UsageTests
{
    [Fact]
    public void Le_poids_est_divise_par_deux_en_deux_semaines()
    {
        var clock = new FakeClock();
        var usage = new UsageTracker(clock);
        usage.Record("a");
        clock.Now = clock.Now.AddDays(14);
        Assert.Equal(0.5, usage.WeightOf("a"), 6);
    }

    [Fact]
    public void La_planete_grossit_avec_une_limite()
    {
        var usage = new UsageTracker(new FakeClock());
        var before = usage.PlanetSize("a");
        for (var i = 0; i < 500; i++) usage.Record("a");
        Assert.InRange(usage.PlanetSize("a"), before + 0.09, 0.43);
    }

    [Fact]
    public void Survit_a_l_enregistrement()
    {
        var clock = new FakeClock();
        var usage = new UsageTracker(clock);
        usage.Record("a");
        Assert.Equal(1, UsageTracker.FromJson(usage.ToJson(), clock).WeightOf("a"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ cassé")]
    [InlineData("{\"a\":null}")]
    public void Un_fichier_abime_donne_un_historique_vide(string? json) =>
        Assert.Equal(0, UsageTracker.FromJson(json, new FakeClock()).WeightOf("a"));
}

public class ClipboardTests
{
    [Fact]
    public void Garde_le_plus_recent_sans_doublon()
    {
        var clip = new ClipboardHistory(2);
        clip.Add("a"); clip.Add("b"); clip.Add("a"); clip.Add("c");
        Assert.Equal(["c", "a"], clip.Items);
    }

    [Fact]
    public void Ignore_un_mot_de_passe_marque_comme_exclu()
    {
        var clip = new ClipboardHistory();
        Assert.False(clip.Add("secret", excluded: true));
        Assert.Empty(clip.Items);
    }
}

public class GameGuardTests
{
    [Theory]
    [InlineData("League of Legends")]
    [InlineData("League of Legends.exe")]
    [InlineData(@"C:\Riot Games\League of Legends\League of Legends.exe")]
    [InlineData("C:/Riot Games/League of Legends/League of Legends.exe")]
    [InlineData("  \"league of legends.EXE\" ")]
    public void Un_jeu_se_reconnait_quelle_que_soit_sa_forme_dans_les_reglages(string written)
    {
        var guard = new GameGuard([.. GameGuard.Defaults, written, "", " ", "!"]);
        Assert.True(guard.ShouldSleep(["League of Legends.exe"]));
        Assert.True(guard.ShouldSleep(["VALORANT.exe"]));
        Assert.False(guard.ShouldSleep(["explorer.exe", "League"]));
        Assert.True(guard.Mentions("Start-Process \"C:\\jeux\\League of Legends.exe\" -Verb runas"));
        Assert.False(guard.Mentions("echo League of nations"));
        Assert.False(guard.Mentions(""));
        Assert.False(guard.Mentions("!"));
    }

    [Theory]
    [InlineData("valorant-win64-shipping.exe", true)]
    [InlineData("VALORANT", true)]
    [InlineData("explorer", false)]
    public void Dort_quand_un_jeu_tourne(string process, bool sleeps) =>
        Assert.Equal(sleeps, new GameGuard(GameGuard.Defaults).ShouldSleep(["svchost", process]));
}

public class ScenarioTests
{
    private static string One(string steps, string key = "dev") =>
        $$"""[{"key":"{{key}}","name":"N","description":"","color":"#19FF8C","glow":"#0077B3","steps":[{{steps}}]}]""";

    [Fact]
    public void L_exemple_fourni_est_valide()
    {
        var result = ScenarioFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenarios.example.json")));
        Assert.Empty(result.Errors);
        Assert.Equal(2, result.Scenarios.Count);
        Assert.Equal(new OpenStep("code"), result.Scenarios[0].Steps[0]);
    }

    [Fact]
    public void Un_script_demande_confirmation_par_defaut()
    {
        var result = ScenarioFile.Parse(One("""{"action":"script","path":"a.ps1"}"""));
        Assert.True(Assert.IsType<ScriptStep>(result.Scenarios[0].Steps[0]).Confirm);
    }

    [Theory]
    [InlineData("""{"action":"script","path":"virus.exe"}""")]
    [InlineData("""{"action":"open","target":"http://exemple.fr"}""")]
    [InlineData("""{"action":"format"}""")]
    [InlineData("null")]
    [InlineData("")]
    public void Refuse_une_etape_dangereuse_ou_vide(string step)
    {
        var result = ScenarioFile.Parse(One(step));
        Assert.Empty(result.Scenarios);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("""{"action":"opne","target":"wt"}""")]
    [InlineData("""{"action":"open","target":5}""")]
    public void Un_scenario_fautif_ne_supprime_pas_les_autres(string badStep)
    {
        var good = One("""{"action":"open","target":"wt"}""")[1..^1];
        var bad = One(badStep, "focus")[1..^1];
        var result = ScenarioFile.Parse($"[{bad},{good}]");
        Assert.Equal("dev", Assert.Single(result.Scenarios).Key);
        Assert.StartsWith("Scénario 1 ignoré", Assert.Single(result.Errors));
    }

    [Fact]
    public void Une_description_absente_devient_vide()
    {
        var json = One("""{"action":"open","target":"wt"}""").Replace("\"description\":\"\",", "");
        Assert.DoesNotContain("description", json);
        Assert.Equal("", Assert.Single(ScenarioFile.Parse(json).Scenarios).ToCommand().Description);
    }

    [Fact]
    public void Accepte_commentaires_et_virgule_finale()
    {
        var good = One("""{"action":"open","target":"wt"}""")[1..^1];
        Assert.Single(ScenarioFile.Parse($"[ // mes scénarios\n{good}, ]").Scenarios);
    }

    [Fact]
    public void Refuse_un_fichier_qui_n_est_pas_une_liste() => Assert.Single(ScenarioFile.Parse("{}").Errors);

    [Fact]
    public void Signale_un_fichier_illisible() => Assert.Single(ScenarioFile.Parse("{ cassé").Errors);

    [Fact]
    public void Refuse_un_raccourci_en_double()
    {
        var a = One("""{"action":"open","target":"wt"}""")[1..^1];
        var result = ScenarioFile.Parse($"[{a},{a}]");
        Assert.Single(result.Scenarios);
        Assert.Single(result.Errors);
    }
}

public class SessionTests
{
    private readonly UsageTracker _usage = new(new FakeClock());
    private readonly LauncherSession _session;

    public SessionTests() => _session = new LauncherSession(new SearchEngine(
        [new("a", "meta", "METACRAFT"), new("b", "val", "Valorant"), new("c", "dev", "Mode dev")], _usage), _usage);

    [Fact]
    public void Passe_de_l_orbite_a_l_horizon_puis_se_ferme()
    {
        Assert.Equal(SceneMode.Hidden, _session.Mode);
        _session.Show();
        Assert.Equal(SceneMode.Orbit, _session.Mode);
        _session.Type("dev");
        Assert.Equal(SceneMode.Horizon, _session.Mode);
        _session.Escape();
        Assert.Equal(SceneMode.Orbit, _session.Mode);
        _session.Escape();
        Assert.Equal(SceneMode.Hidden, _session.Mode);
    }

    [Fact]
    public void Entrer_dans_une_planete_ouvre_l_horizon()
    {
        _session.Show();
        _session.Enter();
        Assert.Equal(SceneMode.Horizon, _session.Mode);
    }

    [Fact]
    public void La_selection_tourne_en_boucle()
    {
        _session.Show();
        _session.Move(-1);
        Assert.Equal("dev", _session.Selected!.Key);
        _session.Move(1);
        Assert.Equal("meta", _session.Selected!.Key);
    }

    [Fact]
    public void Lancer_compte_l_usage_et_ferme()
    {
        _session.Show();
        _session.Type("val");
        Assert.Equal("val", _session.Launch()!.Key);
        Assert.Equal(1, _usage.WeightOf("b"));
        Assert.Equal(SceneMode.Hidden, _session.Mode);
    }

    [Theory]
    [InlineData("zzzz")]
    [InlineData("45*1.2")]
    public void Ne_lance_rien_par_erreur(string query)
    {
        _session.Show();
        _session.Type(query);
        Assert.Null(_session.Launch());
    }
}

public class RequestTests
{
    private static SearchEngine Engine()
    {
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, new UsageTracker(new FakeClock()), catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", @"C:\a\Spotify.lnk"), new("Les Sims 4", @"C:\a\Sims.lnk"), new("Calculatrice", @"C:\a\c.lnk")])));
        engine.SetFiles(SearchList.From([new(LauncherCommand.FilePrefix + @"C:\b\Lancer le serveur.bat", "", "Lancer le serveur.bat", "Documents")]));
        return engine;
    }

    [Theory]
    [InlineData("lance spotify", "Spotify")]
    [InlineData("Lancer Spotify", "Spotify")]
    [InlineData("ouvre spot", "Spotify")]
    [InlineData("démarre spotify", "Spotify")]
    [InlineData("demarre spotfy", "Spotify")]
    [InlineData("lance-moi spotify", "Spotify")]
    [InlineData("ouvre la calculatrice", "Calculatrice")]
    [InlineData("lance les sims", "Les Sims 4")]
    [InlineData("lance val", "Valorant")]
    [InlineData("lancer le serveur", "Lancer le serveur.bat")]
    [InlineData("ouvre github.com", "Ouvrir github.com")]
    [InlineData(@"ouvre C:\Windows\Temp", @"C:\Windows\Temp")]
    [InlineData("lance pierre feuille", "Chercher « lance pierre feuille »")]
    [InlineData("lance", "Journal du lanceur")]
    [InlineData("spotify", "Spotify")]
    public void Une_demande_en_toutes_lettres_trouve_la_meme_chose_que_le_nom(string query, string expected) =>
        Assert.Equal(expected, Engine().Search(query)[0].Command.Name);

    [Theory]
    [InlineData("lancement")]
    [InlineData("lance ")]
    [InlineData("ouvre-boite")]
    [InlineData("spotify lance")]
    public void Sans_verbe_en_tete_la_saisie_reste_entiere(string query) => Assert.Null(SearchEngine.TargetOf(query));

    [Fact]
    public void Les_lettres_du_nom_restent_en_valeur()
    {
        var session = new LauncherSession(Engine(), new UsageTracker(new FakeClock()));
        session.Show();
        session.Type("lance spot");
        Assert.Equal((0, 4), (session.Rows[0].Match.Start, session.Rows[0].Match.Length));
    }
}

public class WindowAndVolumeTests
{
    private readonly CommandCatalog _catalog = new([]);
    private readonly SearchEngine _engine;

    public WindowAndVolumeTests()
    {
        _engine = new(_catalog.Planets, new UsageTracker(new FakeClock()), _catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
        _engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", @"C:\a\Spotify.lnk")])));
        _engine.SetWindows(SearchList.From([LauncherCommand.ForWindow(11, "Daft Punk - One More Time", "Spotify"),
            LauncherCommand.ForWindow(12, "Impôts - Google Chrome", "chrome"), LauncherCommand.ForWindow(13, "GitHub - Google Chrome", "chrome")]));
    }

    private CommandAction Act(string query) => _catalog.ActionOf(_engine.Search(query)[0].Command);

    [Theory]
    [InlineData("ferme spotify", new[] { 11 })]
    [InlineData("quitte daft", new[] { 11 })]
    [InlineData("fermer impots", new[] { 12 })]
    [InlineData("ferme chrome", new[] { 13, 12 })]
    public void Fermer_trouve_les_fenetres_par_leur_titre_ou_leur_appli(string query, int[] windows) =>
        Assert.Equal(windows, Assert.IsType<CommandAction.CloseWindows>(Act(query)).Windows.Select(w => (int)w));

    [Fact]
    public void Plusieurs_fenetres_se_ferment_ensemble_ou_une_par_une()
    {
        var rows = _engine.Search("ferme chrome").Select(r => r.Command).ToList();
        Assert.Equal(["Les 2 fenêtres de chrome", "GitHub - Google Chrome", "Impôts - Google Chrome"], rows.Select(r => r.Name));
        Assert.All(rows, r => Assert.True(r is { Verb: "Fermer", IsCounted: false, IsPrivate: true }));
    }

    [Fact]
    public void Sans_fenetre_qui_repond_rien_ne_se_ferme()
    {
        Assert.DoesNotContain(_engine.Search("ferme zorglub"), r => r.Command.IsClosing);
        Assert.DoesNotContain(_engine.Search("spotify"), r => r.Command.IsClosing);
        Assert.True(_engine.Search("spotify")[0].Command.IsApp);
    }

    [Theory]
    [InlineData("volume 30", 30, false)]
    [InlineData("vol 5%", 5, false)]
    [InlineData("son à 80 %", 80, false)]
    [InlineData("volume +10", 10, true)]
    [InlineData("volume -5", -5, true)]
    [InlineData("volume 0", 0, false)]
    [InlineData("muet", null, false)]
    [InlineData("coupe le son", null, false)]
    [InlineData("volume", null, false)]
    public void Le_volume_se_regle_en_toutes_lettres(string query, int? percent, bool relative) =>
        Assert.Equal(new CommandAction.Volume(percent, relative), Act(query));

    [Theory]
    [InlineData("volume 101")]
    [InlineData("volume 999")]
    [InlineData("son")]
    [InlineData("volumes 30")]
    public void Un_volume_impossible_n_est_pas_propose(string query) => Assert.DoesNotContain(_engine.Search(query), r => r.Command.IsVolume);
}

public class DailyAnswersTests
{
    [Theory]
    [InlineData("#ff8a1f", "#FF8A1F", "rgb(255, 138, 31)", "hsl(29, 100%, 56%)")]
    [InlineData("#F80", "#FF8800", "rgb(255, 136, 0)", "hsl(32, 100%, 50%)")]
    [InlineData("rgb(255, 138, 31)", "#FF8A1F", "rgb(255, 138, 31)", "hsl(29, 100%, 56%)")]
    [InlineData("rgb 0 0 0", "#000000", "rgb(0, 0, 0)", "hsl(0, 0%, 0%)")]
    [InlineData("hsl(120, 100%, 25%)", "#008000", "rgb(0, 128, 0)", "hsl(120, 100%, 25%)")]
    [InlineData("hsl 240 100 50", "#0000FF", "rgb(0, 0, 255)", "hsl(240, 100%, 50%)")]
    public void Une_couleur_se_reecrit(string query, params string[] expected) => Assert.Equal(expected, QuickAnswers.For(query).Take(3).Select(r => r.Value));

    [Theory]
    [InlineData("#ff8")]
    [InlineData("#ff8a1")]
    [InlineData("rgb(256, 0, 0)")]
    [InlineData("hsl 361 0 0")]
    [InlineData("#zzzzzz")]
    public void Une_couleur_incomplete_ne_plante_pas(string query) => Assert.Equal(query == "#ff8", ColorAnswers.Read(query) is not null);

    [Fact]
    public void Le_contraste_suit_le_W3C()
    {
        Assert.Equal(21, ColorAnswers.Contrast(new(0, 0, 0), new(1, 1, 1)), 3);
        Assert.Equal("Texte noir", ColorAnswers.For("#19FF8C")![4].Name);
        Assert.Equal("Texte blanc", ColorAnswers.For("#0000ff")![4].Name);
    }

    [Theory]
    [InlineData("27 pouces en cm", "68,58 cm")]
    [InlineData("180 cm en pieds", "5,9055 pieds")]
    [InlineData("10 miles en km", "16,09 km")]
    [InlineData("70 kg en livres", "154,32 livres")]
    [InlineData("100 km/h en mph", "62,14 mph")]
    [InlineData("350 f en c", "176,67 °C")]
    [InlineData("-40 °c en °f", "-40 °F")]
    [InlineData("0 c en k", "273,15 K")]
    [InlineData("90 min en h", "1,5 h")]
    [InlineData("2 gallons en litres", "7,5708 L")]
    [InlineData("500 go en to", "0,5 To")]
    public void Une_mesure_se_convertit(string query, string expected) => Assert.Equal(expected, Assert.Single(QuickAnswers.For(query)).Value);

    [Theory]
    [InlineData("10 km en kg")]
    [InlineData("10 bananes")]
    [InlineData("10 km en zorgs")]
    [InlineData("99999999999999999999999999999 km en mm")]
    public void Une_conversion_impossible_ne_repond_pas(string query) => Assert.Empty(QuickAnswers.For(query));

    [Fact]
    public void Sans_unite_d_arrivee_les_plus_courantes_sont_donnees() =>
        Assert.Equal(["2,54 m", "254 cm", "0,0025 km", "8,3333 pieds", "0,0016 mile"], QuickAnswers.For("100 pouces").Select(r => r.Value));

    [Theory]
    [InlineData("heure tokyo", "20:30 à Tokyo", "8 h de plus")]
    [InlineData("heure à new york", "06:30 à New York", "6 h de moins")]
    [InlineData("heure new delhi", "17:00 à New Delhi", "4 h 30 de plus")]
    [InlineData("heure londres", "11:30 à Londres", "1 h de moins")]
    [InlineData("heure madrid", "12:30 à Madrid", "même heure")]
    [InlineData("heure reunion", "15:30 à La Réunion", "3 h de plus")]
    [InlineData("heure auckland", "00:30 à Auckland", "vendredi 1er janvier")]
    public void L_heure_d_une_ville_tient_compte_de_la_date(string query, string name, string description)
    {
        var row = QuickAnswers.TimeIn(query, new(2026, 12, 31, 12, 30, 0, TimeSpan.FromHours(1)), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"))![0];
        Assert.Equal(name, row.Name);
        Assert.Contains(description, row.Description);
    }

    [Fact]
    public void Toutes_les_villes_ont_un_fuseau_connu()
    {
        foreach (var letter in "abcdefghijklmnopqrstuvwxyz")
            foreach (var row in QuickAnswers.TimeIn($"heure {letter}", DateTimeOffset.UtcNow, TimeZoneInfo.Utc) ?? []) Assert.Matches(@"^\d\d:\d\d$", row.Value);
        Assert.Null(QuickAnswers.TimeIn("heure zorglub", DateTimeOffset.UtcNow, TimeZoneInfo.Utc));
        Assert.Null(QuickAnswers.TimeIn("heure", DateTimeOffset.UtcNow, TimeZoneInfo.Utc));
    }

    [Fact]
    public void Le_PC_se_decrit_et_se_copie_en_entier()
    {
        const long go = 1024L * 1024 * 1024;
        var rows = ComputerAnswers.Describe(new("TOUR", "moi", "Windows 11 Pro", "25H2 · 26200.1", TimeSpan.FromHours(50), 12 * go, 32 * go, "Ryzen 7", "RX 6800", "32.0.1", "", "", "C:", 100 * go, 1000 * go));
        Assert.Equal(["Windows 11 Pro", "Ryzen 7", "RX 6800", "12 Go sur 32 Go", "100 Go libres sur 1,0 To", "2 j 2 h", "TOUR", "moi", "Tout copier"], rows.Select(r => r.Name));
        Assert.Equal((.375f, .9f), (rows[3].Share, rows[4].Share));
        Assert.Contains("Processeur : Ryzen 7", rows[^1].Value);
        Assert.DoesNotContain("Tout copier", rows[^1].Value);
    }

    [Fact]
    public void Une_note_garde_son_texte_exact_et_reste_privee()
    {
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, new UsageTracker(new FakeClock()), catalog.Extras);
        var row = engine.Search("Note Rappeler Paul : 14h, salle É")[0].Command;
        Assert.Equal(new CommandAction.Note("Rappeler Paul : 14h, salle É"), catalog.ActionOf(row));
        Assert.True(row is { IsPrivate: true, IsCounted: false, Verb: "Noter" });
        Assert.Equal("notes", engine.Search("notes")[0].Command.Key);
        Assert.Null(DirectCommands.Note("note "));
        Assert.Null(DirectCommands.Note("note " + new string('x', QueryEditor.MaxLength)));
    }

    [Fact]
    public void L_horizon_prend_la_couleur_tapee_puis_rend_la_sienne()
    {
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(BuiltInCommands.All, usage), usage);
        var scene = new SceneAnimator(session, usage);
        session.Show();
        scene.Restart();
        session.Type("#00ff00");
        Assert.Equal("#00FF00", session.Rows[0].Color);
        while (scene.Advance(1920, 1080, 16, false)) { }
        var horizon = scene.Bodies.First(b => b.Hot > .9f);
        Assert.True(horizon.Color is { R: < .01f, G: > .99f, B: < .01f } && scene.Accent.G > .99f);
        Assert.All(scene.Bodies.Where(b => b.Hot < .1f && b.Index != SceneAnimator.CoreIndex), b => Assert.Equal(Rgb.Parse(scene.Planets[b.Index].Color), b.Color));
        session.Type("#050505"); // trop sombre pour porter le texte noir d'un bouton
        Assert.Equal(session.SelectedPlanet!.Color, session.Rows[0].Color);
        session.Escape();
        Assert.Null(session.Tint);
        while (scene.Advance(1920, 1080, 16, false)) { }
        Assert.Equal(Rgb.Parse(session.SelectedPlanet!.Color).G, scene.Bodies.First(b => b.Hot > .9f).Color.G, .01f);
    }
}

public class AdminToolsTests
{
    [Theory]
    [InlineData("racine(144)", "12")]
    [InlineData("√2*√2", "2")]
    [InlineData("sqrt 16 + 1", "5")]
    [InlineData("2*pi", "6,283185")]
    [InlineData("3²+4²", "25")]
    [InlineData("17 mod 5", "2")]
    [InlineData("-7 mod 3", "2")]
    [InlineData("log(1000)", "3")]
    [InlineData("ln(1)", "0")]
    [InlineData("abs(3-10)", "7")]
    [InlineData("arrondi(2,5)*3", "9")]
    public void Les_fonctions_se_calculent(string query, string expected)
    {
        Assert.True(Calculator.TryEvaluate(query, out var value));
        Assert.Equal(expected, Calculator.FormatForCopy(value));
    }

    [Theory]
    [InlineData("pi")]
    [InlineData("log")]
    [InlineData("log(0)")]
    [InlineData("ln(-1)")]
    [InlineData("racine(-1)")]
    [InlineData("5 mod 0")]
    [InlineData("mod 5")]
    [InlineData("spotify")]
    [InlineData("racineracine")]
    [InlineData("zorg(4)")]
    public void Un_mot_n_est_pas_un_calcul(string query) => Assert.False(Calculator.TryEvaluate(query, out _));

    [Fact]
    public void Un_evenement_donne_son_sens_et_la_commande()
    {
        var rows = QuickAnswers.For("event 4625");
        Assert.Equal("Échec d'ouverture de session", rows[0].Name);
        Assert.Contains("Sécurité", rows[0].Description);
        Assert.Equal("Get-WinEvent -FilterHashtable @{LogName='Security'; Id=4625} -MaxEvents 20 | Format-List TimeCreated, Message", rows[1].Value);
        Assert.Equal(["event 4740", "event 4800"], QuickAnswers.For("événement verrouille").Where(r => !r.Name.Contains("déver")).Select(r => r.Value));
        Assert.Empty(QuickAnswers.For("event 99999"));
        Assert.Empty(QuickAnswers.For("event zorglub"));
    }

    [Theory]
    [InlineData("S-1-5-18", "Système")]
    [InlineData("sid s-1-5-32-544", "Administrateurs")]
    [InlineData("S-1-5-21-1-2-3-512", "Admins du domaine")]
    [InlineData("S-1-5-21-1111111111-2222222222-3333333333-1105", "Compte ou groupe créé ensuite, n° 1105")]
    [InlineData("sid tout le monde", "S-1-1-0")]
    [InlineData("sid krbtgt", "S-1-5-21-…-502")]
    public void Un_SID_se_lit_dans_les_deux_sens(string query, string expected) => Assert.Equal(expected, QuickAnswers.For(query)[0].Name);

    [Fact]
    public void Un_SID_inconnu_ne_repond_pas() => Assert.All(["S-1-5-99", "S-1-5-21-1-2-3-600", "S-1-5-21-1-2-3-9999999999", "sid zorglub"], q => Assert.Empty(QuickAnswers.For(q)));

    [Fact]
    public void Un_reseau_IPv6_se_decoupe()
    {
        var rows = QuickAnswers.For("2001:DB8:0:0:8:800:200C:417A/48").ToDictionary(r => r.Description, r => r.Name);
        Assert.Equal("2001:db8::/48", rows["Réseau"]);
        Assert.Equal("2001:db8:0:ffff:ffff:ffff:ffff:ffff", rows["Dernière adresse"]);
        Assert.Equal("2001:db8::8:800:200c:417a", rows["Écriture courte"]);
        Assert.Equal("2001:0db8:0000:0000:0008:0800:200c:417a", rows["Écriture complète"]);
        Assert.Equal("a.7.1.4.c.0.0.2.0.0.8.0.8.0.0.0.0.0.0.0.0.0.0.0.8.b.d.0.1.0.0.2.ip6.arpa", rows["Nom pour la résolution inversée (PTR)"]);
        Assert.Contains("65\u202f536 réseaux en /64", rows.Values);
    }

    [Theory]
    [InlineData("::1", "Boucle locale")]
    [InlineData("::", "Non définie")]
    [InlineData("fe80::1/64", "Lien local")]
    [InlineData("fd12:3456::1", "Locale unique")]
    [InlineData("ff02::1", "Multidiffusion")]
    [InlineData("2a00:1450:4007::8a", "Publique")]
    [InlineData("::ffff:10.0.0.1", "Adresse IPv4")]
    [InlineData("::/0", "Non définie")]
    [InlineData("::1/128", "Boucle locale")]
    public void Une_adresse_IPv6_a_un_type(string query, string expected) => Assert.StartsWith(expected, QuickAnswers.For(query)[^1].Name);

    [Theory]
    [InlineData("2001:db8::1/129")]
    [InlineData("1:2:3")]
    [InlineData("12:30")]
    [InlineData("1::2::3")]
    [InlineData("00:1a:2b:3c:4d")]
    [InlineData("001a2b3c4d5e")]
    public void Une_adresse_fausse_ne_repond_pas(string query) => Assert.Empty(QuickAnswers.For(query));

    [Theory]
    [InlineData("00:1a:2b:3c:4d:5e")]
    [InlineData("00-1A-2B-3C-4D-5E")]
    [InlineData("mac 001a2b3c4d5e")]
    [InlineData("001a.2b3c.4d5e")]
    public void Une_adresse_MAC_se_reecrit(string query) => Assert.Equal(
        ["00-1A-2B-3C-4D-5E", "00:1a:2b:3c:4d:5e", "001a.2b3c.4d5e", "001A2B3C4D5E", "fe80::21a:2bff:fe3c:4d5e", "Attribuée par le fabricant"], QuickAnswers.For(query).Select(r => r.Name));

    // Jeudi 31 décembre 2026, 12 h 30.
    [Theory]
    [InlineData("cron 0 3 * * 1", "À 3 h 00, le lundi", "2027-01-04 03:00", "2027-01-11 03:00")]
    [InlineData("cron */15 8-18 * * 1-5", "Toutes les 15 minutes, de 8 h 00 à 18 h 59, du lundi au vendredi", "2026-12-31 12:45", "2026-12-31 13:00")]
    [InlineData("cron 30 12 * * *", "À 12 h 30, tous les jours", "2027-01-01 12:30", "2027-01-02 12:30")]
    [InlineData("cron 0 */6 * * *", "Toutes les 6 heures", "2026-12-31 18:00", "2027-01-01 00:00")]
    [InlineData("cron 0 0 1,15 * *", "À 0 h 00, le 1er et 15 du mois", "2027-01-01 00:00", "2027-01-15 00:00")]
    [InlineData("cron 0 9 13 * fri", "À 9 h 00, le 13 du mois ou le vendredi", "2027-01-01 09:00", "2027-01-08 09:00")]
    [InlineData("cron 5 4 * jan,jul sun", "À 4 h 05, le dimanche, en janvier et juillet", "2027-01-03 04:05", "2027-01-10 04:05")]
    [InlineData("cron 0 5 * * 5-7", "À 5 h 00, du vendredi au dimanche", "2027-01-01 05:00", "2027-01-02 05:00")]
    [InlineData("cron 0 0 29 2 *", "À 0 h 00, le 29 du mois, en février", "2028-02-29 00:00", "2032-02-29 00:00")]
    [InlineData("cron @hourly", "Chaque heure pile", "2026-12-31 13:00", "2026-12-31 14:00")]
    [InlineData("cron * * * * *", "Chaque minute", "2026-12-31 12:31", "2026-12-31 12:32")]
    public void Une_planification_se_lit_et_se_projette(string query, string text, string first, string second)
    {
        var rows = CronAnswers.For(query, new(2026, 12, 31, 12, 30, 0))!;
        Assert.Equal([text, first, second], [rows[0].Name, rows[1].Value, rows[2].Value]);
    }

    [Fact]
    public void Une_planification_fausse_ne_repond_pas()
    {
        Assert.All(["cron", "cron 0 3 * *", "cron 60 * * * *", "cron 0 24 * * *", "cron */0 * * * *", "cron 5-2 * * * *", "cron 0 0 0 * *", "cron a b c d e", "cron @zorg", "cron 0 0 * foo *"],
            q => Assert.Null(CronAnswers.For(q, new(2026, 12, 31))));
        var never = Assert.Single(CronAnswers.For("cron 0 0 31 2 *", new(2026, 12, 31))!);
        Assert.Equal("Cette date n'arrive jamais", never.Description);
    }
}

public class ShortcutsAndTextsTests
{
    private static SearchEngine Engine(CommandCatalog catalog, WebSearch? web = null, string? copied = null) =>
        new(catalog.Planets, new UsageTracker(new FakeClock()), catalog.Extras, web, () => copied);

    [Theory]
    [InlineData("yt lofi & chill", "https://www.youtube.com/results?search_query=lofi%20%26%20chill", "Chercher « lofi & chill » sur YouTube")]
    [InlineData("GH black orbital", "https://github.com/search?type=repositories&q=black%20orbital", "Chercher « black orbital » sur GitHub")]
    [InlineData("wiki trou noir", "https://fr.wikipedia.org/w/index.php?search=trou%20noir", "Chercher « trou noir » sur Wikipédia")]
    public void Un_site_se_cherche_directement(string query, string address, string name)
    {
        var catalog = new CommandCatalog([]);
        var row = Engine(catalog, new(WebSearch.DefaultTemplate)).Search(query)[0].Command;
        Assert.Equal((name, new CommandAction.Browse(address)), (row.Name, catalog.ActionOf(row)));
        Assert.True(row.IsPrivate);
    }

    [Theory]
    [InlineData("yt")]
    [InlineData("yt ")]
    [InlineData("ytlofi")]
    [InlineData("zorg lofi")]
    public void Sans_site_connu_rien_de_special(string query) => Assert.Null(new WebSearch(WebSearch.DefaultTemplate).OnSite(query));

    [Fact]
    public void Tous_les_sites_d_origine_sont_valides() => Assert.All(WebSearch.DefaultSites, s => Assert.True(WebSearch.IsValid(s.Template)));

    [Fact]
    public void Les_reglages_completent_les_sites()
    {
        var settings = LauncherSettings.Parse("""{ "sites": { "mdn": "https://developer.mozilla.org/fr/search?q={0}", "so": "", "YT": "https://yt.example/?q={0}" } }""");
        Assert.Null(settings.Warning);
        var web = new WebSearch(settings.Search, settings.Sites);
        Assert.Equal("Chercher « flex » sur developer.mozilla.org", web.OnSite("mdn flex")!.Name);
        Assert.Null(web.OnSite("so flex"));
        Assert.Equal("web:https://yt.example/?q=flex", web.OnSite("yt flex")!.Id);
        Assert.NotNull(web.OnSite("gh flex"));
        Assert.Null(new WebSearch("", settings.Sites).OnSite("gh flex")); // recherche web désactivée

        var wrong = LauncherSettings.Parse("""{ "sites": { "a": "http://a.fr/{0}", "b": "https://b.fr/{0}" } }""");
        Assert.Contains("« a »", wrong.Warning);
        Assert.NotNull(new WebSearch(wrong.Search, wrong.Sites).OnSite("b x"));
        Assert.Equal(settings.Sites, settings.Update("""{ "sites": { "a": "nul" } }""").Sites);
        Assert.Null(LauncherSettings.Parse(LauncherSettings.DefaultJson).Warning);
    }

    [Fact]
    public void Un_texte_tout_pret_s_enregistre_puis_se_copie()
    {
        var catalog = new CommandCatalog([]);
        var row = Engine(catalog).Search("sign = \"Cordialement, l'équipe\"")[0].Command;
        Assert.Equal(("Cordialement, l'équipe", "Associer", "« sign » copiera ce texte"), (row.Name, row.Verb, row.Description));
        var change = Assert.IsType<CommandAction.Assign>(catalog.ActionOf(row));
        Assert.Equal(new("sign", "Cordialement, l'équipe", "Cordialement, l'équipe", false, AssignKind.Text), change);

        var json = Assignment.Write("[]", change)!;
        var loaded = ScenarioFile.Parse(json);
        Assert.Empty(loaded.Errors);
        catalog = new(loaded.Scenarios);
        var command = Engine(catalog).Search("sign")[0].Command;
        Assert.Equal(("Copier", "Copie Cordialement, l'équipe"), (command.Verb, command.Description));
        Assert.Equal("Cordialement, l'équipe", catalog.TextOf(command));

        // « + » ajoute une ligne.
        var more = Assert.IsType<CommandAction.Assign>(catalog.ActionOf(Engine(catalog).Search("sign + « 01 02 »")[0].Command));
        var scenario = Assert.Single(ScenarioFile.Parse(Assignment.Write(json, more)!).Scenarios);
        Assert.Equal("Cordialement, l'équipe\r\n01 02", scenario.TextToCopy);
        Assert.True(scenario.IsText);
    }

    [Fact]
    public void Le_dernier_texte_copie_devient_un_texte_tout_pret()
    {
        var catalog = new CommandCatalog([]);
        var text = "Bonjour,\r\n\r\nTon ticket est \"clos\".";
        var change = Assert.IsType<CommandAction.Assign>(catalog.ActionOf(Engine(catalog, copied: text).Search("clos = clip")[0].Command));
        Assert.Equal((text, true), (change.Target, change.Kind == AssignKind.Text));
        Assert.Equal(text, Assert.Single(ScenarioFile.Parse(Assignment.Write("[]", change)!).Scenarios).TextToCopy);
        Assert.Empty(Engine(catalog).Search("clos = clip"));
    }

    [Fact]
    public void Un_scenario_peut_copier_et_ouvrir()
    {
        var loaded = ScenarioFile.Parse("""[{ "key": "mail", "name": "Mail", "color": "#19FF8C", "glow": "#19FF8C", "steps": [ { "action": "copy", "text": "a" }, { "action": "open", "target": "https://mail.example" } ] }, { "key": "vide", "name": "Vide", "color": "#19FF8C", "glow": "#19FF8C", "steps": [ { "action": "copy", "text": "" } ] }]""");
        Assert.Contains("« text » est vide", Assert.Single(loaded.Errors));
        var scenario = Assert.Single(loaded.Scenarios);
        Assert.Equal(("a", false), (scenario.TextToCopy, scenario.IsText));
        Assert.Equal(["Copier a", "Ouvrir https://mail.example"], new CommandCatalog(loaded.Scenarios).Extras.First(c => c.Key == "mail").Details!);
    }

    [Theory]
    [InlineData("hash C:\\iso\\win 11.iso", "(Get-FileHash -LiteralPath 'C:\\iso\\win 11.iso').Hash", "win 11.iso")]
    [InlineData("hash \"C:\\l'été.zip\"", "(Get-FileHash -LiteralPath 'C:\\l''été.zip').Hash", "l'été.zip")]
    [InlineData("hash C:\\a’;calc’.zip", "(Get-FileHash -LiteralPath 'C:\\a’’;calc’’.zip').Hash", "a’;calc’.zip")]
    [InlineData("hash %temp%\\a.zip", "(Get-FileHash -LiteralPath ([Environment]::ExpandEnvironmentVariables('%temp%\\a.zip'))).Hash", "a.zip")]
    public void L_empreinte_d_un_fichier_passe_par_PowerShell(string query, string line, string file)
    {
        var command = DirectCommands.Hash(query)!;
        Assert.Equal((LauncherCommand.TerminalPrefix + line, $"Empreinte SHA-256 de {file}"), (command.Id, command.Name));
    }

    [Theory]
    [InlineData("hash")]
    [InlineData("hash bonjour")]
    [InlineData("hash shell:startup")]
    public void Une_empreinte_demande_un_chemin(string query) => Assert.Null(DirectCommands.Hash(query));

    [Fact]
    public void Le_texte_copie_se_transforme()
    {
        var rows = TextTools.For("Zoé\r\nabricot\r\n\r\nÉcran\r\nabricot").ToDictionary(r => r.Description, r => r.Value);
        Assert.Equal("ZOÉ\r\nABRICOT\r\n\r\nÉCRAN\r\nABRICOT", rows["Majuscules"]);
        Assert.Equal("Zoe\r\nabricot\r\n\r\nEcran\r\nabricot", rows["Sans accents"]);
        Assert.Equal("Zoé abricot Écran abricot", rows["Sur une seule ligne"]);
        Assert.Equal("abricot\r\nabricot\r\nÉcran\r\nZoé", rows["Lignes triées"]);
        Assert.Equal("Zoé\r\nabricot\r\nÉcran", rows["Sans ligne vide ni doublon"]);
        Assert.Equal("Zoé, abricot, Écran, abricot", rows["Lignes séparées par des virgules"]);
        Assert.Equal("26 caractères, 4 mots, 5 lignes", rows["Longueur du texte copié"].Replace('\u202f', ' '));
        Assert.False(rows.ContainsKey("JSON lisible"));
    }

    [Fact]
    public void Un_JSON_copie_devient_lisible()
    {
        Assert.Equal("{\r\n  \"é\": [\r\n    1,\r\n    2\r\n  ]\r\n}", TextTools.For("{\"é\":[1,2]}")[0].Value);
        Assert.All(["{pas du json", "{", "[", "{}"], t => Assert.NotEmpty(TextTools.For(t)));
        Assert.Equal("1 caractère, 1 mot, 1 ligne", TextTools.For("1").Single().Name);
    }
}

public class QrTests
{
    // Empreintes de codes relus un par un par un lecteur indépendant (zxing-cpp), de la version 1 à la version 20.
    [Theory]
    [InlineData("https://github.com/Minuitrx/Black-orbital-explorer", 0, 33, "F03CC66A902E8088")]
    [InlineData("é€🚀 accents", 0, 25, "41A676F9628939C3")]
    [InlineData(null, 101, 41, "E89A4013F192CA9E")]
    [InlineData(null, 451, 85, "8F05891812344787")]
    [InlineData("a", 666, 97, "CB102562A2852DF3")]
    public void Un_code_verifie_ne_change_pas(string? text, int length, int size, string expected)
    {
        text = text is null ? string.Concat(Enumerable.Range(0, length).Select(i => (char)('!' + i * 7 % 90))) : length > 0 ? new string(text[0], length) : text;
        var code = QrCode.Encode(text)!;
        var modules = string.Concat(Enumerable.Range(0, code.Size * code.Size).Select(i => code[i % code.Size, i / code.Size] ? '1' : '0'));
        Assert.Equal((size, expected), (code.Size, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(modules)))[..16]));
    }

    [Fact]
    public void Un_texte_vide_ou_trop_long_n_a_pas_de_code()
    {
        Assert.Null(QrCode.Encode(""));
        Assert.Null(QrCode.Encode(new string('a', 667)));
        Assert.StartsWith("Trop long", Assert.Single(QrAnswers.For("qr", new string('a', 667))!).Name);
    }

    [Fact]
    public void Qr_prend_la_saisie_ou_le_dernier_texte_copie()
    {
        Assert.Equal("https://a.fr", Assert.Single(QrAnswers.For("qr https://a.fr", "autre")!).Value);
        Assert.Equal("autre", Assert.Single(QrAnswers.For("QR ", "autre")!).Value);
        Assert.All(["qr", "qrcode", "bonjour"], q => Assert.Null(QrAnswers.For(q, null)));
    }

    [Fact]
    public void Un_Wifi_se_partage_sans_ecrire_son_mot_de_passe()
    {
        var row = Assert.Single(QrAnswers.For("qr wifi Ma Livebox;2 abc:12345", null)!);
        Assert.Equal(("Wi-Fi Ma Livebox;2", "abc:12345", ItemUse.CopySecret), (row.Name, row.Value, row.Use));
        Assert.Equal(QrCode.Encode(@"WIFI:T:WPA;S:Ma Livebox\;2;P:abc\:12345;;")!.Size, row.Qr!.Size);
        Assert.DoesNotContain("12345", row.Name + row.Description);
    }

    [Fact]
    public void La_session_montre_le_code_de_la_ligne_choisie()
    {
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(BuiltInCommands.All, usage), usage, null, q => QrAnswers.For(q, null));
        session.Show();
        session.Type("qr bonjour");
        Assert.NotNull(session.Qr);
        session.Type("bonjour");
        Assert.Null(session.Qr);
        session.Type("qr bonjour");
        session.Escape();
        Assert.Null(session.Qr);
    }
}

public class CareTests
{
    private readonly LauncherSession _session;

    public CareTests()
    {
        var usage = new UsageTracker(new FakeClock());
        _session = new(new SearchEngine(BuiltInCommands.All, usage), usage);
        _session.Show();
    }

    [Fact]
    public void L_aide_se_filtre()
    {
        var all = QuickAnswers.For("? tout");
        var themes = QuickAnswers.For("?");
        Assert.Equal(LauncherSession.MaxRows, themes.Count); // tout le sommaire tient sans défiler
        Assert.Equal(all, themes.SkipLast(1).SelectMany(t => QuickAnswers.For(t.Value)).Distinct().OrderBy(e => all.ToList().IndexOf(e)));
        Assert.Equal(all, QuickAnswers.For(themes[^1].Value));
        var network = QuickAnswers.For("? reseau");
        Assert.InRange(network.Count, 8, 14);
        Assert.Equal(network, QuickAnswers.For("aide réseau"));
        Assert.All(QuickAnswers.For("? mot de passe"), r => Assert.Contains("mot", r.Description));
        Assert.Equal(all, QuickAnswers.For("? zorglub"));
        Assert.Empty(QuickAnswers.For("aider"));
    }

    [Fact]
    public void Une_page_avance_d_un_ecran_et_s_arrete_au_bout()
    {
        _session.Type("? tout");
        var count = QuickAnswers.For("? tout").Count;
        _session.Page(-1);
        Assert.Equal($"1 sur {count}", _session.Position);
        _session.Page(1);
        Assert.Equal($"8 sur {count}", _session.Position);
        for (var i = 0; i < 20; i++) _session.Page(1);
        Assert.Equal($"{count} sur {count}", _session.Position);
        Assert.Equal(LauncherSession.MaxRows - 1, _session.SelectedRow);
        _session.Type("");
        _session.Page(1); // en orbite : rien
        Assert.Equal(SceneMode.Orbit, _session.Mode);
    }

    [Fact]
    public void La_teinte_ne_clignote_pas_pendant_la_frappe()
    {
        var seen = new List<string?>();
        foreach (var typed in new[] { "#f", "#ff", "#ff8", "#ff8a", "#ff8a1", "#ff8a1f", "#ff8a1f0" })
        {
            _session.Type(typed);
            seen.Add(_session.Tint is { } tint ? ColorAnswers.Hex(tint) : null);
        }
        Assert.Equal([null, null, "#FFFF88", "#FFFF88", "#FFFF88", "#FF8A1F", null], seen);
        _session.Type("#ff8a");
        Assert.Null(_session.Tint);
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    [InlineData(1707, 960)]
    public void Les_planetes_ne_se_touchent_jamais_en_orbite(float width, float height)
    {
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(BuiltInCommands.All, usage), usage);
        // La planète la plus utilisée est aussi la plus grosse.
        foreach (var command in BuiltInCommands.All.Take(3)) for (var i = 0; i < 40; i++) usage.Record(command.Id);
        session.Show();
        var scene = new SceneAnimator(session, usage);
        scene.Restart();
        for (var turn = 0; turn < SceneAnimator.MaxPlanets; turn++)
        {
            while (scene.Advance(width, height, 16, false)) { }
            var moons = scene.Bodies.Where(b => b.Index != SceneAnimator.CoreIndex).ToList();
            foreach (var a in moons)
                foreach (var b in moons.Where(b => b.Index > a.Index))
                    Assert.True(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) - a.Radius - b.Radius > 4, $"{scene.Planets[a.Index].Key} touche {scene.Planets[b.Index].Key}");
            session.Move(1);
        }
    }
}

/// <summary>Une journée de technicien : ce qui se tape sans réfléchir doit répondre.</summary>
public class WorkdayTests
{
    private static readonly DateOnly s_today = new(2026, 12, 31);
    private static readonly SearchEngine s_engine = Engine();

    private static SearchEngine Engine()
    {
        var catalog = new CommandCatalog([]);
        return new(catalog.Planets, new UsageTracker(new FakeClock()), catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
    }

    private static string First(string query) => QuickAnswers.For(query) is { Count: > 0 } rows ? $"{rows[0].Name} · {rows[0].Description}" : "";

    [Theory]
    [InlineData("0x80004005")]
    [InlineData(" 0x80070005")]
    [InlineData("0X10")]
    [InlineData("0x10 + 0x20")]
    public void Un_code_hexadecimal_n_est_pas_une_multiplication(string query) => Assert.False(Calculator.TryEvaluate(query, out _));

    [Theory]
    [InlineData("10x8", 80)]
    [InlineData("0 x 8", 0)]
    [InlineData("100x20", 2000)]
    [InlineData("12 : 4", 3)]
    public void Les_vraies_multiplications_restent(string query, int expected)
    {
        Assert.True(Calculator.TryEvaluate(query, out var value));
        Assert.Equal(expected, value);
        Assert.False(Calculator.TryEvaluate("10:30", out _));
    }

    [Theory]
    [InlineData("8h45 à 12h30", "3h45 · Durée")]
    [InlineData("8:45-12:30", "3h45 · Durée")]
    [InlineData("de 8h45 à 12h30 et de 13h30 à 17h15", "7h30 · Total de 2 plages")]
    [InlineData("8h-12h + 13h-17h", "8h00 · Total de 2 plages")]
    [InlineData("22h à 6h", "8h00 · Durée, en passant minuit")]
    [InlineData("14h30 - 2h15", "12h15 · Différence")]
    [InlineData("14h30 + 2h15", "16h45 · Total")]
    [InlineData("35h + 1h30 - 45 min", "35h45 · Total")]
    [InlineData("1h30", "1h30 · Durée")]
    [InlineData("8h75 à 9h", "")]
    [InlineData("25h à 26h", "")]
    [InlineData("1h - 2h + 3h - 9h", "7h00 · Total de 2 plages")]
    public void Compte_les_heures(string query, string expected) => Assert.Equal(expected, First(query));

    [Theory]
    [InlineData("100 ht", "120,00 € TTC", "120,00")]
    [InlineData("120 ttc", "100,00 € HT", "100,00")]
    [InlineData("19,99€ ttc", "16,66 € HT", "16,66")]
    [InlineData("100 ht à 8,5%", "108,50 € TTC", "108,50")]
    [InlineData("moyenne 12 15 18", "15", "15")]
    [InlineData("somme 1500 ; 500,5", "2 000,5", "2000,5")]
    [InlineData("hex 255", "255", "255")]
    [InlineData("ascii A", "A", "A")]
    [InlineData("ascii 233", "é", "é")]
    [InlineData("ascii 7", "7", "7")]
    public void Calcule_le_quotidien(string query, string name, string copied)
    {
        var row = QuickAnswers.For(query)[0];
        Assert.Equal(name, row.Name.Replace('\u202F', ' ').Replace('\u00A0', ' '));
        Assert.Equal(copied, row.Value);
    }

    [Theory]
    [InlineData("semaine", "Semaine 53")]
    [InlineData("semaine 2", "Du 11 janvier au 17 janvier 2027")]
    [InlineData("semaine 50", "Du 7 décembre au 13 décembre 2026")]
    [InlineData("semaine 12 2026", "Du 16 mars au 22 mars 2026")]
    [InlineData("demain", "vendredi 1er janvier 2027")]
    [InlineData("jours avant noël", "359 jours")]
    [InlineData("jours avant le nouvel an", "1 jour")]
    [InlineData("jours depuis noel", "6 jours")]
    [InlineData("jours avant 14/7/2027", "195 jours")]
    [InlineData("du 4/1/2027 au 29/1/2027", "26 jours")]
    [InlineData("feries", "vendredi 1er janvier 2027")]
    public void Compte_les_jours(string query, string expected) => Assert.Equal(expected, QuickAnswers.Calendar(query, s_today)![0].Name);

    [Theory]
    [InlineData("semaine 54")]
    [InlineData("semaine 0")]
    [InlineData("semaine 53 2027")]
    [InlineData("jours avant 1/1/2020")]
    [InlineData("jours avant zorglub")]
    [InlineData("du 31/2/2027 au 1/3/2027")]
    [InlineData("semaines")]
    public void Un_calendrier_impossible_ne_repond_pas(string query) => Assert.Null(QuickAnswers.Calendar(query, s_today));

    [Fact]
    public void Les_jours_ouvres_sautent_les_week_ends_et_les_feries()
    {
        Assert.Equal("20 jours ouvrés", QuickAnswers.Calendar("du 4/1/2027 au 29/1/2027", s_today)![1].Name);
        // Mai 2027 : 21 jours de semaine, moins l'Ascension et le lundi de Pentecôte. Le 1er et le 8 tombent un samedi.
        Assert.Equal("19 jours ouvrés", QuickAnswers.Calendar("du 1/5/2027 au 31/5/2027", s_today)![1].Name);
        Assert.Equal(["Jour de l'an", "Lundi de Pâques", "Fête du travail", "Ascension", "Victoire de 1945", "Lundi de Pentecôte", "Fête nationale", "Assomption", "Toussaint", "Armistice de 1918", "Noël"],
            QuickAnswers.Calendar("feries 2027", s_today)!.Select(d => d.Description));
        // Dates de Pâques connues : 2024, 2025, 2026 et 2038, l'une des plus tardives.
        foreach (var (year, day) in new[] { (2024, "lundi 1er avril"), (2025, "lundi 21 avril"), (2026, "lundi 6 avril"), (2038, "lundi 26 avril") })
            Assert.StartsWith(day, QuickAnswers.Calendar($"feries {year}", s_today)!.Single(d => d.Description == "Lundi de Pâques").Name);
    }

    [Theory]
    [InlineData("eventvwr", "Observateur d’événements")]
    [InlineData("ncpa", "Connexions réseau")]
    [InlineData("devmgmt", "Gestionnaire de périphériques")]
    [InlineData("taskmgr", "Gestionnaire des tâches")]
    [InlineData("diskm", "Gestion des disques")]
    [InlineData("mode sombre", "Couleurs de Windows")]
    [InlineData("desinstaller", "Applications installées")]
    [InlineData("telechargements", "Téléchargements")]
    [InlineData("hosts", "Dossier du fichier hosts")]
    [InlineData("flushdns", "Vider le cache DNS")]
    [InlineData("net", "Réseau et Internet")]
    [InlineData("corbeille", "Corbeille")]
    public void Un_outil_se_trouve_par_le_nom_que_tout_le_monde_tape(string query, string expected) => Assert.Equal(expected, s_engine.Search(query)[0].Command.Name);

    [Theory]
    [InlineData("ipconfig /all", "ipconfig /all")]
    [InlineData("Get-Service spooler", "Get-Service spooler")]
    [InlineData("net user adam", "net user adam")]
    [InlineData("route print", "route print")]
    [InlineData("dns github.com", "Resolve-DnsName github.com")]
    [InlineData("traceroute 1.1.1.1", "tracert 1.1.1.1")]
    [InlineData("installe vlc", "winget install vlc")]
    [InlineData("installer visual studio code", "winget install \"visual studio code\"")]
    public void Un_outil_de_Windows_se_lance_a_son_nom(string query, string line)
    {
        var command = s_engine.Search(query)[0].Command;
        Assert.Equal(new CommandAction.Terminal(line), new CommandCatalog([]).ActionOf(command));
        Assert.True(command.IsPrivate); // la ligne tapée ne s'écrit jamais sur le disque
    }

    [Theory]
    [InlineData("sc query")] // un alias de PowerShell qui écrit un fichier
    [InlineData("route")]
    [InlineData("routeur salon")]
    [InlineData("network")]
    [InlineData("remove-item c:")]
    [InlineData("stop-computer")]
    [InlineData("shutdown /s")]
    [InlineData("format c:")]
    [InlineData("installe vlc; calc")]
    [InlineData("installe --force")]
    [InlineData("installe a & b")]
    [InlineData("installe a \"b")]
    public void Rien_de_dangereux_ne_part_sans_le_signe(string query) => Assert.DoesNotContain(s_engine.Search(query), r => r.Command.IsTerminal);

    [Fact]
    public void Une_commande_toute_prete_dit_quand_il_faut_les_droits()
    {
        var sfc = s_engine.Search("sfc")[0].Command;
        Assert.Equal(new CommandAction.Terminal("sfc /scannow"), new CommandCatalog([]).ActionOf(sfc));
        Assert.Contains("administrateur", sfc.Description);
        Assert.Equal("Exécuter", sfc.Verb);
        Assert.True(sfc.IsCounted);
    }
}

public class ContinuedCalculationTests
{
    [Fact]
    public void Un_calcul_continue_sur_le_resultat_precedent()
    {
        var catalog = new CommandCatalog([]);
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate)), usage);
        session.Show();
        session.Type("*2");
        Assert.Null(session.Calculation); // rien avant : rien à prolonger
        session.Type("45*1,2");
        Assert.Equal(54, session.Calculation);
        Assert.Null(session.Continued);
        session.Hide();

        session.Show();
        session.Type("*2");
        Assert.Equal(108, session.Calculation);
        Assert.Equal("54*2", session.Continued);
        session.Type("*2+1"); // toujours depuis 54 tant que la scène n'est pas fermée
        Assert.Equal(109, session.Calculation);
        session.Type("+20%");
        Assert.Equal(64.8m, session.Calculation);
        session.Type("-5");
        Assert.Null(session.Continued);
        session.Type("3-10");
        session.Hide();

        session.Show();
        session.Type("^2");
        Assert.Equal(49, session.Calculation);
        Assert.Equal("(-7)^2", session.Continued);
        session.Type("*");
        Assert.Null(session.Calculation);
        session.Type("dev");
        Assert.Null(session.Continued);
    }
}

public class SpareHotkeyTests
{
    [Fact]
    public void Les_raccourcis_de_secours_s_ecrivent_aussi_dans_les_reglages()
    {
        foreach (var spare in Hotkey.Spares)
        {
            Assert.True(Hotkey.TryParse(spare.Label, out var read));
            Assert.Equal(spare, read);
            Assert.NotEqual(Hotkey.Default, spare);
        }
    }
}

/// <summary>Des phrases simples, traduites ici sans rien envoyer.</summary>
public class PhraseTests
{
    private readonly LauncherSession _session;
    private readonly SearchEngine _engine;

    public PhraseTests()
    {
        var catalog = new CommandCatalog([]);
        var usage = new UsageTracker(new FakeClock());
        _engine = new(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
        _engine.SetApps(SearchList.From(AppCatalog.Build([new("Google Chrome", @"C:\a\Chrome.lnk"), new("Spotify", @"C:\a\Spotify.lnk"), new("GitHub Desktop", @"C:\a\gh.lnk")])));
        _session = new(_engine, usage, null, q => QrAnswers.For(q, null) ?? (NetworkAnswers.Asks(q) ? [new("10.0.0.1", "Adresse", "Copier", "10.0.0.1")] : ComputerAnswers.Asks(q) ? [new("PC", "Nom", "Copier", "PC")] : null));
        _session.Show();
    }

    [Theory]
    [InlineData("mets le son à 30", "volume 30")]
    [InlineData("Tu peux mettre le volume à 45 % s'il te plaît ?", "volume 45")]
    [InlineData("baisse un peu le son", "volume -10")]
    [InlineData("augmente le volume de 5", "volume +5")]
    [InlineData("éteins le PC", "off")]
    [InlineData("redémarre l’ordinateur", "reboot")]
    [InlineData("verrouille ma session", "lock")]
    [InlineData("mets le pc en veille", "veille")]
    [InlineData("quelle heure est-il à Tokyo ?", "heure Tokyo")]
    [InlineData("quelle heure est-il ?", "maintenant")]
    [InlineData("on est quel jour ?", "aujourd'hui")]
    [InlineData("combien de jours avant Noël ?", "jours avant Noël")]
    [InlineData("combien font 12*8", "12*8")]
    [InlineData("convertis 10 km en miles", "10 km en miles")]
    [InlineData("c'est quoi mon adresse ip ?", "ip")]
    [InlineData("quelle carte graphique j'ai", "carte graphique")]
    [InlineData("génère un mot de passe de 24 caractères", "mdp 24")]
    [InlineData("joue à Valorant", "lance Valorant")]
    [InlineData("je veux jouer à valorant", "lance valorant")]
    [InlineData("c'est quoi l'erreur 0x80070005", "erreur 0x80070005")]
    [InlineData("quel port pour rdp ?", "port rdp")]
    [InlineData("ajoute une note rappeler Émile à 14h", "note rappeler Émile à 14h")]
    [InlineData("active le mode sombre", "mode sombre")]
    [InlineData("va dans les téléchargements", "ouvre téléchargements")]
    [InlineData("qu'est-ce que tu sais faire", "?")]
    [InlineData("fais un qr code de https://a.fr", "qr https://a.fr")]
    [InlineData("télécharge vlc", "installe vlc")]
    [InlineData("combien de km en 10 miles ?", "10 miles en km")]
    [InlineData("c'est quand Pâques ?", "jours avant Pâques")]
    [InlineData("mets un minuteur de 5 minutes", "horloge")]
    [InlineData("quel est mon processeur ?", "processeur")]
    [InlineData("active le mode avion", "avion")]
    public void Comprend_une_phrase(string typed, string meaning)
    {
        _session.Type(typed);
        Assert.Equal(meaning, _session.Meaning);
        Assert.Equal(typed, _session.Query); // ce qui est tapé reste affiché tel quel
        Assert.True(_session.Answer is not null || _session.Results is [{ Command.IsWeb: false }, ..]);
    }

    [Theory]
    [InlineData("cherche recette de crêpes", "https://www.google.com/search?q=recette%20de%20cr%C3%AApes")]
    [InlineData("traduis good morning", "https://translate.google.com/?sl=auto&tl=fr&text=good%20morning")]
    [InlineData("lofi sur youtube", "https://www.youtube.com/results?search_query=lofi")]
    [InlineData("va sur wikipedia.org", "https://wikipedia.org/")]
    [InlineData("youtube", "https://youtube.com/")]
    [InlineData("je veux aller sur YouTube", "https://youtube.com/")]
    [InlineData("ouvre youtube et cherche lofi girl", "https://www.youtube.com/results?search_query=lofi%20girl")]
    [InlineData("traduis Bonjour en anglais", "https://translate.google.com/?sl=auto&tl=en&text=Bonjour")]
    [InlineData("bonjour en anglais", "https://translate.google.com/?sl=auto&tl=en&text=bonjour")]
    [InlineData("traduis en espagnol bonne année", "https://translate.google.com/?sl=auto&tl=es&text=bonne%20ann%C3%A9e")]
    public void Une_demande_de_page_ouvre_la_bonne(string typed, string address)
    {
        _session.Type(typed);
        Assert.Equal(LauncherCommand.WebPrefix + address, _session.Results[0].Command.Id);
        Assert.Single(_session.Results, r => r.Command.IsWeb);
    }

    [Theory]
    [InlineData("google chr", "Google Chrome")]
    [InlineData("github d", "GitHub Desktop")]
    [InlineData("tu peux lancer spotify stp ?", "Spotify")]
    [InlineData("lance spotify", "Spotify")]
    [InlineData("ouvre-moi spotify", "Spotify")]
    public void Un_vrai_nom_passe_avant_la_phrase(string typed, string expected)
    {
        _session.Type(typed);
        Assert.Equal(expected, _session.Rows[0].Name);
    }

    [Fact]
    public void Un_fichier_qui_porte_ce_nom_n_est_pas_cache()
    {
        _engine.SetFiles(SearchList.From([new LauncherCommand(@"file:C:\Mot de passe wifi.txt", "", "Mot de passe wifi.txt", "Documents"), new LauncherCommand(@"file:C:\Monte le son.mp3", "", "Monte le son.mp3", "Musique")]));
        _session.Type("mot de passe");
        Assert.Equal("Mot de passe wifi.txt", _session.Rows[0].Name);
        _session.Type("monte le son");
        Assert.Equal(["Monte le son.mp3", "Monter le son de 10 %"], _session.Rows.Take(2).Select(r => r.Name));
    }

    [Theory]
    [InlineData("bonjour")]
    [InlineData("merci")]
    [InlineData("pourquoi le ciel est bleu")]
    [InlineData("s'il te plaît")]
    [InlineData("mets le son à 300")]
    [InlineData("c'est quoi un trombone")]
    [InlineData("comment installer docker")]
    [InlineData("combien vaut 100 dollars en euros")]
    public void Une_phrase_inconnue_reste_une_recherche(string typed)
    {
        _session.Type(typed);
        Assert.Contains(typed, Assert.Single(_session.Results).Command.Name);
    }

    [Theory]
    [InlineData("c'est quoi un vlan", "VLAN")] // ne lance pas Valorant
    [InlineData("vlan", "VLAN")]
    [InlineData("explique-moi le dns", "DNS")] // ne vide pas le cache DNS
    [InlineData("à quoi sert le DHCP ?", "DHCP")]
    [InlineData("les gpo", "GPO")]
    [InlineData("rdp", "RDP")]
    [InlineData("def forêt", "Forêt")]
    public void Un_mot_du_metier_a_sa_definition(string typed, string name)
    {
        _session.Type(typed);
        Assert.Equal(name, Assert.Single(_session.Rows).Name);
        Assert.StartsWith(name + " : ", _session.Whole); // le texte entier s'affiche sous la ligne
        Assert.Equal(_session.Whole, _session.Answer);
    }

    [Theory]
    [InlineData("dns", "Vider le cache DNS")]
    [InlineData("vpn", "VPN")]
    [InlineData("val", "Valorant")]
    public void Une_commande_passe_avant_une_definition(string typed, string expected)
    {
        _session.Type(typed);
        Assert.Equal(expected, _session.Rows[0].Name);
        Assert.NotEmpty(_session.Results);
    }

    [Fact]
    public void Chaque_definition_se_trouve_et_tient_a_l_ecran()
    {
        Assert.InRange(Glossary.Count, 80, 200);
        foreach (var name in Glossary.Names)
        {
            var item = Assert.Single(Glossary.For(name)!);
            Assert.InRange(item.Name.Length + item.Description.Length, 5, 70);
            Assert.InRange(item.Value.Length, 40, 420);
        }
        Assert.Null(Glossary.For("zorglub"));
        Assert.Null(Glossary.For("x"));
    }

    [Theory]
    [InlineData("5!", "120")]
    [InlineData("27!", "10888869450418352160768000000")]
    [InlineData("sin 30", "0,5")]
    [InlineData("cos(180)", "-1")]
    [InlineData("tan 45 + 1", "2")]
    [InlineData("la moitié de 75", "37,5")]
    [InlineData("racine carrée de 144", "12")]
    [InlineData("3/4 en %", "75")]
    [InlineData("10 fois 5", "50")]
    [InlineData("36 heures en jours", "1,5 jour")]
    [InlineData("quel port utilise rdp", "3389")]
    [InlineData("combien d'hôtes dans un /22 ?", "/22")]
    [InlineData("combien font 12 divisé par 4 ?", "3")]
    [InlineData("20% de réduction sur 80 €", "64")]
    [InlineData("ff en décimal", "255")]
    [InlineData("1010 en décimal", "10")]
    public void Calcule_aussi_en_toutes_lettres(string typed, string expected)
    {
        _session.Type(typed);
        Assert.Equal(expected, _session.Answer);
    }

    [Theory]
    [InlineData("ecran 2560x1440 27 pouces 480 hz", "108,8 ppp", "16:9", "2,08 ms")]
    [InlineData("3440 x 1440 34\"", "109,7 ppp", "21:9", "79,7 x 33,3 cm")]
    [InlineData("écran 1920x1200", "16:10", "2,3 millions de pixels", "2,3 millions de pixels")]
    public void Decrit_un_ecran(string typed, string first, string second, string last)
    {
        var rows = QuickAnswers.For(typed);
        Assert.Equal((first, second, last), (rows[0].Name, rows[1].Name, rows[^1].Name));
    }

    [Fact]
    public void Un_tirage_reste_dans_ses_bornes()
    {
        for (var i = 0; i < 200; i++)
        {
            Assert.InRange(int.Parse(QuickAnswers.For("nombre entre 10 et 3")[0].Name), 3, 10);
            Assert.InRange(int.Parse(QuickAnswers.For("lance un dé")[0].Name), 1, 6);
        }
        Assert.Contains(QuickAnswers.For("pile ou face")[0].Name, new[] { "Pile", "Face" });
        Assert.Empty(QuickAnswers.For("de")); // un mot, pas un dé
        Assert.Empty(QuickAnswers.For("dé 1"));
    }

    [Theory]
    [InlineData("28!")]
    [InlineData("2,5!")]
    [InlineData("tan 90")]
    [InlineData("3/1/2027")] // une date
    [InlineData("2027-01-03")]
    public void N_invente_pas_un_calcul(string typed) => Assert.False(Calculator.TryEvaluate(typed, out _));

    [Theory]
    [InlineData("3/1/2027", "Dimanche 3 janvier 2027")]
    [InlineData("3 janvier", "Dimanche 3 janvier 2027")]
    [InlineData("1er mai 2027", "Samedi 1er mai 2027")]
    [InlineData("29 février", "Mardi 29 février 2028")]
    [InlineData("jeudi", "Jeudi 7 janvier 2027")]
    [InlineData("vendredi prochain", "Vendredi 1er janvier 2027")]
    [InlineData("jeudi dernier", "Jeudi 24 décembre 2026")]
    [InlineData("après-demain", "Samedi 2 janvier 2027")]
    [InlineData("jours avant 3 janvier", "3 jours")]
    [InlineData("âge 12/05/2004", "22 ans et 7 mois")]
    [InlineData("né le 29/2/2004", "22 ans et 10 mois")]
    [InlineData("né le 1er janvier 2026", "11 mois")]
    public void Lit_un_jour_comme_on_l_ecrit(string typed, string expected) =>
        Assert.Equal(expected, (QuickAnswers.Calendar(typed, new(2026, 12, 31)) ?? QuickAnswers.Date(typed, new(2026, 12, 31)))![0].Name, ignoreCase: true);

    [Theory]
    [InlineData("192.168.0.0/16 en 4", "192.168.0.0/18", 4)]
    [InlineData("192.168.1.0/24 en 5 réseaux", "192.168.1.0/27", 8)]
    [InlineData("192.168.1.0/24 en 26", "192.168.1.0/26", 4)]
    [InlineData("192.168.1.0/24 en 26 sous-réseaux", "192.168.1.0/29", 32)]
    public void Decoupe_en_un_nombre_de_reseaux(string typed, string first, int count)
    {
        var rows = QuickAnswers.For(typed);
        Assert.Equal((first, count), (rows[0].Name, rows.Count));
    }

    [Fact]
    public void Rien_d_irreversible_ne_part_d_une_phrase_sans_accord()
    {
        // Ces actions demandent une confirmation dans ActionRunner : aucune phrase ne doit les contourner.
        var catalog = new CommandCatalog([]);
        foreach (var (typed, action) in new[] { ("éteins le pc", PowerAction.ShutDown), ("redémarre le pc", PowerAction.Restart), ("redémarre dans le bios", PowerAction.RestartToFirmware), ("déconnecte-moi", PowerAction.SignOut) })
        {
            _session.Type(typed);
            Assert.Equal(new CommandAction.Power(action), catalog.ActionOf(_session.Results[0].Command));
        }
        _session.Type("vide la corbeille");
        Assert.Equal(new CommandAction.Open("shell:RecycleBinFolder"), catalog.ActionOf(_session.Results[0].Command));
    }
}

/// <summary>Masques, RAID, durées de copie, Active Directory et robocopy.</summary>
public class WorkshopTests
{
    [Theory]
    [InlineData("/26", "/26", "255.255.255.192", "62 adresses utilisables")]
    [InlineData("masque /30", "/30", "255.255.255.252", "2 adresses utilisables")]
    [InlineData("/31", "/31", "255.255.255.254", "2 adresses utilisables")]
    [InlineData("/32", "/32", "255.255.255.255", "1 adresse utilisable")]
    [InlineData("255.255.254.0", "/23", "255.255.254.0", "510 adresses utilisables")]
    [InlineData("1 machine", "/30", "255.255.255.252", "2 adresses utilisables")]
    [InlineData("50 machines", "/26", "255.255.255.192", "62 adresses utilisables")]
    [InlineData("62 hôtes", "/26", "255.255.255.192", "62 adresses utilisables")]
    [InlineData("63 hotes", "/25", "255.255.255.128", "126 adresses utilisables")]
    [InlineData("masque pour 1 000 postes", "/22", "255.255.252.0", "1 022 adresses utilisables")]
    public void Donne_le_masque(string typed, string prefix, string mask, string usable) =>
        Assert.Equal([prefix, mask, usable], QuickAnswers.For(typed).Take(3).Select(r => r.Name.Replace('\u202f', ' ').Replace('\u00a0', ' ')));

    [Theory]
    [InlineData("/33")]
    [InlineData("255.0.255.0")]
    [InlineData("0 machine")]
    [InlineData("9999999999 machines")]
    [InlineData("raid 7 4x4 to")]
    [InlineData("10 go à 0 mbps")]
    [InlineData("uac 0")]
    [InlineData("robocopy 99")]
    [InlineData("filetime 9223372036854775806")]
    public void Refuse_ce_qui_n_a_pas_de_sens(string typed) => Assert.Empty(QuickAnswers.For(typed));

    [Theory]
    [InlineData("raid 0 2x500 go", "1 000 Go utiles")]
    [InlineData("raid 1 3x4 to", "4 To utiles")]
    [InlineData("raid 5 4x4 to", "12 To utiles")]
    [InlineData("raid6 6 disques de 8to", "32 To utiles")]
    [InlineData("raid 10 4x4 to", "8 To utiles")]
    [InlineData("raid 5 2x4 to", "Il faut au moins 3 disques")]
    [InlineData("raid 10 5x4 to", "Il faut un nombre pair de disques")]
    public void Donne_la_place_d_un_raid(string typed, string expected) => Assert.Equal(expected, QuickAnswers.For(typed)[0].Name.Replace('\u202f', ' ').Replace('\u00a0', ' '));

    [Theory]
    [InlineData("10 go à 100 mbps", "13 min 20 s")]
    [InlineData("1 to a 1 gbit/s", "2 h 13 min")]
    [InlineData("500 mo à 12,5 mo/s", "40 s")]
    [InlineData("100 to à 10 mbps", "925 j 22 h")]
    [InlineData("1 ko à 1 gbps", "Moins d’une seconde")]
    public void Donne_la_duree_d_une_copie(string typed, string expected) => Assert.Equal(expected, QuickAnswers.For(typed)[0].Name);

    [Fact]
    public void Lit_un_compte_active_directory()
    {
        Assert.Equal(["Compte désactivé", "Compte d’utilisateur ordinaire", "Le mot de passe n’expire jamais"], QuickAnswers.For("uac 66050").Select(r => r.Name));
        Assert.Equal("Autres drapeaux : 1", QuickAnswers.For("useraccountcontrol: 513")[^1].Name);
        var paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        Assert.Equal(["01/01/2024 01:00:00", "2024-01-01 00:00:00 UTC", "1704067200"], QuickAnswers.FileTime("lastLogonTimestamp 133485408000000000", paris)!.Select(r => r.Name));
        Assert.Equal("Jamais", QuickAnswers.FileTime("accountexpires 9223372036854775807", paris)![0].Name);
        Assert.Equal("Jamais", QuickAnswers.FileTime("lastlogon 0", paris)![0].Name);
        Assert.Equal("À changer à la prochaine connexion", QuickAnswers.FileTime("pwdLastSet 0", paris)![0].Name);
    }

    [Theory]
    [InlineData("robocopy 0", "Réussi", 2)]
    [InlineData("robocopy 3", "Réussi", 3)]
    [InlineData("robocopy 9", "Échec partiel", 3)]
    [InlineData("robocopy code 16", "Échec : rien n’a été copié", 2)]
    public void Lit_un_code_de_robocopy(string typed, string result, int rows)
    {
        var answers = QuickAnswers.For(typed);
        Assert.Equal((result, rows), (answers[0].Name, answers.Count));
    }

    [Fact]
    public void Les_memos_sont_complets()
    {
        Assert.Equal(7, QuickAnswers.For("OSI").Count);
        Assert.Equal(6, QuickAnswers.For("fsmo").Count);
        Assert.All(QuickAnswers.For("rj45").Take(2), r => Assert.Equal(8, r.Name.Split(',').Distinct().Count()));
    }

    [Theory]
    [InlineData("192.168.1.1", "http://192.168.1.1/")]
    [InlineData("192.168.1.1:8443", "https://192.168.1.1:8443/")]
    [InlineData("10.0.0.2/admin", "http://10.0.0.2/admin")]
    [InlineData("300.1.1.1", null)]
    [InlineData("192.168.1.10/26", null)] // un sous-réseau, pas une page
    public void Ouvre_la_page_d_une_machine(string typed, string? address) => Assert.Equal(address, WebSearch.AddressOf(typed));
}

/// <summary>Le contenu d'un dossier pendant qu'on tape son chemin.</summary>
public class FolderViewTests
{
    private readonly FakeClock _clock = new();
    private readonly List<string> _read = [];
    private readonly LauncherSession _session;

    public FolderViewTests()
    {
        var day = new DateTime(2026, 12, 28);
        var disk = new Dictionary<string, IReadOnlyList<FolderEntry>>(StringComparer.OrdinalIgnoreCase)
        {
            [@"C:\"] = [new("pagefile.sys", false, true, 1, day), new("Windows", true, false, 0, day), new("Users", true, false, 0, day), new("Program Files", true, false, 0, day), new("notes.txt", false, false, 2048, day)],
            [@"C:\Users\"] = [new("Adam", true, false, 0, day), new("Public", true, false, 0, day), new("Default", true, true, 0, day)],
            [@"C:\Users\Adam\"] = [new("AppData", true, true, 0, day), new("Été.pdf", false, false, 1_500_000, day), new("Documents", true, false, 0, day)],
            [@"C:\vide\"] = []
        };
        var catalog = new CommandCatalog([]);
        var usage = new UsageTracker(_clock);
        var folders = new FolderView(folder => { _read.Add(folder); return disk.GetValueOrDefault(folder); }, _clock);
        _session = new(new(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate), null, folders), usage);
        _session.Show();
    }

    private string[] Names(string typed)
    {
        _session.Type(typed);
        return [.. _session.Rows.Select(r => r.Name)];
    }

    [Fact]
    public void Une_planete_se_regle_en_parcourant_les_dossiers()
    {
        var names = Names(@"build = C:\");
        Assert.Equal([@"C:\", @"C:\"], names[..2]);
        Assert.Equal(["Compiler", "Ouvrir"], _session.Rows.Take(2).Select(r => r.Aside));
        Assert.Equal(names.Length, names.Skip(1).Distinct().Count() + 1);
        Assert.Null(_session.Completion); // on y est déjà
        _session.SelectRow(2);
        Assert.Equal(@$"build = C:\{names[2]}\", _session.Completion);
        Assert.True(_session.Launch()!.IsAssignment);
        _session.Show();
        Assert.Equal(@"C:\zyglo", Assert.Single(Names("meta = \"C:\\zyglo\"").Take(1))); // les guillemets de « Copier en tant que chemin »
        Assert.Equal("Bonjour", Names("sign = \"Bonjour\"")[0]);
    }

    [Fact]
    public void Montre_ce_que_contient_un_dossier()
    {
        Assert.Equal([@"C:\", "Program Files", "Users", "Windows", "notes.txt"], Names(@"C:\"));
        Assert.Equal("Dossier · 4 éléments", _session.Rows[0].Description);
        Assert.Equal("TXT · 2 Ko · 28/12/2026", _session.Rows[4].Description);
        Assert.Equal([@"C:\vide\"], Names(@"C:\vide\"));
        Assert.Equal("Dossier vide", _session.Rows[0].Description);
    }

    [Fact]
    public void Filtre_au_fil_des_lettres()
    {
        // Ce qui commence par ces lettres d'abord, puis ce qui les contient, puis l'emplacement tapé.
        Assert.Equal(["Users", @"C:\us"], Names(@"C:\us"));
        Assert.Equal(["Windows", @"c:\win"], Names("c:/win"));
        Assert.Equal(["Program Files", "Users", "Windows", "notes.txt", @"C:\s"], Names(@"C:\s"));
        Assert.Equal(["Program Files", @"C:\files"], Names(@"C:\files"));
        // Un dossier caché ne se montre que si on tape son début.
        Assert.DoesNotContain("AppData", Names(@"C:\Users\Adam\"));
        Assert.Equal("AppData", Names(@"C:\Users\Adam\app")[0]);
    }

    [Fact]
    public void Tab_entre_dans_le_dossier_choisi()
    {
        Names(@"C:\us");
        Assert.Equal(@"C:\Users\", _session.Completion);
        Names(@"C:\Users"); // écrit en entier, sans la barre finale
        Assert.Equal((@"C:\Users\", "Users"), (_session.Completion, _session.Rows[0].Name));
        Names(@"C:\notes");
        Assert.Null(_session.Completion); // un fichier n'a rien dedans
        Names("dev");
        Assert.Null(_session.Completion); // Tab plonge toujours dans une planète
    }

    [Fact]
    public void Un_long_dossier_defile()
    {
        var files = Enumerable.Range(1, 30).Select(i => new FolderEntry($"f{i:00}.txt", false, false, 1, default)).ToList();
        var catalog = new CommandCatalog([]);
        var usage = new UsageTracker(_clock);
        var session = new LauncherSession(new(catalog.Planets, usage, folders: new FolderView(_ => files, _clock)), usage);
        session.Show();
        session.Type(@"C:\");
        Assert.Equal(("1 sur 31", 0, LauncherSession.MaxRows), (session.Position, session.SelectedRow, session.Rows.Count));
        for (var i = 0; i < 9; i++) session.Move(1);
        Assert.Equal(("10 sur 31", "f09.txt", "f03.txt"), (session.Position, session.Rows[session.SelectedRow].Name, session.Rows[0].Name));
        Assert.False(session.SelectRow(2)); // un clic vise la ligne vue, pas la troisième du dossier
        Assert.Equal("f05.txt", session.Selected!.Name);
        session.Page(1);
        Assert.Equal("f12.txt", session.Selected!.Name);
        session.Page(9);
        Assert.Equal(("31 sur 31", "f30.txt"), (session.Position, session.Selected!.Name));
        session.Move(1);
        Assert.Equal((@"C:\", 0), (session.Selected!.Name, session.SelectedRow));
    }

    [Fact]
    public void Tab_entre_aussi_dans_une_variable_de_windows()
    {
        Names("%temp%");
        Assert.Equal(@"%temp%\", _session.Completion);
    }

    [Fact]
    public void Entree_ouvre_l_element_choisi()
    {
        Names(@"C:\Users\adam\été");
        var command = _session.Launch()!;
        Assert.Equal(new CommandAction.OpenPath(@"C:\Users\adam\Été.pdf"), new CommandCatalog([]).ActionOf(command));
        Assert.True(command.IsPrivate); // jamais compté ni écrit sur le disque
    }

    [Theory]
    [InlineData(@"\\srv01\partage\")]
    [InlineData(@"C:\Riot Games\")]
    [InlineData("%temp%")]
    [InlineData("shell:startup")]
    public void Ne_lit_ni_le_reseau_ni_un_jeu(string typed)
    {
        Assert.Single(Names(typed));
        Assert.Empty(_read);
    }

    [Fact]
    public void Un_dossier_absent_ou_refuse_laisse_l_emplacement_tape() => Assert.Equal([@"D:\rien\x"], Names(@"D:\rien\x"));

    [Fact]
    public void Un_dossier_n_est_pas_relu_a_chaque_lettre()
    {
        foreach (var typed in new[] { @"C:\", @"C:\u", @"C:\us" }) Names(typed);
        Assert.Equal([@"C:\"], _read);
        _clock.Now += TimeSpan.FromSeconds(6); // un fichier a pu arriver entre-temps
        Names(@"C:\use");
        Assert.Equal(2, _read.Count);
    }
}
