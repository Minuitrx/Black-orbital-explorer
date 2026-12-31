using System.Diagnostics;
using System.Text;
using BlackOrbital.Core;

namespace BlackOrbital.Tests;

/// <summary>Commandes PowerShell du métier, codes d'écran bleu, ports d'un domaine et adresses en binaire.</summary>
public class RecipeTests
{
    [Theory]
    [InlineData("débloquer un compte ad", "Unlock-ADAccount NOM")]
    [InlineData("débloque le compte", "Unlock-ADAccount NOM")]
    [InlineData("comment joindre le domaine ?", "Add-Computer -DomainName DOMAINE -Restart")]
    [InlineData("renommer le pc", "Rename-Computer -NewName NOM -Restart")]
    [InlineData("commande bitlo", "(Get-BitLockerVolume C:).KeyProtector")]
    [InlineData("adresse ip linux", "ip -br a")]
    [InlineData("ouvrir un port linux 8080", "sudo ufw allow 8080/tcp")]
    [InlineData("mettre a jour debian", "sudo apt update && sudo apt upgrade")]
    [InlineData("enregistrer la config cisco", "copy running-config startup-config")]
    [InlineData("créer un vlan cisco", "configure terminal\nvlan 10\nname NOM\nend")]
    [InlineData("ports à l'écoute", "Get-NetTCPConnection -State Listen | Sort-Object LocalPort")] // Windows d'abord
    [InlineData("qui utilise le port 3389", "Get-Process -Id (Get-NetTCPConnection -LocalPort 3389).OwningProcess")]
    public void Trouve_une_commande_avec_des_mots_simples(string typed, string command)
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var session = new LauncherSession(new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate)), usage);
        session.Show();
        session.Type(typed);
        Assert.Equal(command, session.Answer);
        Assert.Equal(command, session.Whole); // elle se lit en entier avant d'être copiée
    }

    [Theory]
    [InlineData("compte")] // un seul mot, sans « commande »
    [InlineData("commande")]
    [InlineData("powershell")]
    [InlineData("comment ça marche")]
    [InlineData("renommer le pc 443")]
    [InlineData("ordinateur portable")]
    public void Ne_repond_pas_a_moitie(string typed) => Assert.Null(Recipes.For(typed));

    [Fact]
    public void Un_fichier_qui_porte_ce_nom_passe_avant()
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var engine = new SearchEngine(catalog.Planets, usage, catalog.Extras);
        engine.SetFiles(SearchList.From([new LauncherCommand("file:1", "", "renommer le pc.txt", @"C:\a\renommer le pc.txt")]));
        var session = new LauncherSession(engine, usage);
        session.Show();
        session.Type("renommer le pc");
        Assert.Equal("renommer le pc.txt", session.Rows[0].Name);
    }

    [Theory]
    [InlineData("ecran bleu 0x7e", "0x0000007E SYSTEM_THREAD_EXCEPTION_NOT_HANDLED")]
    [InlineData("code d'arrêt 0x0000007e", "0x0000007E SYSTEM_THREAD_EXCEPTION_NOT_HANDLED")]
    [InlineData("code arret 124", "0x00000124 WHEA_UNCORRECTABLE_ERROR")]
    [InlineData("bsod critical process died", "0x000000EF CRITICAL_PROCESS_DIED")]
    public void Lit_un_code_d_ecran_bleu(string typed, string start) => Assert.StartsWith(start, QuickAnswers.For(typed)[0].Value);

    [Fact]
    public void Ecran_bleu_seul_dit_d_abord_ou_lire_le_dernier() => Assert.Contains("Get-WinEvent", QuickAnswers.For("ecran bleu")[0].Value);

    [Fact]
    public void Les_ports_d_un_domaine_ne_sont_pas_ceux_de_radius()
    {
        Assert.Equal(["53", "88", "123", "135", "389", "445", "464", "636", "3268", "3269", "49152-65535"], QuickAnswers.For("ports ad").Select(r => r.Value));
        Assert.Equal(["135", "49152-65535"], QuickAnswers.For("port rpc").Select(r => r.Value));
        Assert.Equal(["22"], QuickAnswers.For("port ssh").Select(r => r.Value));
    }

    [Theory]
    [InlineData("100 mbps en mo/s", "12,5 Mo/s", "100 Mbit/s", "80 s")]
    [InlineData("2,5 Gbit/s", "312,5 Mo/s", "2,5 Gbit/s", "3,2 s")]
    [InlineData("550 MB/s", "4,4 Gbit/s", "550 Mo/s", "1,82 s")]
    [InlineData("7000 mo/s", "56 Gbit/s", "7 Go/s", "0,14 s")]
    public void Convertit_un_debit(string typed, params string[] expected) => Assert.Equal(expected, QuickAnswers.For(typed).Select(r => r.Value.Replace(' ', ' ').Replace(' ', ' ')));

    [Fact]
    public void Ecrit_une_adresse_en_binaire() =>
        Assert.Equal(["11000000.10101000.00000001.00001010", "11111111.11111111.11111111.11000000", "11000000.10101000.00000001.00000000"],
            QuickAnswers.For("192.168.1.10/26 en binaire").Select(r => r.Value));

    [Theory]
    [InlineData("0.0.0.63", "/26")]
    [InlineData("wildcard 0.0.255.255", "/16")]
    [InlineData("0.0.0.64", null)] // pas un masque
    [InlineData("0.0.0.0", null)]
    public void Lit_un_masque_inverse(string typed, string? expected) => Assert.Equal(expected, QuickAnswers.For(typed).FirstOrDefault()?.Name);

    /// <summary>Sous Linux, bash lit chaque commande sans la lancer.</summary>
    [Fact]
    public void Chaque_commande_linux_est_ecrite_correctement()
    {
        if (!OperatingSystem.IsLinux()) return;
        var info = new ProcessStartInfo("bash", ["-n"]) { RedirectStandardInput = true, RedirectStandardError = true };
        using var shell = Process.Start(info)!;
        shell.StandardInput.Write(string.Join('\n', Recipes.LinuxCommands) + "\n");
        shell.StandardInput.Close();
        Assert.Equal("", shell.StandardError.ReadToEnd());
        shell.WaitForExit();
        Assert.Equal(0, shell.ExitCode);
    }

    /// <summary>Sous Windows, PowerShell lit chaque commande sans la lancer : écriture juste, et paramètres connus de la commande.</summary>
    [Fact]
    public void Chaque_commande_est_ecrite_correctement()
    {
        Assert.Equal(Recipes.Commands.Count(), Recipes.Commands.Distinct().Count());
        if (!OperatingSystem.IsWindows()) return;
        const string script = """
            $n = 0
            foreach ($line in [Console]::In.ReadToEnd() -split "`n") {
              if (-not $line.Trim()) { continue }
              $n++; $errors = $null
              $ast = [Management.Automation.Language.Parser]::ParseInput($line, [ref]$null, [ref]$errors)
              foreach ($e in $errors) { "FAUTE $($e.Message) : $line" }
              foreach ($c in $ast.FindAll({ $args[0] -is [Management.Automation.Language.CommandAst] }, $true)) {
                $known = Get-Command $c.GetCommandName() -ErrorAction SilentlyContinue
                if (-not $known) { "ABSENTE $($c.GetCommandName())"; continue }
                if ($known.CommandType -notin 'Cmdlet', 'Function') { continue }
                foreach ($p in $c.CommandElements | Where-Object { $_ -is [Management.Automation.Language.CommandParameterAst] }) {
                  if (-not ($known.Parameters.Keys | Where-Object { $_ -like "$($p.ParameterName)*" })) { "FAUTE -$($p.ParameterName) inconnu : $line" }
                }
              }
            }
            "LUES $n"
            """;
        var info = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) info.ArgumentList.Add(argument);
        info.Environment.Remove("PSModulePath"); // hérité de PowerShell 7, il cacherait des modules de Windows PowerShell
        using var shell = Process.Start(info)!;
        shell.StandardInput.Write(string.Join('\n', Recipes.Commands));
        shell.StandardInput.Close();
        var output = shell.StandardOutput.ReadToEnd();
        shell.WaitForExit();
        // Les modules absents du serveur de test, comme Active Directory, ne sont lus que pour leur écriture.
        Assert.Contains($"LUES {Recipes.Commands.Count()}", output);
        Assert.DoesNotContain("FAUTE", output);
        Assert.DoesNotContain(output.Split('\n'), l => l.StartsWith("ABSENTE", StringComparison.Ordinal) && !l.Contains("-AD", StringComparison.Ordinal) && !l.Contains("repadmin", StringComparison.Ordinal));
    }
}

public class QueryHistoryTests
{
    [Fact]
    public void Rappelle_les_saisies_puis_rend_le_brouillon()
    {
        var typed = new QueryHistory();
        typed.Add("12*3");
        typed.Add("  ");
        typed.Add("port ad");
        Assert.Equal("port ad", typed.Previous("bro"));
        Assert.Equal("12*3", typed.Previous("port ad"));
        Assert.Null(typed.Previous("12*3")); // rien de plus ancien : la saisie reste
        Assert.Equal("port ad", typed.Next());
        Assert.Equal("bro", typed.Next());
        Assert.Null(typed.Next());
    }

    [Fact]
    public void Ne_garde_ni_doublon_ni_trop_de_saisies()
    {
        var typed = new QueryHistory(2);
        foreach (var query in new[] { "a", "b", "a", "c" }) typed.Add(query);
        Assert.Equal("c", typed.Previous(""));
        Assert.Equal("a", typed.Previous("c"));
        Assert.Null(typed.Previous("a"));
    }

    [Fact]
    public void La_saisie_deja_a_l_ecran_est_sautee()
    {
        var typed = new QueryHistory();
        typed.Add("a");
        typed.Add("b");
        Assert.Equal("a", typed.Previous("b"));
    }
}

public class CompareTests
{
    [Theory]
    [InlineData("différence entre tcp et udp", "TCP", "UDP")]
    [InlineData("gpo vs intune", "GPO", "Intune")]
    [InlineData("quelle est la différence entre un nas et un san ?", "NAS", "SAN")]
    public void Compare_deux_mots_du_metier(string typed, string first, string second)
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var session = new LauncherSession(new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate)), usage);
        session.Show();
        session.Type(typed);
        Assert.Equal(2, session.Rows.Count);
        Assert.StartsWith(first + " ·", session.Rows[0].Name);
        Assert.StartsWith(second + " ·", session.Rows[1].Name);
    }

    [Theory]
    [InlineData("tcp et spotify")]
    [InlineData("ssl vs tls")] // le même terme
    [InlineData("vs")]
    public void Ne_compare_que_deux_mots_connus(string typed) => Assert.Null(Glossary.For(typed));

    [Fact]
    public void Une_piece_du_pc_passe_en_tete()
    {
        PlanetItem[] rows = [new("Windows 11", "Version 25H2", "", ""), new("RX 6800", "Carte graphique · pilote 32", "", ""), new("16 Go sur 32 Go", "Mémoire utilisée", "", "")];
        Assert.Equal("RX 6800", ComputerAnswers.Focus(rows, "GPU")[0].Name);
        Assert.Equal("16 Go sur 32 Go", ComputerAnswers.Focus(rows, "ram")[0].Name);
        Assert.Equal("Windows 11", ComputerAnswers.Focus(rows, "pc")[0].Name);
        Assert.Contains(Phrases.Read("quelle est ma carte graphique ?"), m => ComputerAnswers.Asks(m.Query) && m.Query == "carte graphique");
    }
}

public class NoteOrFileTests
{
    [Theory]
    [InlineData("notes projet", "notes projet 2026.docx")]
    [InlineData("note de frais", "de frais", "note de frais mars.pdf")]
    public void Un_fichier_de_notes_reste_trouvable(string typed, params string[] expected)
    {
        var usage = new UsageTracker(new FakeClock());
        var engine = new SearchEngine([], usage);
        engine.SetFiles(SearchList.From([new LauncherCommand("file:1", "", "notes projet 2026.docx", ""), new LauncherCommand("file:2", "", "note de frais mars.pdf", "")]));
        Assert.Equal(expected, engine.Search(typed).Select(r => r.Command.Name));
    }
}

public class FalseFriendTests
{
    /// <summary>Des saisies ordinaires qui ressemblent à une commande : elles restent des recherches, telles quelles.</summary>
    [Theory]
    [InlineData("film en français")]
    [InlineData("connexion banque")]
    [InlineData("comment changer un pneu")]
    [InlineData("compte bancaire")]
    [InlineData("service client")]
    [InlineData("port usb")]
    [InlineData("route 66")]
    [InlineData("fromage ou dessert")]
    [InlineData("kill bill")]
    public void Une_recherche_ordinaire_le_reste(string typed)
    {
        var usage = new UsageTracker(new FakeClock());
        var catalog = new CommandCatalog([]);
        var session = new LauncherSession(new SearchEngine(catalog.Planets, usage, catalog.Extras, new WebSearch(WebSearch.DefaultTemplate)), usage);
        session.Show();
        session.Type(typed);
        Assert.Equal([$"Chercher « {typed} »"], session.Rows.Select(r => r.Name.Replace(' ', ' ')));
    }
}
