using BlackOrbital.Core;

namespace BlackOrbital.Tests;

public class CatalogTests
{
    private static Scenario Named(string key, params ScenarioStep[] steps) =>
        new(key, key.ToUpperInvariant(), "", "#19FF8C", "#0077B3", steps.Length > 0 ? [.. steps] : [new OpenStep("wt")]);

    private static IEnumerable<LauncherCommand> Personal(CommandCatalog catalog) =>
        catalog.Extras.Where(c => !c.Id.StartsWith(LauncherCommand.SystemPrefix, StringComparison.Ordinal));

    [Fact]
    public void Les_actions_systeme_ont_une_cle_unique_et_une_action()
    {
        var catalog = new CommandCatalog([]);
        Assert.Equal(SystemCommands.All.Count, catalog.Extras.Count);
        Assert.Distinct(catalog.Extras.Concat(catalog.Planets).Select(c => c.Key));
        Assert.All(catalog.Extras, c => Assert.True(c.IsLeaf && catalog.ActionOf(c) is CommandAction.Open or CommandAction.Power));
        var search = new SearchEngine(catalog.Planets, new UsageTracker(new FakeClock()), catalog.Extras);
        Assert.Equal("Éteindre", search.Search("eteindre")[0].Command.Name);
        Assert.Equal("Redémarrer", search.Search("reboot")[0].Command.Name);
    }

    [Fact]
    public void Un_scenario_personnel_passe_avant_une_action_systeme()
    {
        var catalog = new CommandCatalog([Named("son")]);
        Assert.Equal("scenario:son", Assert.Single(catalog.Extras, c => c.Key == "son").Id);
    }

    [Fact]
    public void Un_scenario_remplace_sa_planete_et_garde_sa_place()
    {
        var catalog = new CommandCatalog([Named("dev", new OpenStep("code"), new ScriptStep("a.ps1"))]);
        Assert.Equal(["meta", "val", "dev", "build", "clip", "clean", "focus"], catalog.Planets.Select(p => p.Key));
        var dev = catalog.Planets[2];
        Assert.Equal("dev", Assert.IsType<CommandAction.RunScenario>(catalog.ActionOf(dev)).Scenario.Key);
        Assert.Equal(["Ouvrir code", "Lancer a.ps1, après confirmation"], dev.Details!);
        Assert.Empty(Personal(catalog));
    }

    [Fact]
    public void Un_scenario_nouveau_se_trouve_par_la_recherche_sans_prendre_une_planete()
    {
        var catalog = new CommandCatalog([Named("musique")]);
        Assert.Equal(7, catalog.Planets.Count);
        Assert.Equal("musique", Assert.Single(Personal(catalog)).Key);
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
        Assert.Empty(Personal(catalog));
    }

    [Fact]
    public void Sans_scenario_les_planetes_a_remplir_le_disent()
    {
        var catalog = new CommandCatalog([]);
        Assert.IsType<CommandAction.NotConfigured>(catalog.ActionOf(catalog.Planets[0]));
        Assert.Contains("scenarios.json", catalog.Planets[0].Description);
        Assert.IsType<CommandAction.Storage>(catalog.ActionOf(catalog.Planets[5]));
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
        _session = new(_engine, _usage, c => c.Key == "clip" ? _clips.Select(PlanetItem.FromClipboard).ToList() : null);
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
        Assert.Equal("a", _session.SelectedItem?.Value);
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
        Assert.Null(_session.SelectedItem?.Value);
        Assert.Equal(-1, _session.SelectedRow);
    }

    [Fact]
    public void Un_long_historique_defile()
    {
        _clips.AddRange(Enumerable.Range(0, 20).Select(i => $"t{i}"));
        _session.Type("clip");
        _session.Launch();
        for (var i = 0; i < 9; i++) _session.Move(1);
        Assert.Equal("t9", _session.SelectedItem?.Value);
        Assert.Equal(LauncherSession.MaxRows, _session.Rows.Count);
        Assert.Equal("t9", _session.Rows[_session.SelectedRow].Name);
        Assert.False(_session.SelectRow(0));
        Assert.Equal("t3", _session.SelectedItem?.Value);
        Assert.True(_session.SelectRow(_session.SelectedRow));
        _session.Move(-4);
        Assert.Equal("t19", _session.SelectedItem?.Value);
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

public class WebSearchTests
{
    private readonly WebSearch _web = new(WebSearch.DefaultTemplate);

    [Theory]
    [InlineData("github.com/Minuitrx", "web:https://github.com/Minuitrx")]
    [InlineData("https://example.org/a?b=1", "web:https://example.org/a?b=1")]
    [InlineData("service-public.gouv.fr", "web:https://service-public.gouv.fr/")]
    [InlineData("été & hiver", "web:https://www.google.com/search?q=%C3%A9t%C3%A9%20%26%20hiver")]
    [InlineData("rapport.txt", "web:https://www.google.com/search?q=rapport.txt")]
    [InlineData("javascript:alert(1)", "web:https://www.google.com/search?q=javascript%3Aalert%281%29")]
    [InlineData("file:///c:/x", "web:https://www.google.com/search?q=file%3A%2F%2F%2Fc%3A%2Fx")]
    public void Construit_l_adresse(string query, string id) => Assert.Equal(id, _web.For(query)!.Id);

    [Fact]
    public void Se_desactive()
    {
        Assert.Null(new WebSearch("").For("bonjour"));
        Assert.NotNull(new WebSearch("").For("github.com"));
        Assert.Null(_web.For("a"));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("https://duckduckgo.com/?q={0}", true)]
    [InlineData("http://exemple.fr/?q={0}", false)]
    [InlineData("https://exemple.fr/", false)]
    [InlineData("calc.exe {0}", false)]
    public void Verifie_le_moteur(string template, bool valid) => Assert.Equal(valid, WebSearch.IsValid(template));

    [Fact]
    public void Arrive_en_dernier_et_n_entre_jamais_dans_l_usage()
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var session = new LauncherSession(new SearchEngine(catalog.Planets, usage, catalog.Extras, _web), usage);
        session.Show();
        session.Type("focus");
        Assert.True(session.Results[^1].Command.IsWeb);
        Assert.False(session.Selected!.IsWeb);
        session.Type("recette secrète");
        Assert.True(session.Selected!.IsWeb);
        Assert.Equal("focus", session.SelectedPlanet!.Key);
        var command = session.Launch()!;
        Assert.IsType<CommandAction.Browse>(catalog.ActionOf(command));
        Assert.DoesNotContain("secr", usage.ToJson());
        Assert.DoesNotContain("web:", usage.ToJson());
    }

    [Fact]
    public void Un_moteur_invalide_est_refuse()
    {
        Assert.NotNull(LauncherSettings.Parse("""{"recherche":"http://a/{0}"}""").Warning);
        Assert.Equal("", LauncherSettings.Parse("""{"recherche":""}""").Search);
        Assert.Equal(WebSearch.DefaultTemplate, LauncherSettings.Parse(LauncherSettings.DefaultJson).Search);
    }
}

public sealed class StorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("orbital").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private void Put(string path, int bytes)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, new byte[bytes]);
    }

    [Fact]
    public void Mesure_les_dossiers_et_garde_les_plus_gros_fichiers()
    {
        Put("Videos/a.mkv", 5000);
        Put("Videos/sous/b.mkv", 3000);
        Put("Documents/c.txt", 10);
        Put("racine.iso", 4000);
        var scan = StorageScan.Run(_root, 3, default);
        Assert.Equal([("Videos", 8000L), ("Documents", 10L)], scan.Folders.Select(f => (Path.GetFileName(f.Path), f.Bytes)));
        Assert.Equal(["a.mkv", "racine.iso", "b.mkv"], scan.Files.Select(f => Path.GetFileName(f.Path)));
    }

    [Fact]
    public void Ne_suit_pas_les_liens()
    {
        Put("Videos/a.mkv", 5000);
        Directory.CreateSymbolicLink(Path.Combine(_root, "Videos", "boucle"), _root);
        Directory.CreateSymbolicLink(Path.Combine(_root, "copie"), Path.Combine(_root, "Videos"));
        var scan = StorageScan.Run(_root, 5, default);
        Assert.Equal(5000, Assert.Single(scan.Folders).Bytes);
        Assert.Single(scan.Files);
    }

    [Fact]
    public void S_arrete_quand_on_le_demande()
    {
        Put("a/b.txt", 1);
        Assert.Throws<OperationCanceledException>(() => StorageScan.Run(_root, 5, new CancellationToken(true)));
    }

    [Theory]
    [InlineData(0, "0 o")]
    [InlineData(900 * 1024L, "900 Ko")]
    [InlineData(1536L * 1024 * 1024, "1,5 Go")]
    [InlineData(42L * 1024 * 1024 * 1024, "42 Go")]
    public void Ecrit_les_tailles(long bytes, string expected) => Assert.Equal(expected, StorageScan.Format(bytes));

    [Fact]
    public void Presente_d_abord_l_espace_libre_et_la_corbeille()
    {
        const long go = 1024L * 1024 * 1024;
        var scan = new StorageScan([new("/u/Downloads", 40 * go), new("/u/vide", 10)], [new("/u/Videos/film.mkv", 12 * go), new("/u/x.txt", 5)]);
        var items = new StorageReport("C:", 9 * go, 900 * go, 3 * go, scan).ToItems();
        Assert.Equal(["C: 9,0 Go libres sur 900 Go", "3,0 Go · Corbeille", "12 Go · film.mkv", "40 Go · Téléchargements"], items.Select(i => i.Name));
        Assert.Equal(StorageReport.EmptyTrash, items[1].Value);
        Assert.Equal(3, new StorageReport("C:", 9 * go, 900 * go, 0, scan).ToItems().Count);
    }

    [Fact]
    public void La_mesure_arrive_dans_la_planete_ouverte()
    {
        IReadOnlyList<PlanetItem> content = StorageReport.Pending;
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(new CommandCatalog([]).Planets, usage), usage, c => c.Key == "clean" ? content : null);
        session.Show();
        session.Type("clean");
        Assert.Null(session.Launch());
        Assert.Null(session.Launch());
        Assert.True(session.IsInside);
        content = [new("a", "", "Ouvrir", "x"), new("b", "", "Ouvrir", "y")];
        session.Refresh();
        Assert.Equal(["a", "b"], session.Rows.Select(r => r.Name));
        Assert.Equal("clean", session.Launch()!.Key);
    }
}
