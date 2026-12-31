using System.Diagnostics;
using BlackOrbital.Core;

namespace BlackOrbital.Tests;

/// <summary>Des saisies au hasard, faites de morceaux de vraies commandes : aucune ne doit planter, bloquer ou dérégler la scène.</summary>
public class RandomInputTests
{
    private const int Seed = 20270103;

    private static readonly string[] s_pieces =
    [
        "erreur ", "http ", "0x", "80070005", "ffffffff", "-", "port ", "chmod ", "777", "rwx", "date ", "31/12/9999", "1/1/0001", "dans ", "il y a ", "9999", " jours",
        " ans", " mois", "192.168.1.10", "/26", "/0", "/32", " en ", "255.255.255.0", "mdp ", "go", " en to", "1e308", "99999999999999999999999999999", "0,1", "%", "^", "*", "/",
        "(", ")", "+", ">", "> ", "?", "clip ", "clean", "dev", "val", "base64 ", "sha256 ", "url ", "%zz", "%20", "epoch ", "uuid", "https://", "github.com", ".", " ", "  ", "é", "ß",
        "İ", "ﬁ", "🚀", "👨‍👩‍👧", "\u200B", "\u202E", "\uD83D", "\uDE80", "a", "=", "«", "'", "\"", "\\", "{0}", "\t", "\0", "ip", "hex", "bin", "0b101", "infinity", "NaN",
        "#", "ff8a1f", "rgb(", "hsl ", "255, ", "360 ", "note ", "notes", "volume ", "muet", "ferme ", "lance ", "ouvre l'", "bloc", "meta = ", "meta + ", "sign = ", "sign + ", "heure ",
        "tokyo", "new york", "km", " en miles", "°c", " en f", "min", "pc", "texte", "qr ", "qr wifi ", "hash ", "C:\\a b.iso", "\\\\srv\\x", "yt ", "gh ", "event ", "4625", "verrouillé", "sid ",
        "S-1-5-", "21-1-2-3-", "500", "4294967295", "99999999999", "administrateurs", "cron ", "* ", "*/5 ", "*/0 ", "0 3 * * 1", "1-5", "jan", "mon", "@daily", "::", ":", "fe80", "2001:db8::1", "/64",
        "/128", "/129", "00:1a:2b:3c:4d:5e", "mac ", "racine(", "sqrt", "log(", "ln", "abs", " mod ", "pi", "²", "rdp srv01", "ssh a@b", "8h45", " à ", "h", "ht", "ttc", "€", "semaine ", "jours avant ", "jours depuis ", "noel", "du ", " au ", "feries ", "moyenne ", "somme ", "ascii ", "installe ",
        "ipconfig ", "get-", "net ", "user ", "dns ", "recents ", " : ", ";", "tu peux ", "stp", "mets le son à ", "combien font ", "c'est quoi ", "quelle heure est-il", "l'erreur ", "cherche ", " sur youtube", "va sur ", "le mode ", "joue à ", "?", "ferme bloc", "raid 5 ", "4x4 to", " à 100 mbps", "uac ", "filetime ", "robocopy ", " machines", "masque ", ":22", "“", "”", "»",
        "!", "sin ", "tan ", "90", " en 4", " réseaux", "écran ", "2560x1440", " 27 pouces", " 480 hz", "dé ", "nombre entre ", " et ", "âge ", "3 janvier", "29 fevrier", "lundi", " prochain", " dernier",
        "vlan", "def ", "10 fois ", " divisé par ", " moins ", "la moitié de ", "% de réduction sur ", " en décimal", "build = ", "C:\\", "teste le port ", " sur srv01", " gbps", "100 mbps", " en mo/s", "commande ", "comment ", "compte ", "ad", " partage", "ecran bleu ", "0x7e", "whea", " en binaire", "0.0.0.63", "wildcard ", "mes ", "~\\", "%temp%", "? "
    ];

    private static string Query(Random random) => string.Concat(Enumerable.Range(0, random.Next(1, 8)).Select(_ => s_pieces[random.Next(s_pieces.Length)]));

    private static LauncherSession Session(out UsageTracker usage)
    {
        var catalog = new CommandCatalog([]);
        usage = new UsageTracker(TimeProvider.System);
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate), () => "copié");
        engine.SetApps(SearchList.From(AppCatalog.Build([new("Spotify", @"C:\a\Spotify.lnk"), new("Éditeur 🚀", @"C:\a\e.lnk"), new("a", @"C:\a\a.lnk")])));
        engine.SetWindows(SearchList.From([LauncherCommand.ForWindow(12, "Sans titre - Bloc-notes", "notepad.exe"), LauncherCommand.ForWindow(34, "🚀", "a.exe"), LauncherCommand.ForWindow(35, "a", "a.exe")]));
        return new(engine, usage, _ => null, q => QrAnswers.For(q, "copié 🚀\r\n") ?? (TextTools.Asks(q) ? TextTools.For("{\"a\":1}") : NetworkAnswers.Asks(q) ? [new("10.0.0.1", "Adresse", "Copier", "10.0.0.1")] : null));
    }

    [Fact]
    public void Aucune_saisie_ne_plante_ni_ne_bloque()
    {
        var random = new Random(Seed);
        var session = Session(out _);
        var catalog = new CommandCatalog([]);
        var actions = new HashSet<Type>();
        session.Show();
        for (var i = 0; i < 60_000; i++)
        {
            var query = Query(random);
            var start = Stopwatch.GetTimestamp();
            try
            {
                session.Type(query);
                session.Move(random.Next(-3, 4));
                Assert.InRange(session.SelectedRow, -1, Math.Max(0, session.Rows.Count - 1));
                Assert.True(session.Rows.Count <= LauncherSession.MaxRows);
                Assert.All(session.Rows, r => Assert.InRange(r.Match.Start + r.Match.Length, 0, r.Name.Length));
                _ = (session.Answer, session.Whole, session.Qr, session.Tint, session.Position);
                session.Page(random.Next(-1, 2));
                // Chaque ligne proposée doit savoir ce qu'elle fait, et ce que Ctrl + C en copie.
                foreach (var result in session.Results)
                {
                    actions.Add(catalog.ActionOf(result.Command).GetType());
                    _ = catalog.TextOf(result.Command);
                }
                if (random.Next(4) == 0) session.Enter();
                if (random.Next(4) == 0) session.Escape();
                if (session.Mode == SceneMode.Hidden) session.Show();
            }
            catch (Exception e) when (e is not Xunit.Sdk.XunitException)
            {
                Assert.Fail($"« {query} » : {e}");
            }
            Assert.True(Stopwatch.GetElapsedTime(start).TotalMilliseconds < 1500, $"« {query} » bloque la saisie.");
        }
        // Le hasard doit vraiment atteindre ces commandes, sinon ce test ne prouve rien.
        Type[] wanted = [ typeof(CommandAction.Note), typeof(CommandAction.Volume), typeof(CommandAction.CloseWindows), typeof(CommandAction.Assign), typeof(CommandAction.Terminal),
            typeof(CommandAction.OpenPath), typeof(CommandAction.RemoteDesktop), typeof(CommandAction.Browse), typeof(CommandAction.Open), typeof(CommandAction.SwitchTo)];
        Assert.Empty(wanted.Except(actions).Select(t => t.Name));
    }

    [Fact]
    public void La_recherche_rapide_classe_comme_un_tri_complet()
    {
        string[] words = ["rapport", "facture", "photo", "vidéo", "projet", "notes", "minecraft", "été", "final", "copie", "serveur", "réseau", "2026", "v2"];
        var random = new Random(Seed);
        var files = Enumerable.Range(0, 3000).Select(i => new LauncherCommand($"file:{i}", "",
            string.Join(random.Next(2) == 0 ? " " : "_", Enumerable.Range(0, random.Next(1, 5)).Select(_ => words[random.Next(words.Length)])) + $" {i}")).ToList();
        var engine = new SearchEngine([], new UsageTracker(TimeProvider.System));
        engine.SetFiles(SearchList.From(files));
        for (var i = 0; i < 400; i++)
        {
            // Un mot entier, coupé, avec une faute, ou deux mots.
            var query = words[random.Next(words.Length)];
            if (random.Next(2) == 0) query = query[..Math.Max(2, random.Next(query.Length))];
            if (query.Length > 2 && random.Next(3) == 0) query = query.Remove(random.Next(1, query.Length), 1);
            if (random.Next(3) == 0) query = query.Insert(random.Next(1, query.Length), "x");
            if (random.Next(4) == 0) query += " " + words[random.Next(words.Length)];
            // « note projet », avec un s perdu au hasard, demande une note : ce n'est plus une recherche.
            if (FuzzyMatcher.Normalize(query).Length < 3 || DirectCommands.Note(query) is not null) continue;

            var all = files.Select(f => (f.Name, Score: FuzzyMatcher.Score(query, f.Name))).Where(f => f.Score > 0).ToList();
            if (all.Any(f => f.Score >= FuzzyMatcher.Contained)) all.RemoveAll(f => f.Score < FuzzyMatcher.Contained);
            var expected = all.OrderByDescending(f => f.Score).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Take(7).Select(f => f.Name);
            Assert.Equal(expected, engine.Search(query).Select(r => r.Command.Name));
        }
    }

    [Fact]
    public void La_scene_s_arrete_toujours()
    {
        var random = new Random(Seed);
        var session = Session(out var usage);
        var scene = new SceneAnimator(session, usage);
        session.Show();
        scene.Restart();
        for (var i = 0; i < 1500; i++)
        {
            switch (random.Next(5))
            {
                case 0: session.Type(Query(random)); break;
                case 1: session.Move(random.Next(-3, 4)); break;
                case 2: session.Enter(); break;
                case 3: session.Escape(); break;
                default: session.Type(""); break;
            }
            if (session.Mode == SceneMode.Hidden)
            {
                session.Show();
                scene.Restart();
            }
            // Une action peut arriver en pleine animation, à n'importe quelle cadence.
            for (var k = random.Next(6); k > 0; k--) scene.Advance(1707, 960, random.NextDouble() * 40, false);
            if (random.Next(3) > 0) continue;
            var frames = 0;
            while (scene.Advance(1707, 960, 1000.0 / 480, false)) Assert.True(++frames < 5000, "La scène ne s'arrête jamais.");
            Assert.All(scene.Bodies, b => Assert.True(float.IsFinite(b.X) && float.IsFinite(b.Y) && float.IsFinite(b.Radius) && b.Radius > 0 && (b.Index == SceneAnimator.CoreIndex || b.Dim is >= 0 and <= 1.001f)));
        }
    }

    [Fact]
    public void Un_fichier_de_reglages_ou_de_scenarios_abime_ne_plante_pas()
    {
        string[] pieces = ["{", "}", "[", "]", "\"raccourci\"", "\"jeux\"", "\"key\"", "\"steps\"", "\"action\"", "\"open\"", "\"copy\"", "\"text\"", "\"sites\"", "\"yt\"", ":", ",", "null", "1e999", "\"Alt+Espace\"", "true", "\"\"", "\"dev\"", " ", "\\", "é"];
        var random = new Random(Seed);
        for (var i = 0; i < 20_000; i++)
        {
            var json = string.Concat(Enumerable.Range(0, random.Next(1, 14)).Select(_ => pieces[random.Next(pieces.Length)]));
            try
            {
                LauncherSettings.Parse(json);
                _ = new CommandCatalog(ScenarioFile.Parse(json).Scenarios);
                UsageTracker.FromJson(json, TimeProvider.System);
            }
            catch (Exception e)
            {
                Assert.Fail($"« {json} » : {e}");
            }
        }
    }
}
