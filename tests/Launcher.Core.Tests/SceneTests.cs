using System.Text.RegularExpressions;
using BlackOrbital.Core;

namespace BlackOrbital.Tests;

public class SceneTests
{
    private const float Width = 1280, Height = 800;
    private readonly LauncherSession _session;
    private readonly SceneAnimator _scene;

    public SceneTests()
    {
        var usage = new UsageTracker(new FakeClock());
        _session = new(new SearchEngine(BuiltInCommands.All, usage), usage);
        _scene = new(_session, usage);
        _session.Show();
        _scene.Restart();
    }

    private int Settle(double frameMs = 1000.0 / 480)
    {
        for (var i = 1; i < 5000; i++) if (!_scene.Advance(Width, Height, frameMs, false)) return i;
        throw new InvalidOperationException("La scène ne s'arrête jamais.");
    }

    private SceneBody Planet(string key) => _scene.Bodies.Single(b => b.Index < SceneAnimator.MaxPlanets && _scene.Planets[b.Index].Key == key);

    [Fact]
    public void S_arrete_puis_reste_immobile()
    {
        Settle();
        for (var i = 0; i < 100; i++) Assert.False(_scene.Advance(Width, Height, 2, false));
    }

    [Theory]
    [InlineData(1280, 800, 1)]
    [InlineData(1920, 1080, 1)]
    [InlineData(2560, 1440, 1.333f)] // 27 pouces réglé à 100 %
    [InlineData(1707, 960, 1)] // le même réglé à 150 % : Windows a déjà agrandi
    [InlineData(3440, 1440, 1.333f)]
    [InlineData(1440, 2560, 1)]
    [InlineData(3840, 2160, 2)]
    public void L_interface_grandit_avec_un_ecran_peu_agrandi(float width, float height, float expected) =>
        Assert.Equal(expected, SceneLayout.Fit(width, height), .001f);

    [Fact]
    public void Une_liste_pleine_tient_entre_l_horizon_et_le_bas()
    {
        _session.Type("?");
        Assert.Equal(LauncherSession.MaxRows, _session.Rows.Count);
        Settle();
        for (float height = 720; height <= 1440; height += 40)
            Assert.True(SceneLayout.Row(1920, height, _scene, LauncherSession.MaxRows - 1).Bottom <= SceneLayout.Back(1920, height).Y, $"Trop bas à {height}");
    }

    [Fact]
    public void S_arrete_en_moins_de_deux_secondes_a_480_images()
    {
        Settle();
        _session.Type("focus");
        Assert.InRange(Settle(), 10, 960);
    }

    [Fact]
    public void La_plongee_transforme_la_planete_choisie_en_horizon()
    {
        Settle();
        var orbit = Planet("dev");
        _session.Type("dev");
        Settle();
        var horizon = Planet("dev");
        Assert.InRange(_scene.Dive, .99f, 1f);
        Assert.InRange(horizon.Radius, Width, Width * 1.06f);
        Assert.InRange(horizon.Y - horizon.Radius, SceneLayout.HorizonY(Height) - 3, SceneLayout.HorizonY(Height) + 3);
        Assert.Equal(orbit.Color, horizon.Color);
        Assert.Equal(1, horizon.Glow, 0.01);
        Assert.All(_scene.Bodies.Where(b => b.Index != horizon.Index), b => Assert.True(b.Radius < 20));
    }

    [Fact]
    public void La_plongee_est_continue()
    {
        _session.Move(2);
        Settle();
        Assert.Equal("dev", _session.Selected!.Key);
        _session.Type("dev");
        var before = Planet("dev").Radius;
        for (var moving = true; moving;)
        {
            moving = _scene.Advance(Width, Height, 1000.0 / 480, false);
            var radius = Planet("dev").Radius;
            Assert.InRange(radius / before, 1, 1.1);
            before = radius;
        }
    }

    [Theory]
    [InlineData(1000.0 / 480)]
    [InlineData(1000.0 / 60)]
    public void Les_deux_textes_ne_se_superposent_jamais(double frameMs)
    {
        Settle();
        foreach (var query in new[] { "dev", "" })
        {
            _session.Type(query);
            double elapsed = 0;
            for (var moving = true; moving; elapsed += frameMs)
            {
                moving = _scene.Advance(Width, Height, frameMs, false);
                Assert.True(Math.Min(_scene.OrbitTextOpacity, _scene.HorizonTextOpacity) < .3f);
                // Le nouveau texte doit rester aussi rapide qu'avant : lisible en un quart de seconde.
                if (elapsed > 250) Assert.Equal(1, query.Length > 0 ? _scene.HorizonTextOpacity : _scene.OrbitTextOpacity);
            }
            Assert.Equal(0, Math.Min(_scene.OrbitTextOpacity, _scene.HorizonTextOpacity));
        }
    }

    [Fact]
    public void La_planete_quittee_s_efface_sous_le_texte()
    {
        _session.Type("dev");
        Settle();
        _session.Escape();
        Settle();
        var left = Planet("dev").Index;
        _session.Type("val");
        while (_scene.HorizonTextOpacity < .5f) _scene.Advance(Width, Height, 1000.0 / 480, false);
        Assert.InRange(_scene.Bodies.Single(b => b.Index == left).Dim, 0, .4f);
        Settle();
        Assert.True(_scene.Bodies.Single(b => b.Index == left).Dim > .1f);
    }

    [Fact]
    public void Sans_animation_tout_arrive_en_une_image()
    {
        _session.Type("dev");
        Assert.False(_scene.Advance(Width, Height, 16, true));
        Assert.Equal(1, _scene.Dive);
        Assert.Equal(1, _scene.HorizonTextOpacity);
    }

    [Fact]
    public void Le_shader_recoit_toujours_des_nombres_valides()
    {
        var data = new float[SceneConstants.FloatCount];
        foreach (var (w, h) in new[] { (1280f, 800f), (2560f, 1440f), (3440f, 1440f), (800f, 600f), (500f, 900f) })
        {
            foreach (var query in new[] { "", "dev", "zzzz", "45*2", new string('m', QueryEditor.MaxLength), "" })
            {
                _session.Type(query);
                for (var i = 0; i < 60; i++)
                {
                    _scene.Advance(w, h, 16, false);
                    SceneConstants.Write(data, _scene, w, h, 1);
                    Assert.All(data, v => Assert.True(float.IsFinite(v)));
                }
            }
        }
    }

    [Fact]
    public void Le_survol_eclaire_sa_cible_puis_la_scene_se_fige()
    {
        Settle();
        var val = Planet("val");
        _scene.Hovered = Hit(val.X, val.Y);
        Settle();
        Assert.Equal(1, Planet("val").Hover, 0.01);
        Assert.InRange(Planet("val").Radius, val.Radius * 1.05f, val.Radius * 1.08f);
        Assert.Equal(new SceneHit(HitKind.Planet, val.Index), Hit(val.X, val.Y));
        Assert.Equal(0, _scene.HoverHeat(HitKind.Launch));

        _scene.Hovered = new(HitKind.Launch);
        Settle();
        Assert.Equal(1, _scene.HoverHeat(HitKind.Launch), 0.01);
        Assert.Equal(val.Radius, Planet("val").Radius, 0.1);
        _scene.Restart();
        Assert.Equal(HitKind.None, _scene.Hovered.Kind);
    }

    [Fact]
    public void La_souris_trouve_les_planetes_et_les_boutons()
    {
        Settle();
        var val = Planet("val");
        Assert.Equal(new SceneHit(HitKind.Planet, val.Index), Hit(val.X, val.Y));
        var explore = SceneLayout.Explore(Width, Height);
        Assert.Equal(HitKind.Explore, Hit(explore.X + 5, explore.Y + 5).Kind);

        _session.Type("mode");
        Settle();
        var second = SceneLayout.Row(Width, Height, _scene, 1);
        Assert.Equal(new SceneHit(HitKind.Row, 1), Hit(second.X + 5, second.Y + 5));
        Assert.Equal(HitKind.None, Hit(explore.X + 5, explore.Y - 60).Kind);

        _session.Hide();
        Assert.Equal(HitKind.None, Hit(second.X + 5, second.Y + 5).Kind);
    }

    private SceneHit Hit(float x, float y) => SceneLayout.HitTest(x, y, Width, Height, _session, _scene);
}

public class QueryEditorTests
{
    private static QueryEditor Typed(string text)
    {
        var editor = new QueryEditor();
        foreach (var c in text) editor.Append(c);
        return editor;
    }

    [Fact]
    public void Recolle_un_emoji_et_l_efface_en_une_fois()
    {
        var editor = Typed("a🚀");
        Assert.Equal("a🚀", editor.Text);
        editor.Backspace();
        Assert.Equal("a", editor.Text);
    }

    [Fact]
    public void Ignore_les_moities_seules_et_les_touches_de_controle() => Assert.Equal("ab", Typed("a\uDE80\t\r\u001b\uD83Db").Text);

    [Theory]
    [InlineData("mode dev", "mode ")]
    [InlineData("mode dev ", "mode ")]
    [InlineData("dev", "")]
    [InlineData(@"C:\Windows\Temp", @"C:\Windows\")]
    [InlineData(@"C:\Windows\", @"C:\")]
    public void Efface_un_mot(string text, string expected)
    {
        var editor = Typed(text);
        editor.DeleteWord();
        Assert.Equal(expected, editor.Text);
    }

    [Fact]
    public void La_longueur_est_limitee() => Assert.Equal(QueryEditor.MaxLength, Typed(new string('a', 5000)).Text.Length);

    [Fact]
    public void Le_curseur_permet_de_corriger_au_milieu()
    {
        var editor = Typed("45*2");
        Assert.True(editor.Move(right: false, word: false));
        editor.Append('1');
        Assert.Equal(("45*12", 4), (editor.Text, editor.Caret));
        Assert.True(editor.Backspace());
        Assert.True(editor.Delete());
        Assert.False(editor.Delete());
        Assert.Equal(("45*", 3), (editor.Text, editor.Caret));
        Assert.True(editor.MoveToStart());
        Assert.False(editor.Move(right: false, word: true));
        Assert.False(editor.Backspace());
        editor.Paste("1+\r\nautre");
        Assert.Equal(("1+45*", 2), (editor.Text, editor.Caret));
        Assert.True(editor.MoveToEnd());
        editor.Clear();
        Assert.Equal(0, editor.Caret);
    }

    [Fact]
    public void Le_curseur_saute_un_mot_un_dossier_ou_un_emoji_entier()
    {
        var editor = Typed(@"> cd C:\Jeux\cs");
        int[] back = [13, 8, 5, 2, 0], forth = [2, 5, 8, 13, 15];
        foreach (var place in back) { editor.Move(right: false, word: true); Assert.Equal(place, editor.Caret); }
        foreach (var place in forth) { editor.Move(right: true, word: true); Assert.Equal(place, editor.Caret); }

        editor = Typed("a👨‍👩‍👧e\u0301b");
        int[] letters = [11, 9, 1, 0];
        foreach (var place in letters) { editor.Move(right: false, word: false); Assert.Equal(place, editor.Caret); }
        editor.Move(right: true, word: false);
        Assert.True(editor.Delete());
        Assert.Equal("ae\u0301b", editor.Text);
    }

    [Fact]
    public void Au_hasard_le_curseur_ne_coupe_jamais_un_caractere()
    {
        string[] pieces = ["a", " ", "\\", "🚀", "é", "e\u0301", "👨‍👩‍👧", "/", "mot"];
        var random = new Random(20270103);
        for (var round = 0; round < 400; round++)
        {
            var editor = new QueryEditor(40);
            for (var i = 0; i < 60; i++)
            {
                switch (random.Next(8))
                {
                    case 0: editor.Backspace(); break;
                    case 1: editor.Delete(); break;
                    case 2: editor.DeleteWord(); break;
                    case 3: editor.Move(random.Next(2) == 0, random.Next(2) == 0); break;
                    case 4: editor.MoveToStart(); break;
                    case 5: editor.Paste(pieces[random.Next(pieces.Length)]); break;
                    default: foreach (var c in pieces[random.Next(pieces.Length)]) editor.Append(c); break;
                }
                Assert.InRange(editor.Caret, 0, editor.Text.Length);
                Assert.InRange(editor.Text.Length, 0, 40);
                Assert.False(editor.Caret < editor.Text.Length && char.IsLowSurrogate(editor.Text[editor.Caret]), "Curseur au milieu d'un emoji");
                Assert.Equal(editor.Text, string.Concat(editor.Text.EnumerateRunes())); // aucune moitié seule
            }
        }
    }

    [Fact]
    public void Effacer_un_champ_vide_ne_change_rien() => Assert.False(new QueryEditor().Backspace());
}

public class SettingsTests
{
    [Theory]
    [InlineData("Alt+Espace", 1u, 0x20u)]
    [InlineData("ctrl + alt + space", 3u, 0x20u)]
    [InlineData("Ctrl+Maj+K", 6u, 0x4Bu)]
    [InlineData("Alt+F2", 1u, 0x71u)]
    public void Lit_un_raccourci(string text, uint modifiers, uint key)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal((modifiers, key), (hotkey.Modifiers, hotkey.Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Espace")]
    [InlineData("Maj+K")]
    [InlineData("Alt+")]
    [InlineData("Alt+A+B")]
    [InlineData("Alt+F12")]
    [InlineData("Alt+é")]
    public void Refuse_un_raccourci_invalide(string text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Le_fichier_cree_au_premier_lancement_est_valide()
    {
        var settings = LauncherSettings.Parse(LauncherSettings.DefaultJson);
        Assert.Null(settings.Warning);
        Assert.Equal(Hotkey.Default, settings.Hotkey);
        Assert.Equal(GameGuard.Defaults, settings.Games);
    }

    [Fact]
    public void Valorant_ne_peut_pas_etre_retire_de_la_liste()
    {
        var games = LauncherSettings.Parse("""{"jeux":["cs2", null, " "]}""").Games;
        Assert.Contains("VALORANT", games);
        Assert.Contains("VALORANT-Win64-Shipping", games);
        Assert.Contains("cs2", games);
        Assert.Equal(3, games.Count);
    }

    [Theory]
    [InlineData("{ cassé")]
    [InlineData("""{"raccourci":"Bidule"}""")]
    [InlineData("""{"raccourci":5}""")]
    public void Un_reglage_abime_garde_le_raccourci_d_origine(string json)
    {
        var settings = LauncherSettings.Parse(json);
        Assert.Equal(Hotkey.Default, settings.Hotkey);
        Assert.NotNull(settings.Warning);
    }

    [Theory]
    [InlineData("{ cassé")]
    [InlineData("""{"raccourci":"Bidule","jeux":["dota2"]}""")]
    public void Une_erreur_en_cours_de_route_ne_desactive_rien(string json)
    {
        var current = LauncherSettings.Parse("""{"raccourci":"Ctrl+Alt+F9","jeux":["cs2"]}""");
        var next = current.Update(json);
        Assert.Equal("Ctrl + Alt + F9", next.Hotkey.Label);
        Assert.Contains("cs2", next.Games);
        Assert.Contains("VALORANT", next.Games);
        Assert.NotNull(next.Warning);
    }

    [Fact]
    public void Une_faute_est_situee_dans_le_fichier()
    {
        Assert.Equal("Réglages illisibles : erreur ligne 2, champ « raccourci ».", LauncherSettings.Parse("{\n\"raccourci\":5}").Warning);
        Assert.Equal("Fichier de scénarios illisible : erreur ligne 1.", Assert.Single(ScenarioFile.Parse("{ cassé").Errors));
    }

    [Theory]
    [InlineData("""{"action":"voler"}""", "champ « steps[0] » incorrect")]
    [InlineData("""{"target":"wt"}""", "un champ obligatoire manque ou une action est inconnue")]
    [InlineData("""{"action":"open"}""", "« target » est vide")]
    [InlineData("""{"action":"open","target":5}""", "champ « steps[0].target » incorrect")]
    public void Un_scenario_fautif_dit_quoi_corriger(string step, string expected)
    {
        var json = $$"""[{"key":"a","name":"A","description":"","color":"#19FF8C","glow":"#0077B3","steps":[{{step}}]}]""";
        Assert.Equal($"Scénario 1 ignoré : {expected}.", Assert.Single(ScenarioFile.Parse(json).Errors));
    }

    [Fact]
    public void Un_changement_valide_remplace_tout()
    {
        var next = LauncherSettings.Parse("""{"raccourci":"Ctrl+Alt+F9","jeux":["cs2"]}""").Update("""{"raccourci":"Alt+F2"}""");
        Assert.Equal("Alt + F2", next.Hotkey.Label);
        Assert.Equal(GameGuard.Defaults, next.Games);
        Assert.Null(next.Warning);
    }
}

/// <summary>Garde-fou : la CI refuse tout appel Windows interdit par les règles Vanguard du brief.</summary>
public partial class VanguardTests
{
    [GeneratedRegex(@"SetWindowsHook|SetWinEventHook|SendInput|keybd_event|mouse_event|SendKeys|ReadProcessMemory|WriteProcessMemory|VirtualAllocEx|CreateRemoteThread|OpenProcess|NtOpenProcess|AttachThreadInput|RegisterRawInputDevices|GetAsyncKeyState|WS_EX_TOPMOST|HWND_TOPMOST|GetProcessesByName|Process\.GetProcess|TerminateProcess|\.Kill\(")]
    private static partial Regex Forbidden();

    [Fact]
    public void Le_code_n_utilise_aucun_appel_interdit()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "BlackOrbital.slnx"))) root = root.Parent;
        Assert.NotNull(root);

        var separator = Path.DirectorySeparatorChar;
        var files = new[] { "*.cs", "NativeMethods.txt" }
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(root.FullName, "src"), p, SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{separator}obj{separator}") && !f.Contains($"{separator}bin{separator}"))
            .ToList();
        Assert.Contains(files, f => f.EndsWith("NativeMethods.txt"));
        Assert.Contains(files, f => f.EndsWith("LauncherWindow.cs"));
        Assert.All(files, f => Assert.False(Forbidden().IsMatch(File.ReadAllText(f)), $"Appel interdit dans {f} : {Forbidden().Match(File.ReadAllText(f))}"));
    }
}
