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
        Assert.InRange(usage.PlanetSize("a"), before + 0.2, 0.64);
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
