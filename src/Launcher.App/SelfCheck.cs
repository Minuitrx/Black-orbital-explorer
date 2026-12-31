using System.Text;
using BlackOrbital.Core;

namespace BlackOrbital.App;

/// <summary>
/// Contrôle automatique : ouvre la vraie fenêtre, parcourt orbite, plongée et horizon, vérifie les règles du projet et écrit un rapport.
/// Lancé par la CI en rendu logiciel, et utilisable sur la tour pour de vraies mesures.
/// </summary>
internal sealed class SelfCheck(string folder, bool software)
{
    /// <summary>Temps d'ouverture avant fermeture. Couvre une fermeture à n'importe quel moment de l'animation.</summary>
    private static readonly double[] OpenDurationsMs = [0, 10, 25, 50, 90, 130, 200, 300, 0, 40, 150, 260];
    private const double SettleTimeoutMs = 20_000, IdleMs = 2_000;
    private readonly long _start = System.Diagnostics.Stopwatch.GetTimestamp();
    private bool _failed;

    /// <summary>Retourne 0 si tout est conforme.</summary>
    public int Run()
    {
        Directory.CreateDirectory(folder);
        File.Delete(ReportPath);
        try
        {
            Scenario();
        }
        catch (Exception e)
        {
            Check(false, $"Le contrôle s'est arrêté : {e}");
        }
        Write(_failed ? "RÉSULTAT : ÉCHEC" : "RÉSULTAT : CONFORME");
        return _failed ? 1 : 0;
    }

    private void Scenario()
    {
        using var window = new LauncherWindow(LauncherSettings.Parse(null), software, isolated: true);
        if (software) window.ForcedSize = (1280, 800);
        window.ForceAnimations = true;
        Note($"Mémoire privée avant la première ouverture : {ProcessMeter.PrivateMegabytes():0.0} Mo");
        if (!window.Start()) Note("Raccourci déjà pris sur cette machine : le contrôle continue sans lui.");
        if (window.IsAsleep)
        {
            Check(false, "Un jeu tourne : contrôle annulé, rien n'a été affiché.");
            return;
        }

        var frames = window.FramesDrawn;
        window.Rehearse();
        Check(!window.IsOpen && !window.IsShown && window.FramesDrawn == frames, "La répétition du démarrage ne montre rien");
        Note($"Mémoire privée après la répétition : {ProcessMeter.PrivateMegabytes():0.0} Mo");
        window.Open();
        Check(window.IsOpen && window.IsShown, "La scène s'ouvre");
        if (!window.IsOpen) return;
        Note($"Première ouverture, après la répétition : {window.LastOpenMs:0.0} ms");
        Note($"Version : {AppVersion.Label}");
        Note($"Carte graphique : {window.Adapter}, {window.PixelSize.Width} x {window.PixelSize.Height}");
        Settle(window, "orbite");
        var orbit = Capture(window, "1-orbite");
        CheckVisible(orbit, window, "orbite", window.Scene.Bodies[^1]);
        CheckBlack(orbit, window, "orbite", bottomToo: true);
        CheckIdle(window, "orbite, scène ouverte");

        var pointed = window.Scene.Bodies.First(b => b.Index != SceneAnimator.CoreIndex && b.Hot < .5f);
        window.MoveMouse((int)(pointed.X * window.PixelScale), (int)(pointed.Y * window.PixelScale));
        Settle(window, "survol");
        Check(window.Scene.HoverHeat(HitKind.Planet, pointed.Index) > .99f, "La planète sous la souris s'éclaire");
        Capture(window, "1-survol");
        CheckIdle(window, "souris immobile sur une planète");
        window.MoveMouse(0, 0);
        Settle(window, "fin du survol");

        window.Type("dev");
        window.RunFor(SettleTimeoutMs, () => window.Scene.Dive > .35f);
        Capture(window, "2-plongee");
        Check(window.Scene.Dive is > .3f and < .95f, $"La plongée est continue (capturée à {window.Scene.Dive * 100:0} %)");
        Settle(window, "horizon");
        Check(window.Session.Mode == SceneMode.Horizon, "Taper une lettre mène à l'horizon");
        var horizon = Capture(window, "3-horizon");
        CheckVisible(horizon, window, "horizon", window.Scene.Bodies[^1]);
        CheckBlack(horizon, window, "horizon", bottomToo: false);
        CheckIdle(window, "horizon, scène ouverte");

        window.Type("mode");
        Settle(window, "liste");
        Capture(window, "4-liste");
        window.Type("45*1,2");
        Settle(window, "calcul");
        Capture(window, "5-calcul");
        window.Type("192.168.1.10/26");
        Settle(window, "sous-réseau");
        Capture(window, "5-reseau");
        window.Type("erreur 32");
        Settle(window, "code d'erreur");
        Capture(window, "5-erreur");
        window.Type("mettre un port cisco dans un vlan");
        Settle(window, "commande de plusieurs lignes");
        Check(window.Session.Whole?.Contains("switchport access vlan 10", StringComparison.Ordinal) == true, "Une commande du métier se lit en entier avant d'être copiée");
        Capture(window, "5-commande");
        window.Type("difference entre tcp et udp");
        Settle(window, "deux définitions");
        Capture(window, "5-comparer");
        window.Type("#19c8ff");
        Settle(window, "l'horizon prend la couleur tapée");
        Capture(window, "5-couleur");
        window.Type(@"> Copy-Item C:\Users\moi\Documents\projet\rapport.docx \\srv01\partage\archives\2026 -Verbose; Get-ChildItem \\srv01\partage\archives -Recurse | Measure-Object -Property Length -Sum");
        for (var i = 0; i < 20; i++) window.PreviousWord();
        Settle(window, "curseur au milieu d'une longue saisie");
        Capture(window, "5-curseur");
        window.Type(@"C:\Windows\Temp");
        window.PreviousWord();
        Settle(window, "curseur au milieu d'un chemin");
        Capture(window, "5-chemin");
        window.Type("meta");
        Settle(window, "planète à configurer");
        Capture(window, "5-configurer");
        window.Validate();
        Check(window.Session.Query == "meta = ", "Entrée sur une planète vide commence la phrase qui la remplit");
        window.Type("build = w");
        Settle(window, "choix de ce qu'une planète ouvre");
        Capture(window, "5-associer");
        window.Validate();
        Settle(window, "retour en orbite après le réglage");
        Check(window.IsOpen && window.Session is { Mode: SceneMode.Orbit, SelectedPlanet.Key: "build" }, "Une fois réglée, la planète revient devant");
        window.Type("?");
        Settle(window, "aide");
        Capture(window, "5-aide");
        window.Validate();
        Check(window.Session.Query == "? ouvrir", "Entrée ouvre le thème choisi dans l'aide");
        window.Validate();
        Check(window.Session.Query == "bloc", "Entrée essaie l'exemple choisi dans l'aide");

        window.History.Add("https://github.com/Minuitrx/Black-orbital-explorer");
        window.History.Add("Un texte copié sur\nplusieurs lignes 🚀, assez long pour dépasser largement la largeur de la colonne des résultats");
        window.History.Add("dotnet publish src/Launcher.App -c Release");
        window.Type("clip");
        window.Validate();
        Settle(window, "historique");
        Check(window.Session.IsInside && window.Session.Rows.Count == 3, "Entrée sur le presse-papiers ouvre l'historique");
        Capture(window, "6-presse-papiers");
        window.Session.SelectRow(1);
        window.HoldControl(true);
        Settle(window, "texte copié en entier, lignes numérotées");
        Capture(window, "5-copie-entiere");
        window.HoldControl(false);
        window.Type("qr https://github.com/Minuitrx/Black-orbital-explorer");
        Settle(window, "QR code");
        Capture(window, "5-qr");
        window.History.Add("{\"serveur\":\"srv01\",\"ports\":[80,443],\"actif\":true}");
        window.Type("texte");
        Settle(window, "texte copié, transformé");
        Capture(window, "5-texte");
        Check(window.Session.Answer?.Contains("\"serveur\": \"srv01\"", StringComparison.Ordinal) == true, "Un JSON copié devient lisible");

        window.PressEscape();
        Check(window.IsOpen && window.Session.Mode == SceneMode.Orbit, "Échap revient en orbite");
        Settle(window, "retour en orbite");
        window.PressEscape();
        CheckClosed(window, "Échap ferme et libère la partie graphique");
        CheckIdle(window, "fermé");
        Check(window.AppCount > 0, $"Le menu Démarrer est lu : {window.AppCount} applis");
        var firstClosed = ProcessMeter.PrivateMegabytes();

        var times = new List<double>();
        foreach (var duration in OpenDurationsMs)
        {
            window.Open();
            if (!window.IsOpen) break;
            times.Add(window.LastOpenMs);
            window.RunFor(duration);
            window.Close();
        }
        Check(times.Count == OpenDurationsMs.Length, $"La scène se rouvre {OpenDurationsMs.Length} fois, fermée en pleine animation");
        CheckClosed(window, "Tout est libéré après plusieurs ouvertures");
        var memory = ProcessMeter.PrivateMegabytes();
        Check(memory < firstClosed + 8, $"La mémoire ne grossit pas : {firstClosed:0.0} Mo puis {memory:0.0} Mo après {OpenDurationsMs.Length} ouvertures");
        times.Sort();
        if (times.Count > 0) Note($"Ouverture : médiane {times[times.Count / 2]:0.0} ms, pire {times[^1]:0.0} ms (objectif du brief : moins de 50 ms)");
        Note($"Mémoire privée une fois fermé : {memory:0.0} Mo (objectif du brief : moins de 40 Mo)");

        var facts = BlackOrbital.Windows.ComputerProbe.Read();
        AppFiles.Log($"Ce PC : {string.Join(" ; ", facts.Take(facts.Count - 3).Select(f => $"{f.Description} = {f.Name}"))}");
        Check(facts[0].Name.StartsWith("Windows", StringComparison.Ordinal) && facts.Count(f => f.Share > 0) == 2, "Les informations du PC se lisent");
        var denied = QuickAnswers.For("erreur 0x80070005");
        Check(denied.Count == 3 && denied[1].Name == "5", $"Un code d'erreur est traduit par Windows : « {(denied.Count > 0 ? denied[0].Name : "")} »");
        CheckEndurance(window);

        if (!software) return;
        CheckScale(window, 2560, 1440, 1);
        CheckScale(window, 2560, 1440, 1.5f);
        CheckScale(window, 3840, 2160, 2);
    }

    /// <summary>Le lanceur reste ouvert des jours : rien ne doit s'accumuler. Une seule fuite par ouverture se verrait ici.</summary>
    private void CheckEndurance(LauncherWindow window)
    {
        const int warmup = 20, cycles = 120, half = (cycles - warmup) / 2, tolerated = 10;
        const double toleratedMegabytes = 3;
        string[] queries = ["", "dev", "?", "45*2", "192.168.1.0/24 en /26", "mode", "zzzz", "é ^ 🚀"];
        (uint Handles, uint Gdi, uint User) before = default;
        var memory = new List<double>();
        for (var i = 0; i < cycles; i++)
        {
            if (i == warmup) before = ProcessMeter.Handles();
            window.Open();
            if (!window.IsOpen) break;
            window.RunFor(5);
            window.Type(queries[i % queries.Length]);
            window.RunFor(10);
            window.Close();
            memory.Add(ProcessMeter.PrivateMegabytes());
        }
        CheckClosed(window, $"Tout est libéré après {cycles} ouvertures avec saisie");
        var after = ProcessMeter.Handles();
        var span = $"entre la {warmup}e et la {cycles}e ouverture";
        Check(before.Handles > 0 && after.Handles <= before.Handles + tolerated && after.Gdi <= before.Gdi + tolerated && after.User <= before.User + tolerated,
            $"Aucun objet Windows ne s'accumule {span} : {before.Handles} puis {after.Handles} descripteurs, {before.Gdi} puis {after.Gdi} GDI, {before.User} puis {after.User} USER");
        if (memory.Count < cycles) return;
        // Windows rend la mémoire graphique avec retard : elle oscille de plusieurs Mo d'une ouverture à l'autre. Une vraie fuite,
        // elle, fait monter le plancher. Mesuré sur 500 ouvertures : 18,3 Mo au début, 18,4 Mo à la fin, 25,6 Mo au plus haut.
        double early = memory.Skip(warmup).Take(half).Min(), late = memory.Skip(warmup + half).Min();
        Check(late <= early + toleratedMegabytes, $"La mémoire ne s'accumule pas {span} : plancher à {early:0.0} puis {late:0.0} Mo, {memory.Max():0.0} Mo au plus haut");
    }

    /// <summary>Grand écran agrandi par Windows : la scène doit rester entière, et les clics tomber au bon endroit.</summary>
    private void CheckScale(LauncherWindow window, int width, int height, float scale)
    {
        var step = $"{width}x{height} à {scale * 100:0} %";
        window.ForcedSize = (width, height);
        window.ForcedScale = scale;
        window.ForceAnimations = false; // sans carte graphique, animer en 4K prendrait des minutes
        window.Open();
        Check(window.IsOpen && window.PixelSize == (width, height), $"La scène s'ouvre en {step}");
        if (!window.IsOpen) return;
        Settle(window, step);
        var name = $"{width}-{scale * 100:0}";
        var pixels = Capture(window, $"7-orbite-{name}");
        CheckVisible(pixels, window, step, window.Scene.Bodies[^1]);
        CheckBlack(pixels, window, step, bottomToo: true);

        var target = window.Scene.Bodies.First(b => window.Scene.Planets[b.Index] != window.Session.SelectedPlanet);
        var planet = window.Scene.Planets[target.Index];
        window.ClickAt((int)(target.X * window.PixelScale), (int)(target.Y * window.PixelScale));
        Check(window.Session.SelectedPlanet == planet, $"Un clic choisit la planète visée, « {planet.Key} » ({step})");
        Settle(window, $"clic, {step}");
        window.Type("mode");
        Settle(window, $"liste, {step}");
        Capture(window, $"7-liste-{name}");
        window.Close();
        CheckClosed(window, $"Tout est libéré ({step})");
    }

    private void Settle(LauncherWindow window, string step)
    {
        var before = window.FramesDrawn;
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        window.RunFor(SettleTimeoutMs, () => !window.IsMoving);
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds;
        var frames = window.FramesDrawn - before;
        // Une ou deux images ne mesurent aucune vitesse.
        var rate = frames >= 10 ? $", {frames} images, {frames / elapsed:0} images/s" : "";
        Check(window.IsOpen && !window.IsMoving, $"La scène s'immobilise : {step}{rate}");
    }

    /// <summary>Rien ne doit être dessiné, et le processeur doit rester au repos.</summary>
    private void CheckIdle(LauncherWindow window, string step)
    {
        window.RunFor(200);
        var frames = window.FramesDrawn;
        var cpu = ProcessMeter.CpuMilliseconds();
        window.RunFor(IdleMs);
        var used = ProcessMeter.CpuMilliseconds() - cpu;
        Check(window.FramesDrawn == frames, $"Aucune image dessinée au repos ({step})");
        Check(used <= 40, $"Processeur au repos ({step}) : {used:0} ms de calcul en {IdleMs / 1000:0} s");
    }

    private void CheckClosed(LauncherWindow window, string label) =>
        Check(!window.IsOpen && window.Session.Mode == SceneMode.Hidden && window.LeakedReferences == 0,
            $"{label} ({window.LeakedReferences} référence restante)");

    private byte[] Capture(LauncherWindow window, string name)
    {
        var (width, height) = window.PixelSize;
        var pixels = new byte[width * height * 4];
        window.CaptureNow(pixels);
        PngWriter.Save(Path.Combine(folder, name + ".png"), pixels, width, height);
        return pixels;
    }

    /// <summary>La planète choisie doit être dessinée : sinon un écran noir passerait pour conforme.</summary>
    private void CheckVisible(byte[] pixels, LauncherWindow window, string step, SceneBody body)
    {
        var (width, height) = window.PixelSize;
        var scale = window.PixelScale;
        // En orbite, le centre de la planète. À l'horizon, le bord lumineux de l'arc, sous le texte de recherche.
        var top = body.Glow > .5f ? body.Y - body.Radius : body.Y - body.Radius * .4f;
        int centerX = (int)(body.X * scale), centerY = (int)(top * scale), side = (int)(6 * scale);
        double red = 0, green = 0, blue = 0;
        var count = 0;
        for (var y = Math.Max(0, centerY - side); y < Math.Min(height, centerY + side); y++)
        {
            for (var x = Math.Max(0, centerX - side); x < Math.Min(width, centerX + side); x++, count++)
            {
                var i = (y * width + x) * 4;
                (blue, green, red) = (blue + pixels[i], green + pixels[i + 1], red + pixels[i + 2]);
            }
        }
        var light = count == 0 ? 0 : (red + green + blue) / count / 3;
        Check(light > 40, $"La planète choisie est bien dessinée ({step}, luminosité {light:0} sur 255)");
    }

    private void CheckBlack(byte[] pixels, LauncherWindow window, string step, bool bottomToo)
    {
        const int side = 48;
        var (width, height) = window.PixelSize;
        var lit = 0;
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                lit += Lit(x, y) + Lit(width - 1 - x, y);
                if (bottomToo) lit += Lit(x, height - 1 - y) + Lit(width - 1 - x, height - 1 - y);
            }
        }
        var black = 0;
        for (var i = 0; i < pixels.Length; i += 4) if (pixels[i] == 0 && pixels[i + 1] == 0 && pixels[i + 2] == 0) black++;
        Check(lit == 0, $"Fond #000000 exact dans les coins ({step}), noir pur sur {black * 100.0 / (width * height):0} % de l'image");

        int Lit(int x, int y)
        {
            var i = (y * width + x) * 4;
            return pixels[i] == 0 && pixels[i + 1] == 0 && pixels[i + 2] == 0 ? 0 : 1;
        }
    }

    private void Check(bool ok, string label)
    {
        _failed |= !ok;
        Write($"{(ok ? "[OK]   " : "[ÉCHEC]")} {label}");
    }

    private void Note(string text) => Write($"[INFO]  {text}");

    private string ReportPath => Path.Combine(folder, "rapport.txt");

    /// <summary>Écrit au fil de l'eau : en cas de blocage, la dernière ligne dit où.</summary>
    private void Write(string line) => File.AppendAllText(ReportPath,
        $"{System.Diagnostics.Stopwatch.GetElapsedTime(_start).TotalSeconds,6:0.0} s  {line}{Environment.NewLine}", Encoding.UTF8);
}
