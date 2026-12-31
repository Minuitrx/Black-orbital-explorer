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
        Assert.All(catalog.Extras, c => Assert.True(c.IsLeaf && catalog.ActionOf(c) is CommandAction.Open or CommandAction.Power or CommandAction.Edit or CommandAction.Terminal));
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
        Assert.Contains(catalog.Planets[0].Details!, d => d.Contains("meta = "));
        Assert.IsType<CommandAction.Storage>(catalog.ActionOf(catalog.Planets[5]));
    }

    [Fact]
    public void Les_outils_de_Windows_existent_et_ont_une_cle_unique()
    {
        var keys = SystemCommands.All.Select(c => c.Command.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // Sous Windows, un nom mal écrit serait retiré en silence : tous ceux-ci doivent y être.
        Assert.Superset(new HashSet<string>
        {
            "taches", "services", "evenements", "periph", "disques", "cartes", "regedit", "compmgmt", "taskschd", "wf", "certmgr", "resmon", "msinfo32",
            "msconfig", "variables", "gpedit", "secpol", "lusrmgr"
        }, keys.ToHashSet());
    }

    [Theory]
    [InlineData("gpedit", "Stratégie de groupe locale")]
    [InlineData("pare-feu", "Pare-feu avancé")]
    [InlineData("planificateur", "Planificateur de tâches")]
    [InlineData("certif", "Certificats de l’utilisateur")]
    [InlineData("variables", "Variables d’environnement")]
    [InlineData("imprim", "Imprimantes et scanners")]
    public void Une_console_se_trouve_par_son_nom_ou_son_outil(string query, string expected)
    {
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, new UsageTracker(TimeProvider.System), catalog.Extras);
        Assert.Equal(expected, engine.Search(query)[0].Command.Name);
    }

    [Fact]
    public void Le_bouton_dit_ce_qu_il_fait()
    {
        var catalog = new CommandCatalog([Named("dev", new OpenStep("wt"))]);
        Assert.Equal(["Configurer", "Lancer", "Lancer", "Configurer", "Ouvrir", "Ouvrir", "Configurer"], catalog.Planets.Select(p => p.Verb));
        Assert.Equal("Exécuter", LauncherCommand.ForTerminal("> ipconfig")!.Verb);
        Assert.Equal("Afficher", LauncherCommand.ForWindow(1, "Notes", "notepad").Verb);
        Assert.Equal("Ouvrir", catalog.Extras.First(e => e.Key == "lock").Verb);
        Assert.Equal("Lancer", new LauncherCommand(LauncherCommand.AppPrefix + "x", "", "Spotify").Verb);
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
        _engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", "s.lnk")])));
        _session = new(_engine, _usage, c => c.Key == "clip" ? _clips.Select(PlanetItem.FromClipboard).ToList() : null);
        _session.Show();
    }

    [Fact]
    public void Le_texte_choisi_se_lit_en_entier()
    {
        _clips.AddRange(["court", "première ligne\nfacture 42\nfin", new string('x', 9000)]);
        _session.Type("clip");
        Assert.Null(_session.Whole);
        _session.Launch();
        Assert.Equal("court", _session.Whole);
        _session.Move(1);
        Assert.Equal(_clips[1], _session.Whole);
        _session.Move(1);
        Assert.Equal(1500, _session.Whole!.Length);
        _session.Type("clip facture");
        Assert.Equal(_clips[1], _session.Whole);
        _session.Type("192.168.1.1/24");
        Assert.Null(_session.Whole);
        _session.Type("spotify");
        Assert.Null(_session.Whole);
        _session.Type("> ipconfig /all");
        Assert.Equal("ipconfig /all", _session.Whole);
        _session.Type("");
        Assert.Null(_session.Whole);
    }

    [Theory]
    [InlineData("spotify", "s.lnk")]
    [InlineData(@"C:\Windows", @"C:\Windows")]
    [InlineData("> ipconfig", "ipconfig")]
    [InlineData("rdp srv01", "srv01")]
    [InlineData("meta", null)]
    [InlineData("volume 30", null)]
    public void Ctrl_C_copie_ce_que_la_ligne_designe(string query, string? expected) =>
        Assert.Equal(expected, new CommandCatalog([]).TextOf(_engine.Search(query)[0].Command));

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
    public void Pese_chaque_programme_sauf_ceux_de_Riot_et_de_Windows()
    {
        Put("Program Files/Outil/a.exe", 30);
        Put("Program Files/Riot Vanguard/x.sys", 99);
        Put("Program Files (x86)/Steam/steamapps/common/Jeu A/data.pak", 500);
        Put("Program Files (x86)/Steam/steamapps/common/Jeu B/data.pak", 200);
        Put("Riot Games/VALORANT/x.pak", 999);
        Put("Windows/System32/a.dll", 999);
        Put("Perso/x.bin", 40);
        Put("Leger/x.bin", 5);
        var steps = StorageScan.Weigh(ProgramFolders.Find(_root).Append(Path.Combine(_root, "disparu")), 10, TimeSpan.FromMilliseconds(20), default).ToList();
        Assert.True(steps[^1].Complete);
        Assert.All(steps.SkipLast(1), s => Assert.False(s.Complete));
        Assert.Equal([("Jeu A", 500L), ("Jeu B", 200L), ("Perso", 40L), ("Outil", 30L)], steps[^1].Found.Select(p => (Path.GetFileName(p.Path), p.Bytes)));
    }

    [Fact]
    public void Peser_s_arrete_quand_on_le_demande()
    {
        Put("Perso/x.bin", 40);
        Assert.Throws<OperationCanceledException>(() =>
            StorageScan.Weigh(ProgramFolders.Find(_root), 1, TimeSpan.FromMilliseconds(20), new CancellationToken(true)).ToList());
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
        var items = new StorageReport("C:", 9 * go, 900 * go, 3 * go, scan, [new("/p/Gros Jeu", 60 * go), new("/p/Petit outil", go / 2)]).ToItems();
        Assert.Equal(["C: 9,0 Go libres sur 900 Go", "3,0 Go · Corbeille", "60 Go · Gros Jeu", "40 Go · Téléchargements", "12 Go · film.mkv"], items.Select(i => i.Name));
        Assert.Equal("", new StorageReport("C:", go, go, 0, scan, [], Complete: false).ToItems()[1].Value);
        Assert.Equal((StorageReport.EmptyTrash, StorageReport.InstalledApps, "/u/Videos/film.mkv"), (items[1].Value, items[2].Value, items[4].Value));
        Assert.Equal(3, new StorageReport("C:", 9 * go, 900 * go, 0, scan, []).ToItems().Count);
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
        session.Move(1);
        content = [new("a", "", "Ouvrir", "x"), new("nouveau", "", "Ouvrir", "n"), new("b", "", "Ouvrir", "y")];
        session.Refresh();
        Assert.Equal("b", session.SelectedItem!.Name);
        Assert.Equal("clean", session.Launch()!.Key);
    }
}

public class QuickAnswersTests
{
    private static string[] Names(string query) => QuickAnswers.For(query).Select(a => a.Name).ToArray();

    [Theory]
    [InlineData("192.168.1.10/26", "192.168.1.0/26", "255.255.255.192", "192.168.1.1 - 192.168.1.62", "192.168.1.63", "0.0.0.63", "Privée (RFC 1918)")]
    [InlineData("192.168.1.10 255.255.255.192", "192.168.1.0/26", "255.255.255.192", "192.168.1.1 - 192.168.1.62", "192.168.1.63", "0.0.0.63", "Privée (RFC 1918)")]
    [InlineData("172.20.5.9/12", "172.16.0.0/12", "255.240.0.0", "172.16.0.1 - 172.31.255.254", "172.31.255.255", "0.15.255.255", "Privée (RFC 1918)")]
    [InlineData("8.8.8.8/32", "8.8.8.8/32", "255.255.255.255", "8.8.8.8 - 8.8.8.8", "8.8.8.8", "0.0.0.0", "Publique")]
    [InlineData("10.0.0.4/31", "10.0.0.4/31", "255.255.255.254", "10.0.0.4 - 10.0.0.5", "10.0.0.5", "0.0.0.1", "Privée (RFC 1918)")]
    [InlineData("1.2.3.4/0", "0.0.0.0/0", "0.0.0.0", "0.0.0.1 - 255.255.255.254", "255.255.255.255", "255.255.255.255", "Publique")]
    public void Decoupe_un_sous_reseau(string query, params string[] expected) => Assert.Equal(expected, Names(query));

    [Fact]
    public void Compte_les_adresses() => Assert.Contains("62 adresses", QuickAnswers.For("192.168.1.10/26")[2].Description);

    [Theory]
    [InlineData("1000 go en to", "1 To")]
    [InlineData("1 gio en mio", "1 024 Mio")]
    [InlineData("100 mbit en mo", "12,5 Mo")]
    [InlineData("1,5 to en go", "1 500 Go")]
    public void Convertit_une_taille(string query, string expected) => Assert.Equal(expected, Assert.Single(Names(query)).Replace('\u202F', ' ').Replace('\u00A0', ' '));

    [Fact]
    public void Explique_l_ecart_entre_disque_et_Windows()
    {
        Assert.Equal("1 000 Go", Names("1 to")[0].Replace('\u202F', ' ').Replace('\u00A0', ' '));
        Assert.Equal("931,32 Gio", Names("1 to")[1]);
    }

    [Theory]
    [InlineData("0xFF")]
    [InlineData("0b11111111")]
    [InlineData("255 hex")]
    [InlineData("255 en binaire")]
    public void Change_de_base(string query) => Assert.Equal(["255", "0xFF", "0b11111111"], Names(query));

    [Fact]
    public void Decoupe_un_reseau_en_sous_reseaux()
    {
        Assert.Equal(["192.168.1.0/26", "192.168.1.64/26", "192.168.1.128/26", "192.168.1.192/26"], Names("192.168.1.10/24 en /26"));
        Assert.Equal("192.168.1.65 - 192.168.1.126", QuickAnswers.For("192.168.1.0/24 en 26")[1].Description);
        Assert.Equal(["10.0.0.0/32", "10.0.0.1/32"], Names("10.0.0.0/31 en /32"));
        Assert.Equal("255.192.0.0/10", Names("0.0.0.0/0 en /10")[^1]);
    }

    [Theory]
    [InlineData("port 3389", "3389 · RDP, bureau à distance")]
    [InlineData("Port ldaps", "636 · LDAPS, Active Directory chiffré")]
    [InlineData("port telephonie", "5060 · SIP, téléphonie")]
    public void Retrouve_un_port(string query, string expected) => Assert.Equal(expected, Assert.Single(Names(query)));

    private static readonly TimeZoneInfo s_plusOne = TimeZoneInfo.CreateCustomTimeZone("essai", TimeSpan.FromHours(1), "essai", "essai");
    private static readonly DateTimeOffset s_now = new(2027, 1, 3, 12, 0, 0, TimeSpan.Zero);

    private static List<string> Tools(string query) => QuickAnswers.Tool(query, s_now, s_plusOne)!.Select(r => r.Value).ToList();

    [Fact]
    public void Encode_et_decode_du_base64()
    {
        Assert.Equal(["w6l0w6k=", "6QB0AOkA"], Tools("base64 été"));
        Assert.Equal("été", Tools("base64 w6l0w6k=")[0]);
        // Une commande passée à PowerShell est en UTF-16.
        Assert.Equal("Get-Date", Tools("b64 RwBlAHQALQBEAGEAdABlAA==")[0]);
        // « test » est du base64 valide, mais ne se lit pas : seul l'encodage est proposé.
        Assert.Equal("dGVzdA==", Tools("base64 test")[0]);
    }

    [Fact]
    public void Calcule_une_empreinte_et_une_adresse()
    {
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Tools("sha256 abc")[0]);
        Assert.Equal(["a b&c", "a%2520b%2526c"], Tools("url a%20b%26c"));
        Assert.Equal(["%C3%A9t%C3%A9"], Tools("url été"));
    }

    [Fact]
    public void Lit_une_date_Unix()
    {
        Assert.Equal(["01/01/2025 01:00:00", "01/01/2025 00:00:00", "1735689600"], Tools("epoch 1735689600"));
        Assert.Equal(Tools("epoch 1735689600"), Tools("epoch 1735689600123"));
        Assert.Equal(["1798977600", "03/01/2027 13:00:00", "03/01/2027 12:00:00"], Tools("epoch"));
        Assert.Null(QuickAnswers.Tool("epoch 9223372036854775807", s_now, s_plusOne));
        Assert.Null(QuickAnswers.Tool("epoch demain", s_now, s_plusOne));
    }

    [Fact]
    public void Donne_un_identifiant_neuf_a_chaque_fois()
    {
        var id = Tools("uuid");
        Assert.True(Guid.TryParse(id[0], out var first) && Guid.TryParse(id[1], out var second) && first == second);
        Assert.NotEqual(id[0], Tools("guid")[0]);
    }

    [Theory]
    [InlineData("base64")]
    [InlineData("sha256")]
    [InlineData("url")]
    [InlineData("uuid v4")]
    [InlineData("urlaub")]
    public void Un_outil_sans_texte_laisse_la_recherche(string query) => Assert.Null(QuickAnswers.Tool(query, s_now, s_plusOne));

    [Theory]
    [InlineData("sha256 ")]
    [InlineData("base64 ")]
    [InlineData("url ")]
    public void Un_texte_coupe_par_la_saisie_est_signale(string tool)
    {
        var typed = new QueryEditor();
        typed.Paste(tool + string.Concat(Enumerable.Repeat("YWFh", 600)));
        var rows = QuickAnswers.For(typed.Text);
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Contains($"coupé à {QueryEditor.MaxLength}", r.Description));
        if (tool == "base64 ") Assert.Equal(new string('a', 762), rows[0].Value);
        Assert.DoesNotContain(QuickAnswers.For(tool + "YWFh"), r => r.Description.Contains("coupé"));
    }

    private static string FakeWindows(int code) => code switch
    {
        5 => "Accès refusé.\r\n",
        unchecked((int)0x80004005) => "Erreur non spécifiée",
        500 => "Le profil utilisateur ne peut pas être chargé.",
        _ => $"Unknown error (0x{code:x})"
    };

    [Theory]
    [InlineData("erreur 5")]
    [InlineData("Erreur 0x5")]
    [InlineData("err 0x80070005")]
    [InlineData("0x80070005")]
    [InlineData("code -2147024891")]
    [InlineData("erreur 2147942405")]
    public void Un_code_d_erreur_se_lit_sous_toutes_ses_formes(string query)
    {
        var rows = QuickAnswers.Error(query, FakeWindows)!;
        Assert.Equal(["Accès refusé.", "5", "0x80070005"], rows.Select(r => r.Value));
    }

    [Fact]
    public void Un_long_message_se_lit_sur_deux_lignes_et_se_copie_en_entier()
    {
        const string message = "Le processus ne peut pas accéder au fichier car ce fichier est utilisé par un autre processus.";
        var row = QuickAnswers.Error("erreur 32", _ => message)![0];
        Assert.Equal(("Le processus ne peut pas accéder au", "fichier car ce fichier est utilisé par un autre processus.", message), (row.Name, row.Description, row.Value));
        Assert.Equal(new string('x', 60), QuickAnswers.Error("erreur 32", _ => new string('x', 60))![0].Name);
    }

    [Fact]
    public void Un_code_complet_garde_ses_deux_ecritures() =>
        Assert.Equal(["Erreur non spécifiée", "0x80004005", "-2147467259"], QuickAnswers.Error("0x80004005", FakeWindows)!.Select(r => r.Value));

    [Theory]
    [InlineData("0xC000006A", "mauvais mot de passe")]
    [InlineData("erreur 0xc0000234", "verrouillé")]
    [InlineData("erreur -1073741819", "planté")]
    [InlineData("0x800F081F", "/Source")]
    public void Les_codes_que_Windows_n_explique_pas_sont_connus(string query, string expected) =>
        Assert.Contains(expected, QuickAnswers.Error(query, FakeWindows)![0].Value);

    [Fact]
    public void Un_code_web_se_lit_seul_ou_avec_celui_de_Windows()
    {
        Assert.Equal("503 · Service indisponible", Assert.Single(QuickAnswers.Error("http 503", FakeWindows)!).Name);
        Assert.Equal("404 · Page introuvable", Assert.Single(QuickAnswers.Error("erreur 404", FakeWindows)!).Name);
        Assert.Equal(["Le profil utilisateur ne peut pas être chargé.", "500", "0x800701F4", "500 · Erreur interne du serveur"],
            QuickAnswers.Error("erreur 500", FakeWindows)!.Select(r => r.Value));
    }

    [Theory]
    [InlineData("erreur")]
    [InlineData("erreur disque")]
    [InlineData("erreur 99999")]
    [InlineData("erreur 9999999999")]
    [InlineData("erreur -9999999999")]
    [InlineData("http 999")]
    [InlineData("0xff")]
    [InlineData("0x89999999")]
    [InlineData("code")]
    [InlineData("code 2024 projet")]
    public void Un_code_inconnu_laisse_la_place_au_reste(string query) => Assert.Null(QuickAnswers.Error(query, FakeWindows));

    [Fact]
    public void Windows_donne_lui_meme_le_message()
    {
        if (!OperatingSystem.IsWindows()) return;
        var rows = QuickAnswers.For("erreur 0x80070005");
        Assert.Equal(3, rows.Count);
        Assert.Equal(System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(5).Trim(), rows[0].Value);
        Assert.Null(QuickAnswers.Error("erreur 0x8FFFFFF1", System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage));
    }

    [Theory]
    [InlineData("chmod 754")]
    [InlineData("chmod rwxr-xr--")]
    public void Traduit_des_droits(string query)
    {
        var items = QuickAnswers.For(query);
        Assert.Equal(["754", "rwxr-xr--", "Propriétaire rwx", "Groupe r-x", "Autres r--"], items.Select(i => i.Name));
        Assert.Equal("lire, exécuter", items[3].Description);
    }

    [Theory]
    [InlineData("date 3/1/2027", "dimanche 3 janvier 2027", "Dans 4 jours", "Semaine 53")]
    [InlineData("date 2026-12-30", "mercredi 30 décembre 2026", "Aujourd'hui", "Semaine 53")]
    [InlineData("dans 2 semaines", "mercredi 13 janvier 2027", "Dans 14 jours", "Semaine 2")]
    [InlineData("dans 2 mois", "dimanche 28 février 2027", "Dans 60 jours", "Semaine 8")]
    [InlineData("il y a 1 an", "mardi 30 décembre 2025", "Il y a 365 jours", "Semaine 1")]
    public void Calcule_une_date(string query, string day, string gap, string week)
    {
        var items = QuickAnswers.Date(query, new DateOnly(2026, 12, 30))!;
        Assert.Equal((day, gap, week), (items[0].Name, items[0].Description, items[3].Name));
    }

    [Theory]
    [InlineData("port 4")]
    [InlineData("port forza")]
    [InlineData("chmod 888")]
    [InlineData("date 31/2/2027")]
    [InlineData("dans 9999 ans")]
    [InlineData("il y a 9999 années")]
    [InlineData("dans 45 minutes")]
    [InlineData("10.0.0.0/8 en /24")]
    [InlineData("10.0.0.0/24 en /24")]
    [InlineData("")]
    [InlineData("dev")]
    [InlineData("300.1.1.1/24")]
    [InlineData("10.0.0.1/33")]
    [InlineData("10.0.0.1 255.0.255.0")]
    [InlineData("10.0.0.1")]
    [InlineData("7 zip")]
    [InlineData("0x11111111111111111")]
    [InlineData("99999999999999999999999999999 to")]
    public void Se_tait_sinon(string query) => Assert.Empty(QuickAnswers.For(query));

    [Fact]
    public void La_reponse_choisie_est_celle_qui_se_copie()
    {
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(new CommandCatalog([]).Planets, usage), usage);
        session.Show();
        session.Type("192.168.1.10/26");
        Assert.Equal("192.168.1.0/26", session.Answer);
        session.Move(1);
        Assert.Equal("255.255.255.192", session.Answer);
        Assert.False(session.SelectRow(3));
        Assert.Equal("192.168.1.63", session.Answer);
        session.Move(-4);
        Assert.Equal("Privée (RFC 1918)", session.Answer);
        Assert.Null(session.Launch());
        session.Type("45*2");
        Assert.Equal("90", session.Answer);
        session.Type("dev");
        Assert.Null(session.Answer);
        session.Hide();
        Assert.Null(session.Answer);
    }
}

public sealed class FileIndexTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("orbital").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private void Put(string path)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "");
    }

    [Fact]
    public void Lit_les_noms_sans_le_bruit()
    {
        Put("CV 2026.pdf");
        Put("Projet/plan.docx");
        Put("Projet/~$plan.docx");
        Put("Projet/node_modules/x/index.js");
        Put(".git/HEAD");
        var files = FileIndex.Read([_root, _root, "", "/nulle/part"], default);
        Assert.Equal(["CV 2026.pdf", "Projet", "plan.docx"], files.Select(f => f.Name).Order(StringComparer.Ordinal));
        Assert.All(files, f => Assert.True(f.IsFile && f.IsLeaf));
        Assert.Equal(Path.Combine(Path.GetFileName(_root), "Projet"), files.Single(f => f.Name == "plan.docx").Description);
        Assert.Equal(new CommandAction.Open(Path.Combine(_root, "CV 2026.pdf")), new CommandCatalog([]).ActionOf(files.Single(f => f.Name.StartsWith("CV"))));
    }

    [Fact]
    public void Retient_les_derniers_fichiers_modifies()
    {
        var start = new DateTime(2099, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 230; i++)
        {
            Put($"Dossier/fichier {i:000}.{(i % 2 == 0 ? "pdf" : "txt")}");
            File.SetLastWriteTimeUtc(Path.Combine(_root, $"Dossier/fichier {i:000}.{(i % 2 == 0 ? "pdf" : "txt")}"), start.AddMinutes(i));
        }
        var recent = new List<LauncherCommand>();
        FileIndex.Read([_root], default, recent);
        Assert.Equal(200, recent.Count);
        Assert.Equal(["fichier 229.txt", "fichier 228.pdf", "fichier 227.txt"], recent.Take(3).Select(f => f.Name));
        Assert.Equal("fichier 030.pdf", recent[^1].Name);
        Assert.DoesNotContain(recent, f => f.Name == "Dossier");
        Assert.Matches(@"^\d\d/\d\d \d\d:\d\d · .*Dossier$", recent[0].Description);

        var engine = new SearchEngine(new CommandCatalog([]).Planets, new UsageTracker(new FakeClock()));
        engine.SetRecent(SearchList.From(recent));
        Assert.Equal(recent, engine.Search("récents").Select(r => r.Command));
        Assert.All(engine.Search("recents pdf"), r => Assert.EndsWith(".pdf", r.Command.Name));
        Assert.Equal("fichier 100.pdf", engine.Search("recents 100")[0].Command.Name);
        Assert.Empty(engine.Search("recents zorglub"));
        Assert.True(SearchEngine.AsksRecent("Récents pdf"));
        Assert.False(SearchEngine.AsksRecent("recentrer"));
    }

    [Fact]
    public void S_arrete_quand_un_jeu_demarre()
    {
        Put("a.txt");
        Assert.Throws<OperationCanceledException>(() => FileIndex.Read([_root], new CancellationToken(true)));
    }

    [Fact]
    public void Une_appli_passe_avant_un_fichier_du_meme_nom()
    {
        var engine = new SearchEngine(new CommandCatalog([]).Planets, new UsageTracker(new FakeClock()));
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", "s.lnk")])));
        engine.SetFiles(SearchList.From([new("file:/m/Spotify", "", "Spotify"), new("file:/m/rapport.pdf", "", "rapport.pdf")]));
        Assert.Equal(["app:s.lnk", "file:/m/Spotify"], engine.Search("spotify").Select(r => r.Command.Id));
        Assert.DoesNotContain(engine.Search("ra"), r => r.Command.IsFile);
        Assert.Single(engine.Search("rapport"));
    }

    [Fact]
    public void Les_fichiers_se_desactivent()
    {
        Assert.True(LauncherSettings.Parse(LauncherSettings.DefaultJson).Files);
        Assert.False(LauncherSettings.Parse("""{"fichiers":false}""").Files);
    }
}

public class WindowTests
{
    [Fact]
    public void Une_fenetre_ouverte_se_retrouve_par_son_titre()
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, usage);
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", "s.lnk")])));
        engine.SetWindows(SearchList.From([LauncherCommand.ForWindow(-42, "Spotify", "Spotify"), LauncherCommand.ForWindow(7, "Devis Martin - Word", "WINWORD")]));
        Assert.Equal(["app:s.lnk", "win:-42"], engine.Search("spotify").Select(r => r.Command.Id));

        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type("devis");
        Assert.Equal(("Devis Martin - Word", "Fenêtre ouverte · WINWORD", "Afficher"), (session.Rows[0].Name, session.Rows[0].Description, session.Rows[0].Action));
        var launched = session.Launch()!;
        Assert.Equal(new CommandAction.SwitchTo(7), catalog.ActionOf(launched));
        Assert.Equal(new CommandAction.SwitchTo(-42), catalog.ActionOf(LauncherCommand.ForWindow(-42, "x", "y")));
        Assert.DoesNotContain("win:", usage.ToJson());

        engine.SetWindows(SearchList.From([]));
        Assert.DoesNotContain(engine.Search("devis"), r => r.Command.IsWindow);
    }
}

public class LateListTests
{
    private static LauncherSession Typed(string query, out SearchEngine engine)
    {
        var usage = new UsageTracker(new FakeClock());
        engine = new SearchEngine(new CommandCatalog([]).Planets, usage, null, new WebSearch(WebSearch.DefaultTemplate));
        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type(query);
        return session;
    }

    [Fact]
    public void Une_liste_qui_arrive_pendant_la_frappe_complete_les_resultats()
    {
        var session = Typed("spoti", out var engine);
        Assert.True(session.Selected!.IsWeb);
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", "s.lnk")])));
        Assert.True(session.Refresh());
        Assert.Equal(("app:s.lnk", 0, 2), (session.Selected!.Id, session.SelectedRow, session.Rows.Count));
        Assert.False(session.Refresh());
    }

    [Fact]
    public void La_ligne_choisie_reste_choisie_quand_une_liste_arrive()
    {
        var session = Typed("", out var engine);
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Rapporteur", "r.lnk")])));
        session.Type("rapport");
        engine.SetFiles(SearchList.From([new("file:/m/Rapport", "", "Rapport"), new("file:/m/rapport.pdf", "", "rapport.pdf")]));
        Assert.True(session.Refresh());
        Assert.Equal("app:r.lnk", session.Selected!.Id);
        Assert.Equal("Rapporteur", session.Rows[session.SelectedRow].Name);
    }

    [Fact]
    public void En_orbite_ou_sur_un_calcul_une_liste_ne_change_rien()
    {
        foreach (var query in new[] { "", "2+2", "chmod 754" })
        {
            var session = Typed(query, out var engine);
            engine.SetApps(SearchList.From(AppCatalog.Build([new("2+2", "s.lnk"), new("chmod 754", "c.lnk")])));
            Assert.False(session.Refresh());
        }
    }
}

public class HelpTests
{
    [Fact]
    public void L_aide_defile_et_propose_des_exemples_qui_marchent()
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Bloc-notes", "b.lnk")])));
        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type("? tout");
        var count = QuickAnswers.For("aide tout").Count;
        Assert.Equal(LauncherSession.MaxRows, session.Rows.Count);
        Assert.Equal($"1 sur {count}", session.Position);
        session.Move(-1);
        Assert.Equal((LauncherSession.MaxRows - 1, $"{count} sur {count}", QuickAnswers.For("? tout")[^1].Value), (session.SelectedRow, session.Position, session.Answer));
        session.SelectRow(0);
        Assert.Equal(session.Rows[session.SelectedRow].Name, session.Answer);
        Assert.Equal(ItemUse.Try, session.AnswerUse);

        foreach (var example in QuickAnswers.For("? tout"))
        {
            session.Type(example.Value);
            Assert.NotEqual(ItemUse.Try, session.AnswerUse);
            Assert.True(session.Answer is not null || session.Rows.Count > 0, example.Value);
        }
        session.Type("45*2");
        Assert.NotEqual(ItemUse.Try, session.AnswerUse);
        Assert.Null(session.Position);
    }

    [Fact]
    public void Les_traits_comparent_les_tailles()
    {
        const long go = 1024L * 1024 * 1024;
        var items = new StorageReport("C:", 25 * go, 100 * go, 10 * go, new([new("/u/Downloads", 40 * go)], [new("/u/film.mkv", 20 * go)]), []).ToItems();
        Assert.Equal([.75f, .25f, 1f, .5f], items.Select(i => i.Share));
        Assert.Equal(0, new StorageReport("C:", 0, 0, 0, new([], []), []).ToItems()[0].Share);
    }
}

public class LooseMatchTests
{
    [Fact]
    public void Des_lettres_eparpillees_ne_servent_qu_en_dernier_recours()
    {
        var engine = new SearchEngine(new CommandCatalog([]).Planets, new UsageTracker(new FakeClock()));
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Python Module Docs", "p.lnk"), new("Visual Studio", "v.lnk")])));
        Assert.DoesNotContain(engine.Search("mode"), r => r.Command.IsApp);
        Assert.Equal("app:v.lnk", engine.Search("vsual")[0].Command.Id);
    }

    [Fact]
    public void Chaque_reponse_garde_son_repere()
    {
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(new CommandCatalog([]).Planets, usage), usage);
        session.Show();
        session.Type("192.168.1.10/26");
        Assert.Equal("Masque", session.Rows[1].Aside);
        session.Type("dev");
        Assert.Equal("", session.Rows[0].Aside);
    }
}

public class TypoTests
{
    [Theory]
    [InlineData("firefxo")]
    [InlineData("firfox")]
    [InlineData("firrefox")]
    [InlineData("firegox")]
    [InlineData("firefoxx")]
    [InlineData("morzilla")]
    public void Pardonne_une_faute(string typed) => Assert.InRange(FuzzyMatcher.Score(typed, "Mozilla Firefox"), 1, FuzzyMatcher.Contained - 1);

    [Theory]
    [InlineData("gerefox")]
    [InlineData("fierfxo")]
    [InlineData("fur")]
    [InlineData("firefoxxx")]
    [InlineData("zorgl")]
    public void Mais_pas_deux(string typed) => Assert.Equal(0, FuzzyMatcher.Score(typed, "Mozilla Firefox"));
}

public class AdminToolTests
{
    [Fact]
    public void Ip_montre_d_abord_la_carte_qui_mene_a_internet()
    {
        NetworkCard[] cards =
        [
            new("vEthernet", ["172.20.0.1/20"], [], [], "00-15-5D-00-00-01"),
            new("Ethernet", ["192.168.1.10/24"], ["192.168.1.1"], ["1.1.1.1"], "AA-BB-CC-DD-EE-FF"),
            new("Wi-Fi", [], [], [], "11-22-33-44-55-66")
        ];
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(new CommandCatalog([]).Planets, usage), usage, null, q => NetworkAnswers.Asks(q) ? NetworkAnswers.Describe("TOUR", cards) : null);
        session.Show();
        session.Type("ip");
        Assert.Equal(["192.168.1.10/24", "192.168.1.1", "1.1.1.1", "AA-BB-CC-DD-EE-FF", "172.20.0.1/20", "00-15-5D-00-00-01", "TOUR"], session.Rows.Select(r => r.Name));
        Assert.Equal("192.168.1.10", session.Answer);
    }

    [Fact]
    public void Ip_repond_meme_sans_reseau()
    {
        Assert.Single(NetworkAnswers.Describe("TOUR", []));
        Assert.NotEmpty(NetworkAnswers.Read());
    }

    [Theory]
    [InlineData("mdp", 16)]
    [InlineData("MDP 24", 24)]
    [InlineData("mdp 2", 8)]
    [InlineData("mdp 999", 64)]
    public void Tire_un_mot_de_passe(string query, int length)
    {
        var items = QuickAnswers.For(query);
        Assert.All(items, i =>
        {
            Assert.Equal((length, ItemUse.CopySecret), (i.Value.Length, i.Use));
            Assert.True(i.Value.Any(char.IsLower) && i.Value.Any(char.IsUpper) && i.Value.Any(char.IsDigit));
            Assert.DoesNotContain(i.Value, c => "0O1lI".Contains(c));
        });
        Assert.Contains(items[0].Value, c => !char.IsLetterOrDigit(c));
        Assert.All(items[1].Value, c => Assert.True(char.IsLetterOrDigit(c)));
        Assert.NotEqual(items[0].Value, QuickAnswers.For(query)[0].Value);
    }

    [Fact]
    public void Un_mot_de_passe_reste_un_secret_jusqu_a_la_copie()
    {
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(new CommandCatalog([]).Planets, usage), usage);
        session.Show();
        session.Type("mdp 20");
        Assert.Equal(ItemUse.CopySecret, session.AnswerUse);
        session.Type("45*2");
        Assert.Equal(ItemUse.Copy, session.AnswerUse);
    }
}

public class PasteTests
{
    [Theory]
    [InlineData("10.0.0.1/24", "10.0.0.1/24")]
    [InlineData("\r\n  une ligne\r\nune autre", "une ligne")]
    [InlineData("a\tb", "a b")]
    [InlineData("fusée 🚀", "fusée 🚀")]
    [InlineData("  \r\n ", "")]
    public void Colle_la_premiere_ligne(string text, string expected)
    {
        var editor = new QueryEditor();
        Assert.Equal(expected.Length > 0, editor.Paste(text));
        Assert.Equal(expected, editor.Text);
    }

    [Fact]
    public void Coupe_un_texte_trop_long_sans_couper_un_emoji()
    {
        var editor = new QueryEditor(5);
        Assert.True(editor.Paste("abcd🚀"));
        Assert.Equal("abcd", editor.Text);
        Assert.True(editor.Paste("efgh"));
        Assert.Equal("abcde", editor.Text);
        Assert.False(editor.Paste("z"));
    }
}

public class FindTests
{
    [Theory]
    [InlineData("dev", "Mode dev", "dev")]
    [InlineData("ete", "Été 2026", "Été")]
    [InlineData("e 2", "Été 2026", "é 2")]
    [InlineData("st", "Test Studio", "St")]
    [InlineData("es", "Test", "es")]
    [InlineData("foo", "Mode dev", "")]
    [InlineData("", "Mode dev", "")]
    [InlineData("mv", "Mode dev", "")]
    [InlineData("vol", "🚀 Vol", "Vol")]
    public void Retrouve_les_lettres_tapees(string query, string name, string expected)
    {
        var (start, length) = FuzzyMatcher.Find(query, name);
        Assert.Equal(expected, name.Substring(start, length));
    }
}

public class ClipboardSearchTests
{
    [Fact]
    public void Cherche_dans_les_textes_copies()
    {
        string[] clips = ["Facture Été 2026", "mot de passe Wi-Fi", "facture hiver", new string('x', 5000)];
        var usage = new UsageTracker(new FakeClock());
        var session = new LauncherSession(new SearchEngine(new CommandCatalog([]).Planets, usage), usage,
            c => c.Key == CommandCatalog.ClipboardKey ? clips.Select(PlanetItem.FromClipboard).ToList() : null);
        session.Show();
        session.Type("clip facture");
        Assert.Equal(["Facture Été 2026", "facture hiver"], session.Rows.Select(r => r.Name));
        session.Type("CLIP ete fact");
        Assert.Equal("Facture Été 2026", session.Answer);
        session.Type("clip rien de tel");
        Assert.Null(session.Answer);
        session.Type("clip ");
        Assert.Null(session.Answer);
        Assert.Equal("clip", session.Selected!.Key);
    }

    [Fact]
    public void Un_scenario_donne_des_arguments()
    {
        var loaded = ScenarioFile.Parse("""
            [{ "key": "a", "name": "A", "color": "#19FF8C", "glow": "#0077B3", "steps": [
              { "action": "open", "target": "code", "args": "C:\\Projets" }, { "action": "open", "target": "wt" } ] }]
            """);
        Assert.Empty(loaded.Errors);
        Assert.Equal([new OpenStep("code", "C:\\Projets"), new OpenStep("wt")], loaded.Scenarios[0].Steps);
    }

    [Theory]
    [InlineData("--launch-product=valorant --launch-patchline=live", true)]
    [InlineData("/c \"C:\\Riot Games\\VALORANT.exe\"", true)]
    [InlineData("&{valorant}", true)]
    [InlineData("a|VALORANT-Win64-Shipping.exe", true)]
    [InlineData("C:\\Projets\\Metacraft", false)]
    [InlineData("", false)]
    public void Des_arguments_ne_lancent_pas_un_jeu(string arguments, bool refused) =>
        Assert.Equal(refused, new GameGuard(GameGuard.Defaults).Mentions(arguments));
}

public class FirstLaunchTests
{
    [Fact]
    public void La_planete_la_plus_utilisee_est_devant_au_demarrage()
    {
        var usage = new UsageTracker(new FakeClock());
        var planets = new CommandCatalog([]).Planets;
        Assert.True(usage.IsEmpty);
        Assert.Equal(planets[0], new LauncherSession(new SearchEngine(planets, usage), usage).SelectedPlanet);
        usage.Record("app:x.lnk");
        usage.Record(planets[4].Id);
        Assert.False(usage.IsEmpty);
        var session = new LauncherSession(new SearchEngine(planets, usage), usage);
        session.Show();
        Assert.Equal((planets[4], planets[4]), (session.SelectedPlanet, session.Selected));
    }

    [Fact]
    public void Un_usage_ancien_s_oublie()
    {
        var clock = new FakeClock();
        var usage = new UsageTracker(clock);
        usage.Record("file:/vieux.pdf");
        for (var i = 0; i < 40; i++) usage.Record("val");
        var json = usage.ToJson();
        clock.Now += TimeSpan.FromDays(70);
        var later = UsageTracker.FromJson(json, clock).ToJson();
        Assert.DoesNotContain("vieux", later);
        Assert.Contains("val", later);
    }
}

public class TerminalTests
{
    [Fact]
    public void Une_ligne_de_commande_part_telle_quelle_et_ne_laisse_pas_de_trace()
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var session = new LauncherSession(new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate)), usage);
        session.Show();
        session.Type("> net user Bob \"S3cret été\" ");
        var row = Assert.Single(session.Rows);
        Assert.Equal(("net user Bob \"S3cret été\"", "Exécuter"), (row.Name, row.Action));
        Assert.Equal(new CommandAction.Terminal("net user Bob \"S3cret été\""), catalog.ActionOf(session.Launch()!));
        Assert.True(usage.IsEmpty);
    }

    [Theory]
    [InlineData(">")]
    [InlineData(">  ")]
    [InlineData("a > b")]
    public void Sinon_c_est_une_recherche(string query) => Assert.Null(LauncherCommand.ForTerminal(query));
}

public class DirectCommandTests
{
    private static LauncherSession Session(string query, out CommandCatalog catalog, out UsageTracker usage)
    {
        usage = new UsageTracker(new FakeClock());
        catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Ping Pong", "pp.lnk"), new("Ping srv01", "ps.lnk")])));
        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type(query);
        return session;
    }

    [Theory]
    [InlineData(@"C:\Windows\Temp", @"C:\Windows\Temp")]
    [InlineData("c:/Windows/Temp", @"c:\Windows\Temp")]
    [InlineData("d:", @"d:\")]
    [InlineData("\"C:\\Program Files (x86)\\Un dossier\"", @"C:\Program Files (x86)\Un dossier")]
    [InlineData(@"\\srv01\partage$", @"\\srv01\partage$")]
    [InlineData(@"\\srv01", @"\\srv01")]
    [InlineData("%appdata%", "%appdata%")]
    [InlineData(@"%ProgramFiles(x86)%\Steam", @"%ProgramFiles(x86)%\Steam")]
    [InlineData(@"~\Downloads", @"%USERPROFILE%\Downloads")]
    [InlineData("shell:startup", "shell:startup")]
    public void Un_emplacement_s_ouvre_sans_laisser_de_trace(string typed, string target)
    {
        var session = Session(typed, out var catalog, out var usage);
        Assert.Equal("Ouvrir", Assert.Single(session.Rows).Action);
        Assert.Equal(new CommandAction.OpenPath(target), catalog.ActionOf(session.Launch()!));
        Assert.True(usage.IsEmpty);
    }

    [Theory]
    [InlineData("a:b")]
    [InlineData("c")]
    [InlineData(@"\seul")]
    [InlineData("20% de 150")]
    [InlineData("100%")]
    [InlineData(@"C:\a|b")]
    [InlineData("https://github.com")]
    [InlineData("")]
    public void Le_reste_n_est_pas_un_emplacement(string typed) => Assert.Null(DirectCommands.Path(typed));

    [Theory]
    [InlineData("ping srv02", "ping srv02")]
    [InlineData("Ping 1.1.1.1", "ping 1.1.1.1")]
    [InlineData("ssh root@10.0.0.5", "ssh root@10.0.0.5")]
    [InlineData("ssh root@10.0.0.5:2222", "ssh root@10.0.0.5 -p 2222")]
    [InlineData("ssh pve -p 22", "ssh pve -p 22")]
    [InlineData("tnc srv-ad.lan 3389", "Test-NetConnection srv-ad.lan -Port 3389")]
    [InlineData("tnc srv01", "Test-NetConnection srv01")]
    [InlineData("nslookup github.com", "nslookup github.com")]
    [InlineData("tracert 8.8.8.8", "tracert 8.8.8.8")]
    public void Un_outil_reseau_part_dans_un_terminal(string typed, string line)
    {
        var session = Session(typed, out var catalog, out var usage);
        Assert.Equal((line, "Exécuter"), (session.Rows[0].Name, session.Rows[0].Action));
        Assert.Equal(new CommandAction.Terminal(line), catalog.ActionOf(session.Launch()!));
        Assert.True(usage.IsEmpty);
    }

    [Theory]
    [InlineData("rdp srv01", "srv01")]
    [InlineData("rdp 192.168.1.20:3390", "192.168.1.20:3390")]
    public void Rdp_ouvre_le_bureau_a_distance(string typed, string host)
    {
        var session = Session(typed, out var catalog, out var usage);
        Assert.Equal("Connecter", session.Rows[0].Action);
        Assert.Equal(new CommandAction.RemoteDesktop(host), catalog.ActionOf(session.Launch()!));
        Assert.True(usage.IsEmpty);
    }

    [Theory]
    [InlineData("ping -t")]
    [InlineData("ssh -oProxyCommand=calc")]
    [InlineData("ping srv01; calc")]
    [InlineData("ping srv01 & calc")]
    [InlineData("ping $(calc)")]
    [InlineData("ping `calc`")]
    [InlineData("rdp srv01 /admin")]
    [InlineData("rdp bob@srv01")]
    [InlineData("tnc srv01 70000")]
    [InlineData("ping")]
    public void Rien_d_autre_ne_se_glisse_dans_la_commande(string typed) => Assert.Null(DirectCommands.Machine(typed));

    [Fact]
    public void Une_appli_qui_porte_exactement_ce_nom_passe_avant()
    {
        Assert.Equal("app:ps.lnk", Session("ping srv01", out _, out _).Selected!.Id);
        var session = Session("ping pong", out _, out _);
        Assert.Equal("app:pp.lnk", session.Selected!.Id);
    }

    [Theory]
    [InlineData("> Remove-Item C:\\Users\\")]
    [InlineData("C:\\Users\\")]
    [InlineData("https://exemple.fr/")]
    public void Un_texte_trop_long_n_est_jamais_lance_coupe(string start)
    {
        foreach (var end in new[] { "a", "🚀" })
        {
            var editor = new QueryEditor();
            editor.Paste(start + string.Concat(Enumerable.Repeat(end, 3000)));
            Assert.True(QueryEditor.IsFull(editor.Text));
            var session = Session(editor.Text, out _, out _);
            Assert.Empty(session.Rows);
            Assert.Null(session.Launch());
        }
        // En dessous, tout part en entier.
        var line = "> echo " + new string('a', 900);
        Assert.Equal(new CommandAction.Terminal(line[2..]), new CommandCatalog([]).ActionOf(Session(line, out _, out _).Launch()!));
    }
}

public class OwnFileTests
{
    [Theory]
    [InlineData("scénarios", OwnFile.Scenarios)]
    [InlineData("reglages", OwnFile.Settings)]
    [InlineData("journal", OwnFile.Journal)]
    public void Les_fichiers_du_lanceur_s_ouvrent_en_les_tapant(string query, OwnFile file)
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var first = new SearchEngine(catalog.Planets, usage, catalog.Extras).Search(query)[0].Command;
        Assert.Equal(new CommandAction.Edit(file), catalog.ActionOf(first));
    }
}

public class AssignmentTests
{
    private const string File = """
        [
          // un commentaire
          { "key": "dev", "name": "Mode dev", "description": "Éditeur", "color": "#3D9BFF", "glow": "#4A22E0",
            "steps": [ { "action": "open", "target": "code" }, { "action": "script", "path": "a.ps1", "confirm": false } ] },
          { "key": "musique", "name": "Ma musique", "description": null, "color": "#3D9BFF", "glow": "#4A22E0", "steps": [ { "action": "open", "target": "spotify:" } ] },
        ]
        """;

    private static (SearchEngine Engine, CommandCatalog Catalog, UsageTracker Usage) Setup(string json)
    {
        var catalog = new CommandCatalog(ScenarioFile.Parse(json).Scenarios);
        var usage = new UsageTracker(new FakeClock());
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate));
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", @"C:\m\Spotify.lnk"), new("Bloc-notes", @"C:\m\Bloc.lnk"), new("Appli du Store", @"shell:AppsFolder\Abc_123!App")])));
        engine.SetFiles(SearchList.From([new(LauncherCommand.FilePrefix + @"C:\doc\budget.xlsx", "", "budget.xlsx", "Documents")]));
        return (engine, catalog, usage);
    }

    private static CommandAction.Assign Change(string query, string json = "[]")
    {
        var (engine, catalog, _) = Setup(json);
        return Assert.IsType<CommandAction.Assign>(catalog.ActionOf(engine.Search(query)[0].Command));
    }

    [Theory]
    [InlineData("meta = spotify", "meta", "Spotify", @"C:\m\Spotify.lnk", false)]
    [InlineData("META=spot", "meta", "Spotify", @"C:\m\Spotify.lnk", false)]
    [InlineData("build + bloc", "build", "Bloc-notes", @"C:\m\Bloc.lnk", true)]
    [InlineData("focus = store", "focus", "Appli du Store", @"shell:AppsFolder\Abc_123!App", false)]
    [InlineData("meta = budget", "meta", "budget.xlsx", @"C:\doc\budget.xlsx", false)]
    [InlineData("meta = github.com/a", "meta", "github.com/a", "https://github.com/a", false)]
    [InlineData(@"meta = C:\Jeux\Serveur", "meta", @"C:\Jeux\Serveur", @"C:\Jeux\Serveur", false)]
    [InlineData("compta = budget", "compta", "budget.xlsx", @"C:\doc\budget.xlsx", false)]
    public void Une_phrase_regle_une_planete_ou_cree_une_commande(string query, string key, string name, string target, bool add) =>
        Assert.Equal(new CommandAction.Assign(key, name, target, add), Change(query));

    [Theory]
    [InlineData("val = spotify")]
    [InlineData("clip = spotify")]
    [InlineData("clean = spotify")]
    [InlineData("inconnu + spotify")]
    [InlineData("= spotify")]
    [InlineData("45+2")]
    public void Les_planetes_fixes_et_le_reste_ne_se_reglent_pas(string query) =>
        Assert.DoesNotContain(Setup("[]").Engine.Search(query), r => r.Command.IsAssignment);

    [Fact]
    public void Sans_rien_apres_le_signe_les_applis_les_plus_utilisees_sont_proposees()
    {
        var (engine, _, usage) = Setup("[]");
        usage.Record(LauncherCommand.AppPrefix + @"C:\m\Spotify.lnk");
        Assert.Equal(["Spotify", "Appli du Store", "Bloc-notes"], engine.Search("meta = ").Select(r => r.Command.Name));
    }

    [Fact]
    public void Remplacer_des_etapes_est_annonce()
    {
        var engine = Setup(File).Engine;
        Assert.Equal("Remplace les 2 étapes de Mode dev, après confirmation", engine.Search("dev = spotify")[0].Command.Description);
        Assert.Equal("Ajouté aux étapes de Mode dev", engine.Search("dev + spotify")[0].Command.Description);
        Assert.Equal("Remplace l’étape de Ma musique, après confirmation", engine.Search("musique = bloc")[0].Command.Description);
        Assert.Equal("« meta » l’ouvrira", engine.Search("meta = bloc")[0].Command.Description);
    }

    [Fact]
    public void Le_fichier_ecrit_se_relit_et_garde_les_autres_scenarios()
    {
        var json = Assignment.Write(File, Change("meta = spotify", File))!;
        json = Assignment.Write(json, Change("dev + bloc", File))!;
        json = Assignment.Write(json, Change("musique = budget", File))!;
        json = Assignment.Write(json, Change("compta = budget", File))!;
        var (scenarios, errors) = ScenarioFile.Parse(json);
        Assert.Empty(errors);
        Assert.Equal(["dev", "musique", "meta", "compta"], scenarios.Select(s => s.Key));
        Assert.Equal([new OpenStep("code"), new ScriptStep("a.ps1", false), new OpenStep(@"C:\m\Bloc.lnk")], scenarios[0].Steps);
        Assert.Equal(("Éditeur", "Ma musique"), (scenarios[0].Description, scenarios[1].Name));
        Assert.Equal([new OpenStep(@"C:\doc\budget.xlsx")], scenarios[1].Steps);
        Assert.Equal(("METACRAFT", "Ouvre Spotify", "#19FF8C"), (scenarios[2].Name, scenarios[2].Description, scenarios[2].Color));
        Assert.Equal("Compta", scenarios[3].Name);
        Assert.Contains("Éditeur", json); // les accents restent lisibles
        Assert.Equal(["Ouvrir Spotify"], new CommandCatalog(scenarios).Planets[0].Details!);
    }

    [Theory]
    [InlineData("{ cassé")]
    [InlineData("{}")]
    [InlineData("")]
    [InlineData("""[ { "key": "meta", "key": "meta" } ]""")]
    public void Un_fichier_abime_n_est_jamais_ecrase(string json) => Assert.Null(Assignment.Write(json, new("meta", "Spotify", "s.lnk", false)));

    [Fact]
    public void L_horizon_est_celui_de_la_planete_qu_on_regle()
    {
        var (engine, _, usage) = Setup("[]");
        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type("build = spot");
        Assert.Equal(("build", "Associer", (0, 4)), (session.SelectedPlanet!.Key, session.Rows[0].Action, session.Rows[0].Match));
        Assert.True(session.Launch()!.IsAssignment);
        Assert.True(usage.IsEmpty);
    }
}
