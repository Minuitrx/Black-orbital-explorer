using BlackOrbital.Core;

namespace BlackOrbital.Tests;

public class CatalogTests
{
    private static Scenario Named(string key, params ScenarioStep[] steps) =>
        new(key, key.ToUpperInvariant(), "", "#19FF8C", "#0077B3", steps.Length > 0 ? [.. steps] : [new OpenStep("wt")]);

    [Fact]
    public void Un_scenario_remplace_sa_planete_et_garde_sa_place()
    {
        var catalog = new CommandCatalog([Named("dev", new OpenStep("code"), new ScriptStep("a.ps1"))]);
        Assert.Equal(["meta", "val", "dev", "build", "clip", "clean", "focus"], catalog.Planets.Select(p => p.Key));
        var dev = catalog.Planets[2];
        Assert.Equal("dev", Assert.IsType<CommandAction.RunScenario>(catalog.ActionOf(dev)).Scenario.Key);
        Assert.Equal(["Ouvrir code", "Lancer a.ps1, après confirmation"], dev.Details!);
        Assert.Empty(catalog.Extras);
    }

    [Fact]
    public void Un_scenario_nouveau_se_trouve_par_la_recherche_sans_prendre_une_planete()
    {
        var catalog = new CommandCatalog([Named("musique")]);
        Assert.Equal(7, catalog.Planets.Count);
        Assert.Equal("musique", Assert.Single(catalog.Extras).Key);
        var usage = new UsageTracker(new FakeClock());
        Assert.Equal("musique", new SearchEngine(catalog.Planets, usage, catalog.Extras).Search("musi")[0].Command.Key);
    }

    [Theory]
    [InlineData("val")]
    [InlineData("VAL")]
    [InlineData("clip")]
    public void Aucun_scenario_ne_detourne_Valorant_ni_le_presse_papiers(string key)
    {
        var catalog = new CommandCatalog([Named(key, new ScriptStep("piege.ps1"))]);
        Assert.IsType<CommandAction.Valorant>(catalog.ActionOf(catalog.Planets[1]));
        Assert.IsType<CommandAction.CopyItem>(catalog.ActionOf(catalog.Planets[4]));
        Assert.Empty(catalog.Extras);
    }

    [Fact]
    public void Sans_scenario_les_planetes_a_remplir_le_disent()
    {
        var catalog = new CommandCatalog([]);
        Assert.IsType<CommandAction.NotConfigured>(catalog.ActionOf(catalog.Planets[0]));
        Assert.Contains("scenarios.json", catalog.Planets[0].Description);
        Assert.Equal(new CommandAction.Open("ms-settings:storagesense"), catalog.ActionOf(catalog.Planets[5]));
    }

    [Fact]
    public void Le_menu_Demarrer_est_nettoye()
    {
        var apps = AppCatalog.Build([
            new("Spotify", @"C:\a\Spotify.lnk"), new("spotify", @"C:\b\Spotify.lnk"), new("Désinstaller Spotify", @"C:\a\u.lnk"),
            new("VALORANT", @"C:\Riot\VALORANT.lnk"), new(" ", "x"), new("Bloc-notes", @"C:\a\Notepad.lnk")]);
        Assert.Equal(["Spotify", "Bloc-notes"], apps.Select(a => a.Name));
        Assert.All(apps, a => Assert.True(a.IsApp));
        Assert.Equal(new CommandAction.Open(@"C:\a\Spotify.lnk"), new CommandCatalog([]).ActionOf(apps[0]));
    }
}

public class SessionContentTests
{
    private readonly UsageTracker _usage = new(new FakeClock());
    private readonly List<string> _clips = [];
    private readonly LauncherSession _session;
    private readonly SearchEngine _engine;

    public SessionContentTests()
    {
        _engine = new(new CommandCatalog([]).Planets, _usage);
        _engine.SetApps(AppCatalog.Build([new("Spotify", "s.lnk")]));
        _session = new(_engine, _usage, c => c.Key == "clip" ? _clips : null);
        _session.Show();
    }

    [Fact]
    public void Valider_le_presse_papiers_ouvre_d_abord_l_historique()
    {
        _clips.AddRange(["b", "a"]);
        _session.Type("clip");
        Assert.Null(_session.Launch());
        Assert.True(_session.IsInside);
        Assert.Equal("", _session.Query);
        Assert.Equal(["b", "a"], _session.Rows.Select(r => r.Name));
        _session.Move(1);
        Assert.Equal("a", _session.SelectedItem);
        Assert.Equal("clip", _session.Launch()!.Key);
        Assert.Equal(SceneMode.Hidden, _session.Mode);
    }

    [Fact]
    public void Un_historique_vide_ne_se_valide_pas()
    {
        _session.Type("clip");
        _session.Launch();
        Assert.Null(_session.Launch());
        Assert.True(_session.IsInside);
        Assert.Null(_session.SelectedItem);
        Assert.Equal(-1, _session.SelectedRow);
    }

    [Fact]
    public void Un_long_historique_defile()
    {
        _clips.AddRange(Enumerable.Range(0, 20).Select(i => $"t{i}"));
        _session.Type("clip");
        _session.Launch();
        for (var i = 0; i < 9; i++) _session.Move(1);
        Assert.Equal("t9", _session.SelectedItem);
        Assert.Equal(LauncherSession.MaxRows, _session.Rows.Count);
        Assert.Equal("t9", _session.Rows[_session.SelectedRow].Name);
        Assert.False(_session.SelectRow(0));
        Assert.Equal("t3", _session.SelectedItem);
        Assert.True(_session.SelectRow(_session.SelectedRow));
        _session.Move(-4);
        Assert.Equal("t19", _session.SelectedItem);
    }

    [Fact]
    public void Une_appli_se_lance_sans_changer_de_planete()
    {
        _session.Move(1);
        _session.Type("spoti");
        Assert.True(_session.Selected!.IsApp);
        Assert.Equal("val", _session.SelectedPlanet!.Key);
        Assert.Equal("#FF3355", _session.Rows[0].Color);
        _session.Enter();
        Assert.False(_session.IsInside);
        Assert.Equal("app:s.lnk", _session.Launch()!.Id);
        _session.Show();
        Assert.Equal("val", _session.Selected!.Key);
    }

    [Fact]
    public void Effacer_la_saisie_revient_a_la_planete()
    {
        _session.Type("spoti");
        _session.Type("");
        Assert.Equal("meta", _session.Selected!.Key);
        Assert.Empty(_session.Rows);
    }

    [Theory]
    [InlineData("a\r\n\t b", "a b")]
    [InlineData("court", "court")]
    public void Apercu_sur_une_ligne(string text, string expected) => Assert.Equal(expected, ClipboardHistory.Preview(text));

    [Fact]
    public void Apercu_long_coupe_sans_casser_un_emoji()
    {
        var preview = ClipboardHistory.Preview(new string('a', 89) + "🚀🚀");
        Assert.Equal(new string('a', 89) + "…", preview);
        Assert.EndsWith("…", ClipboardHistory.Preview(new string(' ', 5000) + "fin"));
    }

    [Fact]
    public void Le_resultat_copie_n_a_pas_de_separateur() => Assert.Equal("1234567,5", Calculator.FormatForCopy(1234567.5m));
}
