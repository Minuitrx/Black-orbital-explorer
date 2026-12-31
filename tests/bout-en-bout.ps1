# Test de bout en bout sur une vraie session Windows, réservé à la CI.
# Il appuie sur de vraies touches et lance un faux VALORANT.exe : ne le lance pas sur un PC où Vanguard est installé.
param(
    [Parameter(Mandatory)] [string] $Executable,
    [Parameter(Mandatory)] [string] $Sortie
)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'Ce test ne se lance que dans GitHub Actions.' }

Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Natif {
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr w, int id, uint mods, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr w, int id);
    [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, uint m, IntPtr a, IntPtr b);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr w, int mode);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr w, System.Text.StringBuilder t, int max);
}
'@

New-Item -ItemType Directory -Force $Sortie | Out-Null
$journal = Join-Path $env:LOCALAPPDATA 'Black Orbital Explorer/journal.txt'
Remove-Item $journal -ErrorAction SilentlyContinue
$script:echecs = 0

function Verifier([bool] $ok, [string] $texte) {
    if (-not $ok) { $script:echecs++ }
    $ligne = "$(if ($ok) { '[OK]   ' } else { '[ÉCHEC]' }) $texte"
    Write-Host $ligne
    Add-Content (Join-Path $Sortie 'bout-en-bout.txt') $ligne -Encoding utf8
}
function Compter([string] $motif) {
    if (Test-Path $journal) { @(Get-Content $journal -Encoding utf8 | Where-Object { $_ -like "*$motif*" }).Count } else { 0 }
}
function Attendre([scriptblock] $condition, [int] $secondes = 15) {
    $fin = (Get-Date).AddSeconds($secondes)
    while ((Get-Date) -lt $fin) { if (& $condition) { return $true }; Start-Sleep -Milliseconds 100 }
    return $false
}
function Appuyer([byte[]] $touches) {
    foreach ($t in $touches) { [Natif]::keybd_event($t, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 30 }
    [array]::Reverse($touches)
    foreach ($t in $touches) { [Natif]::keybd_event($t, 0, 2, [UIntPtr]::Zero); Start-Sleep -Milliseconds 30 }
}
function RaccourciLibre {
    $libre = [Natif]::RegisterHotKey([IntPtr]::Zero, 99, 1, 0x20)
    if ($libre) { [Natif]::UnregisterHotKey([IntPtr]::Zero, 99) | Out-Null }
    return $libre
}
function Photographier([string] $nom) {
    $zone = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = [System.Drawing.Bitmap]::new($zone.Width, $zone.Height)
    $dessin = [System.Drawing.Graphics]::FromImage($image)
    $dessin.CopyFromScreen($zone.Location, [System.Drawing.Point]::Empty, $zone.Size)
    $image.Save((Join-Path (Resolve-Path $Sortie) "$nom.png"))
    $dessin.Dispose(); $image.Dispose()
}
function OuvrirFenetre([string] $programme, [string] $titre) {
    $code = "Add-Type -AssemblyName System.Windows.Forms; `$f = New-Object System.Windows.Forms.Form; `$f.Text = '$titre'; [System.Windows.Forms.Application]::Run(`$f)"
    Start-Process $programme -ArgumentList '-NoProfile', '-Command', "`"$code`"" -PassThru
}

function Saisir([string] $texte) {
    foreach ($c in $texte.ToUpperInvariant().ToCharArray()) {
        $touche = switch ($c) { '*' { 0x6A } '.' { 0xBE } '/' { 0x6F } default { [int]$c } }
        Appuyer ([byte]$touche)
    }
}
function OuvrirScene {
    $avant = Compter 'Ouverture '
    Appuyer $alt, $espace
    $ouverte = Attendre { (Compter 'Ouverture ') -eq $avant + 1 }
    Start-Sleep -Milliseconds 400
    return $ouverte
}
function Valider([string] $texte) {
    OuvrirScene | Out-Null
    Saisir $texte
    Appuyer $entree
    Start-Sleep -Milliseconds 300
}
function DemarrageWindows {
    # La clé n'existe pas toujours sur un Windows neuf : le lanceur la crée.
    $cle = Get-Item 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Run' -ErrorAction SilentlyContinue
    if ($cle) { return $cle.GetValue('Black Orbital Explorer') }
}
function TitreDevant {
    $t = [System.Text.StringBuilder]::new(256)
    [Natif]::GetWindowText([Natif]::GetForegroundWindow(), $t, 256) | Out-Null
    return $t.ToString()
}
# Attend que la fenêtre du Bloc-notes existe avant de la fermer : le lanceur la retrouverait plus tard par son titre.
function FermerBlocNotes([string] $titre) {
    $cherche = { @(Get-Process notepad -ErrorAction SilentlyContinue | Where-Object MainWindowTitle -like "*$titre*") }
    $vue = Attendre { (& $cherche).Count -ge 1 }
    & $cherche | Stop-Process -Force
    Attendre { (& $cherche).Count -eq 0 } 5 | Out-Null
    return $vue
}
function CreerRaccourci([string] $chemin, [string] $cible, [string] $arguments) {
    New-Item -ItemType Directory -Force (Split-Path $chemin) | Out-Null
    $r = (New-Object -ComObject WScript.Shell).CreateShortcut($chemin)
    $r.TargetPath = $cible; $r.Arguments = $arguments; $r.WindowStyle = 1; $r.Save()
}

$entree = 0x0D; $bas = 0x28
$alt = 0x12; $espace = 0x20; $echap = 0x1B
$powershell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
$faux = Join-Path $env:RUNNER_TEMP 'VALORANT.exe'
Copy-Item $powershell $faux -Force
$app = $jeu = $autre = $cobaye = $null

# Scénarios, scripts et raccourcis d'essai.
$dossier = Join-Path $env:APPDATA 'Black Orbital Explorer'
$traces = Join-Path $env:RUNNER_TEMP 'traces'
New-Item -ItemType Directory -Force $dossier, $traces | Out-Null
Set-Content (Join-Path $dossier 'essai.ps1') "Set-Content '$traces/essai.txt' ok" -Encoding utf8
Set-Content (Join-Path $dossier 'risque.ps1') "Set-Content '$traces/risque.txt' ok" -Encoding utf8
$couleurs = '"color": "#19FF8C", "glow": "#0077B3"'
Set-Content (Join-Path $dossier 'scenarios.json') @"
[
  { "key": "essai", "name": "Essai", "description": "", $couleurs, "steps": [
    { "action": "close", "process": "Cobaye" }, { "action": "script", "path": "essai.ps1", "confirm": false } ] },
  { "key": "argu", "name": "Argu", "description": "", $couleurs, "steps": [
    { "action": "open", "target": "powershell.exe", "args": "-NoProfile -WindowStyle Hidden -Command \"Set-Content '$($traces -replace '\\', '/')/args.txt' ok\"" },
    { "action": "open", "target": "powershell.exe", "args": "-NoProfile -Command VALORANT.exe" } ] },
  { "key": "dossiers", "name": "Dossiers", "description": "", $couleurs, "steps": [ { "action": "close", "process": "explorer" } ] },
  { "key": "risque", "name": "Risque", "description": "", $couleurs, "steps": [ { "action": "script", "path": "risque.ps1" } ] }
]
"@ -Encoding utf8
Set-Content (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'zyglonote.txt') 'essai' -Encoding utf8
$menu = Join-Path $env:APPDATA 'Microsoft/Windows/Start Menu/Programs'
$fenetreTest = "-NoProfile -WindowStyle Hidden -Command `"Add-Type -AssemblyName System.Windows.Forms; `$f = New-Object System.Windows.Forms.Form; `$f.Text = 'Zorglub ouvert'; [System.Windows.Forms.Application]::Run(`$f)`""
CreerRaccourci (Join-Path $menu 'Zorglub Test.lnk') $powershell $fenetreTest
CreerRaccourci (Join-Path $menu 'Riot Games/VALORANT.lnk') (Join-Path $env:SystemRoot 'System32/cmd.exe') "/c echo ok > `"$traces\riot.txt`""
$cobayeExe = Join-Path $env:RUNNER_TEMP 'Cobaye.exe'
Copy-Item $powershell $cobayeExe -Force
try {
    Verifier (RaccourciLibre) 'Alt + Espace est libre avant le lancement'
    $app = Start-Process $Executable -PassThru
    Verifier (Attendre { (Compter 'Ouverture ') -eq 1 }) 'Le lanceur démarre et ouvre la scène'
    $fenetre = [Natif]::FindWindow('BlackOrbitalExplorer', [NullString]::Value)
    Verifier ([Natif]::IsWindowVisible($fenetre)) 'La fenêtre est visible'
    Verifier (-not (RaccourciLibre)) 'Le lanceur tient Alt + Espace'

    Appuyer $echap
    Verifier (Attendre { (Compter 'Fermeture') -eq 1 }) 'Échap ferme la scène'
    Verifier (-not [Natif]::IsWindowVisible($fenetre)) 'La fenêtre est cachée'

    Appuyer $alt, $espace
    Verifier (Attendre { (Compter 'Ouverture ') -eq 2 }) 'Alt + Espace ouvre la scène'
    Start-Sleep -Seconds 3
    Verifier ([Natif]::GetForegroundWindow() -eq $fenetre) 'La scène a le clavier'
    Photographier 'ecran-orbite'
    foreach ($lettre in 'DEV'.ToCharArray()) { Appuyer ([byte][char]$lettre) }
    Start-Sleep -Seconds 4
    Photographier 'ecran-horizon'
    Appuyer $alt, $espace
    Verifier (Attendre { (Compter 'Fermeture') -eq 2 }) 'Alt + Espace referme la scène'

    Start-Sleep -Seconds 1
    $app.Refresh(); $avant = $app.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds 5
    $app.Refresh(); $calcul = $app.TotalProcessorTime.TotalMilliseconds - $avant
    Verifier ($calcul -le 20) "Fermé, le processeur est au repos : $calcul ms de calcul en 5 s"

    Verifier (Attendre { (Compter 'Menu Démarrer lu') -eq 1 }) 'Le menu Démarrer est lu'
    Verifier ((Compter 'Icône refusée') -eq 0) 'L''icône est près de l''horloge'

    $ouvertures = Compter 'Ouverture '
    $second = Start-Process $Executable -PassThru
    Verifier (Attendre { (Compter 'Ouverture ') -eq $ouvertures + 1 }) 'Relancer l''exécutable ouvre la scène'
    Verifier ($second.WaitForExit(5000)) 'Un seul lanceur reste ouvert'
    Verifier (Attendre { [Natif]::GetForegroundWindow() -eq $fenetre } 5) 'La scène relancée a le clavier'
    Appuyer $echap

    Valider '45*2.5'
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '112,5' } 3) 'Entrée copie le résultat d''un calcul'

    OuvrirScene | Out-Null
    Saisir '45*2'
    Appuyer 0x25
    Saisir '1'
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '540' } 3) 'La flèche gauche permet de corriger au milieu de la saisie'

    Valider '10.20.30.40/22'
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '10.20.28.0/22' } 3) 'Entrée copie le réseau d''une adresse IP'

    Set-Clipboard "172.16.5.9/20`r`nautre ligne"; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '172.16.0.0/20' } 3) 'Ctrl + V colle dans la saisie'

    Set-Clipboard 'Combien font 12*8 ?'; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '96' } 3) 'Une phrase simple donne sa réponse'
    Valider '*2'
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '192' } 3) 'Un calcul repart du dernier résultat'

    OuvrirScene | Out-Null
    Saisir '10.20.30.40/22'
    [Natif]::PostMessage($fenetre, 0x20A, [IntPtr](-120 -shl 16), [IntPtr]::Zero) | Out-Null
    Start-Sleep -Milliseconds 200
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '255.255.252.0' } 3) 'La molette descend d''une ligne'

    Valider 'ip'
    $adresses = @([System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | ForEach-Object { $_.GetIPProperties().UnicastAddresses } | ForEach-Object { $_.Address.ToString() })
    $copiee = Attendre { $adresses -contains (Get-Clipboard -Raw) } 3
    Verifier $copiee "Entrée copie l'adresse IP du PC : $(Get-Clipboard -Raw) parmi $($adresses -join ', ')"

    Set-Clipboard 'premier'; Start-Sleep -Milliseconds 300
    Set-Clipboard 'deuxieme'; Start-Sleep -Milliseconds 300
    $secret = [System.Windows.Forms.DataObject]::new()
    $secret.SetText('mot-de-passe')
    $secret.SetData('ExcludeClipboardContentFromMonitorProcessing', [IO.MemoryStream]::new([byte[]](1, 0, 0, 0)))
    [System.Windows.Forms.Clipboard]::SetDataObject($secret, $true); Start-Sleep -Milliseconds 300
    Valider 'clip'
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq 'deuxieme' } 3) 'L''historique rend le dernier texte et ignore le mot de passe'
    Valider 'clip'
    Appuyer $bas; Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq 'premier' } 3) 'Une flèche choisit le texte précédent'

    Set-Clipboard 'deuxieme'; Start-Sleep -Milliseconds 300
    Valider 'clip'
    Appuyer 0x11, 0x32
    Verifier (Attendre { (Get-Clipboard -Raw) -eq 'premier' } 3) 'Ctrl + 2 valide la deuxième ligne'
    Set-Clipboard 'autre chose'; Start-Sleep -Milliseconds 300
    Valider '12*3'
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '36' } 3) 'Un calcul se copie'
    Set-Clipboard 'autre chose'; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x26
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq '36' } 3) 'Ctrl + flèche haut rappelle la saisie précédente'
    # AltGr est un Ctrl et un Alt : avec un chiffre, il écrit un caractère et ne valide rien.
    OuvrirScene | Out-Null
    Saisir '10.20.30.40/22'
    $fermetures = Compter 'Fermeture'
    Appuyer 0x11, $alt, 0x32
    Start-Sleep -Milliseconds 300
    Verifier ((Compter 'Fermeture') -eq $fermetures) 'AltGr + 2 ne valide rien'
    Appuyer $echap; Appuyer $echap; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Saisir 'zyglon'
    Appuyer 0x11, 0x43
    Verifier (Attendre { (Get-Clipboard -Raw) -like '*\zyglonote.txt' } 3) 'Ctrl + C copie le chemin d''un fichier'

    $notes = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Notes rapides.txt'
    Valider 'note rappeler zyglotron 14h'
    Verifier (Attendre { (Test-Path $notes) -and (Get-Content $notes -Raw) -match '^\d\d/\d\d/\d{4} \d\d:\d\d  rappeler zyglotron 14h\r\n$' } 5) "Une note s'ajoute au fichier : $(if (Test-Path $notes) { Get-Content $notes -Raw })"
    Verifier ((Compter 'zyglotron') -eq 0) 'Le texte d''une note n''entre pas dans le journal'

    # Entrée gardée enfoncée : Windows répète la touche sans la relâcher. La liste s'ouvre, rien n'est copié.
    Set-Clipboard 'troisieme'; Start-Sleep -Milliseconds 300
    Set-Clipboard 'premier'; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Saisir 'clip'
    $fermetures = Compter 'Fermeture'
    foreach ($i in 1..6) { [Natif]::keybd_event($entree, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 40 }
    [Natif]::keybd_event($entree, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 300
    Verifier ((Compter 'Fermeture') -eq $fermetures -and [Natif]::IsWindowVisible($fenetre)) 'Garder Entrée enfoncée ne valide pas deux fois'
    Appuyer $echap; Appuyer $echap; Start-Sleep -Milliseconds 300

    Valider 'mdp 20'
    Verifier (Attendre { (Get-Clipboard -Raw).Length -eq 20 } 3) 'Entrée copie un mot de passe de 20 caractères'
    $formats = [System.Windows.Forms.Clipboard]::GetDataObject().GetFormats()
    Verifier (@('ExcludeClipboardContentFromMonitorProcessing', 'CanIncludeInClipboardHistory', 'CanUploadToCloudClipboard' | Where-Object { $formats -notcontains $_ }).Count -eq 0) 'Le mot de passe demande à ne pas être gardé'
    Valider 'clip'
    Appuyer $entree
    Verifier (Attendre { (Get-Clipboard -Raw) -eq 'premier' } 3) 'Notre historique ne l''a pas gardé'

    $cobaye = OuvrirFenetre $cobayeExe 'Cobaye'
    Attendre { $cobaye.Refresh(); $cobaye.MainWindowHandle -ne 0 } | Out-Null
    Start-Sleep -Milliseconds 500
    Valider 'essai'
    Verifier (Attendre { Test-Path "$traces/essai.txt" }) 'Un scénario lance son script'
    Verifier (Attendre { $cobaye.HasExited }) 'Un scénario ferme une appli proprement'

    $cobaye = OuvrirFenetre $cobayeExe 'Titre du cobaye'
    Attendre { $cobaye.Refresh(); $cobaye.MainWindowHandle -ne 0 } | Out-Null
    Start-Sleep -Milliseconds 500
    Valider 'ferme cobaye'
    Verifier (Attendre { $cobaye.HasExited }) '« ferme » suivi du nom d''une appli ferme sa fenêtre'
    Verifier ((Compter 'Titre du cobaye') -eq 0) 'Son titre n''est pas dans le journal'

    Valider 'volume 30'
    Verifier (Attendre { (Compter 'Volume réglé : 30 %') + (Compter 'aucune sortie audio') -eq 1 } 5) "Le volume répond : $(Get-Content $journal -Encoding utf8 | Where-Object { $_ -like '*Volume*' })"
    if ((Compter 'aucune sortie audio') -eq 1) { Attendre { [Natif]::FindWindow('#32770', 'Black Orbital Explorer') -ne [IntPtr]::Zero } | Out-Null; Appuyer $entree; Start-Sleep -Milliseconds 300 }

    Valider 'clip deuxi'
    Verifier (Attendre { (Get-Clipboard -Raw) -eq 'deuxieme' } 3) 'La recherche dans les copies retrouve un texte'

    Verifier ((Compter 'Prêt · version *.*.* (') -ge 1) 'La version et le commit sont dans le journal'

    Set-Clipboard "> Set-Content '$traces/terminal.txt' `"qzxmot du terminal`"; exit"; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { (Test-Path "$traces/terminal.txt") -and (Get-Content "$traces/terminal.txt" -Raw).Trim() -eq 'qzxmot du terminal' }) 'Une commande tapée se lance, guillemets compris'
    # Une commande trop longue pour la saisie : coupée, elle ferait autre chose. Elle ne doit pas partir.
    Set-Clipboard ("> Set-Content '$traces/coupe.txt' ok; exit #" + ('x' * 2000)); Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Start-Sleep -Seconds 2
    Verifier (-not (Test-Path "$traces/coupe.txt")) 'Une commande trop longue n''est pas lancée coupée'
    Appuyer $echap; Appuyer $echap

    Valider 'rdp 127.0.0.1'
    $bureau = { @(Get-CimInstance Win32_Process -Filter "Name='mstsc.exe'" | Where-Object CommandLine -like '*/v:127.0.0.1*') }
    Verifier (Attendre { (& $bureau).Count -ge 1 }) 'rdp ouvre le Bureau à distance vers la machine tapée'
    Get-Process mstsc -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    # Comme une installation qui ajoute un outil au PATH. Le lanceur tourne déjà : sans relecture, le terminal ne la verrait pas.
    [Environment]::SetEnvironmentVariable('BOE_ESSAI', 'neuve', 'User')
    Set-Clipboard "> Set-Content '$traces/variable.txt' `"`$env:BOE_ESSAI`"; exit"; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Verifier (Attendre { (Compter 'environnement relues') -eq 1 } 3) 'Une variable d''environnement modifiée est relue'
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { (Test-Path "$traces/variable.txt") -and (Get-Content "$traces/variable.txt" -Raw).Trim() -eq 'neuve' }) 'Un terminal ouvert ensuite la reçoit'
    [Environment]::SetEnvironmentVariable('BOE_ESSAI', $null, 'User')
    # Remet ce texte en tête de l'historique : le contrôle « rien n'a été écouté pendant le jeu » le cherche plus bas.
    Set-Clipboard 'deuxieme'; Start-Sleep -Milliseconds 300

    Valider 'argu'
    Verifier (Attendre { Test-Path "$traces/args.txt" }) 'Un scénario donne des arguments à une appli'
    Verifier (Attendre { (Compter 'Ouverture refusée') -eq 1 } 5) 'Un argument qui nomme un jeu est refusé'

    # AltGr relâche son Ctrl avant son Alt. Le lanceur ne doit pas croire Ctrl encore enfoncé.
    OuvrirScene | Out-Null
    Saisir 'zyglon'
    foreach ($geste in @(@(0x11, 0), @($alt, 0), @(0x11, 2), @($alt, 2))) { [Natif]::keybd_event($geste[0], 0, $geste[1], [UIntPtr]::Zero); Start-Sleep -Milliseconds 30 }
    Appuyer $entree
    Verifier (Attendre { (Compter 'Action terminée : zyglonote') -eq 1 }) "Après AltGr, Entrée ouvre le fichier et pas son dossier"
    Verifier (FermerBlocNotes 'zyglonote') 'Le fichier est bien affiché'

    # Un dossier parcouru au clavier : le début d'un nom, Tab pour y entrer, puis Entrée sur un fichier.
    New-Item -ItemType Directory -Force "$traces/Dossier un/Dossier deux" | Out-Null
    Set-Content "$traces/Dossier un/Dossier deux/parcouru.txt" 'essai' -Encoding utf8
    Set-Clipboard "$traces\dossier u".Replace('/', '\'); Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer 0x09
    Saisir 'dossier'
    Start-Sleep -Milliseconds 300
    Photographier 'ecran-dossier'
    Appuyer 0x09
    Saisir 'parc'
    Appuyer $entree
    Verifier (FermerBlocNotes 'parcouru') 'Tab entre dans un dossier, Entrée ouvre un fichier trouvé dedans'
    Verifier ((Compter 'Dossier un') -eq 0) 'Son emplacement n''est pas dans le journal'

    # Un fichier arrivé après la dernière lecture : « recents » relit la liste, puis se complète tout seul.
    Set-Content (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'zyglotardif.txt') 'essai' -Encoding utf8
    Start-Sleep -Seconds 16
    $lectures = Compter 'Fichiers personnels lus'
    OuvrirScene | Out-Null
    Saisir 'recents zyglotard'
    Verifier (Attendre { (Compter 'Fichiers personnels lus') -gt $lectures } 20) '« recents » relit les fichiers'
    Start-Sleep -Milliseconds 300
    Appuyer $entree
    Verifier (Attendre { (Compter 'Action terminée : zyglotardif') -eq 1 }) 'Le fichier qui vient d''arriver s''ouvre depuis « recents »'
    Verifier (FermerBlocNotes 'zyglotardif') 'Le bon fichier est affiché'

    Valider 'journal'
    Verifier (FermerBlocNotes 'journal') 'Taper « journal » ouvre le journal du lanceur'

    $dossierOuvert = { [Natif]::FindWindow('CabinetWClass', [NullString]::Value) -ne [IntPtr]::Zero }
    OuvrirScene | Out-Null
    Saisir 'zyglon'
    Appuyer 0x11, $entree
    Verifier (Attendre $dossierOuvert) 'Ctrl + Entrée montre un fichier dans son dossier'
    Start-Sleep -Seconds 1
    Valider 'dossiers'
    Attendre { -not (& $dossierOuvert) } | Out-Null

    # Un emplacement collé avec ses guillemets, comme le donne « Copier en tant que chemin ».
    $ouverts = Compter 'Emplacement ouvert'
    Set-Clipboard "`"$env:RUNNER_TEMP`""; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre $dossierOuvert) 'Un chemin collé ouvre son dossier'
    Verifier ((Attendre { (Compter 'Emplacement ouvert') -eq $ouverts + 1 } 5) -and (Compter $env:RUNNER_TEMP) -eq 0) 'Son nom n''est pas dans le journal'
    # Le dernier texte copié avant le jeu : le contrôle « rien n'a été écouté pendant le jeu » le cherche plus bas.
    Set-Clipboard 'deuxieme'; Start-Sleep -Milliseconds 300
    Start-Sleep -Seconds 1
    Valider 'dossiers'
    Verifier (Attendre { -not (& $dossierOuvert) }) 'Fermer l''explorateur ferme le dossier'
    Start-Sleep -Seconds 1
    Verifier ([Natif]::IsWindowVisible([Natif]::FindWindow('Shell_TrayWnd', [NullString]::Value))) 'La barre des tâches reste là'
    Verifier ([Natif]::FindWindow('#32770', 'Shut Down Windows') -eq [IntPtr]::Zero) 'Windows ne propose pas de s''éteindre'

    Valider 'risque'
    Verifier (Attendre { [Natif]::FindWindow('#32770', 'Black Orbital Explorer') -ne [IntPtr]::Zero }) 'Un script demande confirmation'
    Photographier 'ecran-confirmation'
    Appuyer $entree
    Verifier (Attendre { (Compter 'Script refusé') -eq 1 }) 'Entrée répond non par défaut'
    Verifier (-not (Test-Path "$traces/risque.txt")) 'Le script refusé n''a pas tourné'

    Valider 'eteindre'
    Verifier (Attendre { [Natif]::FindWindow('#32770', 'Black Orbital Explorer') -ne [IntPtr]::Zero }) 'Éteindre demande confirmation'
    Appuyer $entree
    Verifier (Attendre { (Compter 'Éteindre : refusé') -eq 1 }) 'Entrée refuse par défaut d''éteindre'

    Set-Content (Join-Path $dossier 'reglages.json') '{ "recherche": "https://localhost/{0}" }' -Encoding utf8
    OuvrirScene | Out-Null; Appuyer $echap
    Valider 'qzxmotsecret'
    Verifier (Attendre { (Compter 'Page web ouverte') -eq 1 }) 'Une saisie inconnue ouvre la recherche web'
    Start-Sleep -Seconds 2
    Get-Process msedge, chrome, firefox -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

    [IO.File]::WriteAllBytes((Join-Path $env:USERPROFILE 'Videos/essai-lourd.bin'), [byte[]]::new(300MB))
    Valider 'clean'
    Verifier (Attendre { (Compter 'Dossier personnel mesuré') -eq 1 } 30) 'La planète clean mesure le dossier personnel'
    # Le disque du runner contient des centaines de milliers de petits fichiers : la fin peut prendre plusieurs minutes.
    Verifier (Attendre { (Compter 'Gros programmes pesés') -ge 1 -or (Compter 'Disque mesuré') -eq 1 } 60) 'Elle montre ensuite les applis et les jeux au fur et à mesure'
    Start-Sleep -Milliseconds 600
    Photographier 'ecran-stockage'
    Appuyer $echap; Appuyer $echap
    Verifier (Attendre { (Compter 'Mesure du disque arrêtée') + (Compter 'Disque mesuré') -ge 1 } 5) 'Fermer la scène arrête la mesure'
    Verifier (Test-Path (Join-Path $env:USERPROFILE 'Videos/essai-lourd.bin')) 'Mesurer ne supprime rien'

    Valider 'lance zorgl'
    Verifier (Attendre { (TitreDevant) -eq 'Zorglub ouvert' }) '« lance » suivi du nom d''une appli du menu Démarrer la lance et la met devant'
    Get-Process powershell -ErrorAction SilentlyContinue | Where-Object MainWindowTitle -eq 'Zorglub ouvert' | Stop-Process

    # Remplir une planète sans ouvrir le fichier, puis s'en servir.
    Set-Clipboard 'focus = zorgl'; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { (Compter 'Scénario enregistré : focus') -eq 1 } 5) '« focus = appli » règle la planète'
    Verifier ([Natif]::IsWindowVisible($fenetre)) 'La scène reste ouverte et montre le résultat'
    $liste = Get-Content (Join-Path $dossier 'scenarios.json') -Raw -Encoding utf8 | ConvertFrom-Json
    Verifier (@($liste).Count -eq 5 -and (@($liste)[4].steps[0].target -like '*Zorglub Test.lnk') -and (Test-Path (Join-Path $dossier 'scenarios.json.bak'))) 'Les autres scénarios sont gardés, et l''ancien fichier aussi'
    Appuyer $echap; Appuyer $echap
    Valider 'focus'
    Verifier (Attendre { (TitreDevant) -eq 'Zorglub ouvert' }) 'La planète réglée lance l''appli'
    Get-Process powershell -ErrorAction SilentlyContinue | Where-Object MainWindowTitle -eq 'Zorglub ouvert' | Stop-Process
    Set-Clipboard 'essai = zorgl'; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { [Natif]::FindWindow('#32770', 'Black Orbital Explorer') -ne [IntPtr]::Zero }) 'Remplacer des étapes demande confirmation'
    Appuyer $entree
    Verifier (Attendre { (Compter 'Essai : gardé tel quel') -eq 1 }) 'Entrée garde les étapes par défaut'
    Set-Clipboard 'clos = "Ticket clos. Bonne journee"'; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Appuyer $entree
    Verifier (Attendre { (Compter 'Scénario enregistré : clos') -eq 1 } 5) 'Un texte entre guillemets devient un texte tout prêt'
    Appuyer $echap; Appuyer $echap
    Valider 'clos'
    Verifier (Attendre { (Get-Clipboard -Raw) -eq 'Ticket clos. Bonne journee' } 3) "Son raccourci le copie : $(Get-Clipboard -Raw)"

    # Un vrai projet .NET avec une faute : la planète « build » le compile et montre l'erreur, sans terminal.
    $projet = Join-Path $env:RUNNER_TEMP 'projet essai'
    New-Item -ItemType Directory -Force $projet | Out-Null
    Set-Content (Join-Path $projet 'essai.csproj') '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>' -Encoding utf8
    Set-Content (Join-Path $projet 'Zyglofaute.cs') "int essai = 1;`nSystem.Console.WriteLine(oups);" -Encoding utf8
    Set-Clipboard "build = $projet"; Start-Sleep -Milliseconds 300
    OuvrirScene | Out-Null
    Appuyer 0x11, 0x56
    Start-Sleep -Milliseconds 600
    Photographier 'ecran-associer-build'
    Appuyer $entree
    Verifier (Attendre { (Compter 'Scénario enregistré : build') -eq 1 } 5) '« build = dossier » règle le projet à compiler'
    Appuyer $echap; Appuyer $echap
    Valider 'build'
    Verifier ([Natif]::IsWindowVisible($fenetre)) 'La scène reste ouverte pendant la compilation'
    Appuyer $echap; Appuyer $echap
    Verifier (Attendre { (Compter 'code 1, 1 erreur(s)') -eq 1 } 90) 'La compilation continue scène fermée, et trouve la faute'
    Verifier (Attendre { (Compter 'Avis de compilation affiché') -eq 1 } 5) 'Un avis de Windows dit que c''est fini'
    Valider 'build'
    Start-Sleep -Milliseconds 300
    Appuyer 0x28
    Start-Sleep -Milliseconds 600
    Photographier 'ecran-build'
    Verifier ((Compter 'Compilation finie') -eq 1) 'Revenir dans la planète montre le résultat sans recompiler'
    Appuyer $entree
    Verifier (Attendre { (Compter 'Action terminée : Fichier en erreur') -eq 1 }) 'Entrée sur l''erreur ouvre le fichier'
    FermerBlocNotes 'Zyglofaute' | Out-Null
    Set-Content (Join-Path $projet 'Zyglofaute.cs') 'System.Console.WriteLine("ok");' -Encoding utf8
    Valider 'build'
    Appuyer $entree
    Verifier (Attendre { (Compter 'code 0, 0 erreur(s)') -eq 1 } 90) 'Une fois la faute corrigée, la compilation réussit'
    Appuyer $echap; Appuyer $echap
    Verifier ((Compter 'projet essai') -eq 0) 'Le chemin du projet n''est pas dans le journal'

    # Fichier tenu par une autre application au moment d'ouvrir : les planètes en place doivent rester.
    $scenarios = Join-Path $dossier 'scenarios.json'
    $verrou = [IO.File]::Open($scenarios, 'Open', 'ReadWrite', 'None')
    try {
        [IO.File]::SetLastWriteTimeUtc($scenarios, [DateTime]::UtcNow.AddMinutes(1))
        Set-Clipboard 'avant'; Start-Sleep -Milliseconds 300
        Valider 'clos'
        Verifier (Attendre { (Get-Clipboard -Raw) -eq 'Ticket clos. Bonne journee' } 3) 'Fichier de scénarios verrouillé : les planètes réglées restent'
        Verifier ((Compter 'Scénarios inaccessibles') -ge 1) 'Le journal dit que le fichier était verrouillé'
    }
    finally { $verrou.Dispose() }
    $verrouille = Compter 'Scénarios inaccessibles'
    Valider 'clos'
    Verifier ((Compter 'Scénarios inaccessibles') -eq $verrouille) 'Le fichier libéré est relu à l''ouverture suivante'
    Set-Clipboard 'deuxieme'; Start-Sleep -Milliseconds 300

    Valider 'val'
    Verifier (Attendre { Test-Path "$traces/riot.txt" }) 'Valorant passe par le raccourci officiel du menu Démarrer'

    Verifier ($null -eq (DemarrageWindows)) 'Le démarrage avec Windows est désactivé d''origine'
    [Natif]::PostMessage($fenetre, 0x111, [IntPtr]2, [IntPtr]::Zero) | Out-Null
    Verifier (Attendre { (DemarrageWindows) -like '*BlackOrbital.exe" --discret' } 3) 'Le menu active le démarrage avec Windows'

    # Comme une désactivation dans l'onglet « Démarrage » du Gestionnaire des tâches.
    $choix = 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Explorer/StartupApproved/Run'
    if (-not (Test-Path $choix)) { New-Item $choix -Force | Out-Null }
    $nom = 'Black Orbital Explorer'
    Set-ItemProperty $choix $nom ([byte[]](3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)) -Type Binary
    [Natif]::PostMessage($fenetre, 0x111, [IntPtr]2, [IntPtr]::Zero) | Out-Null
    Verifier ((Attendre { (Get-Item $choix).Property -notcontains $nom } 3) -and (DemarrageWindows) -like '*BlackOrbital.exe" --discret') 'Désactivé dans le Gestionnaire des tâches, le démarrage se réactive depuis le menu'
    [Natif]::PostMessage($fenetre, 0x111, [IntPtr]2, [IntPtr]::Zero) | Out-Null
    Verifier (Attendre { $null -eq (DemarrageWindows) } 3) 'Le menu le désactive'
    Verifier (Test-Path (Join-Path $env:LOCALAPPDATA 'Black Orbital Explorer/usage.json')) 'L''usage est enregistré'

    $barre = [Natif]::FindWindow('Shell_TrayWnd', [NullString]::Value)
    Stop-Process -Name explorer -Force
    $revenue = { $b = [Natif]::FindWindow('Shell_TrayWnd', [NullString]::Value); $b -ne [IntPtr]::Zero -and $b -ne $barre }
    # Windows relance l'explorateur tout seul, sauf sur certaines machines de CI.
    if (-not (Attendre $revenue 10)) { Start-Process explorer.exe; Attendre $revenue 20 | Out-Null }
    Verifier (Attendre { (Compter 'icône et écoute remises') -ge 1 } 20) 'L''explorateur relancé, l''icône et l''écoute des fenêtres sont remises'
    Start-Sleep -Seconds 2

    Valider 'risque'
    Attendre { [Natif]::FindWindow('#32770', 'Black Orbital Explorer') -ne [IntPtr]::Zero } | Out-Null
    $question = [Natif]::FindWindow('#32770', 'Black Orbital Explorer')
    Verifier (OuvrirScene) 'La scène est ouverte quand le jeu démarre'
    $jeu = OuvrirFenetre $faux 'Faux jeu'
    Verifier (Attendre { (Compter 'Jeu détecté') -eq 1 }) 'Le jeu met le lanceur en veille'
    Verifier (-not [Natif]::IsWindowVisible($fenetre)) 'La scène ouverte se ferme'
    Verifier (Attendre { RaccourciLibre } 3) 'Alt + Espace est rendu pendant le jeu'
    $ouvertures = Compter 'Ouverture '
    Set-Clipboard 'pendant-le-jeu'
    Appuyer $alt, $espace
    Start-Sleep -Seconds 1
    Verifier ((Compter 'Ouverture ') -eq $ouvertures) 'Alt + Espace n''ouvre rien pendant le jeu'
    Appuyer $echap
    # Répond « Oui » sans clavier ni souris, par un message au bouton de la question.
    [Natif]::PostMessage($question, 0x111, [IntPtr]6, [IntPtr]::Zero) | Out-Null
    Verifier (Attendre { (Compter 'Script annulé') -eq 1 }) 'Un script accepté pendant un jeu ne part pas'
    Verifier (-not (Test-Path "$traces/risque.txt")) 'Le script annulé n''a rien fait'

    $jeu.Kill(); $jeu.WaitForExit()
    $autre = OuvrirFenetre $powershell 'Autre fenêtre'
    Verifier (Attendre { (Compter 'réveil') -eq 1 }) 'Le lanceur se réveille après le jeu'
    Verifier (Attendre { -not (RaccourciLibre) } 3) 'Le lanceur reprend Alt + Espace'
    # Cette fenêtre prend le focus en s'ouvrant, ce qui fermerait la scène.
    Attendre { (TitreDevant) -eq 'Autre fenêtre' } | Out-Null
    Valider 'clip'
    Appuyer $entree
    $entendu = Attendre { (Get-Clipboard -Raw) -eq 'deuxieme' } 3
    Verifier $entendu "Rien n'a été écouté pendant le jeu : le dernier texte gardé est « $(Get-Clipboard -Raw) »"

    # Réglages modifiés pendant que le lanceur tourne. Une fenêtre qui s'ouvre suffit pour qu'il les relise.
    function Regler([string] $json) {
        Start-Sleep -Milliseconds 50
        Set-Content (Join-Path $dossier 'reglages.json') $json -Encoding utf8
        if ($script:passage -and -not $script:passage.HasExited) { $script:passage.Kill() }
        $script:passage = OuvrirFenetre $powershell 'Passage'
        Attendre { (TitreDevant) -eq 'Passage' } | Out-Null
        Start-Sleep -Milliseconds 300
    }
    $ctrl = 0x11; $f9 = 0x78
    Regler '{ "raccourci": "Ctrl+Alt+F9", "jeux": ["Cobaye"] }'
    Verifier (Attendre { RaccourciLibre } 3) 'Changer de raccourci rend l''ancien sans relancer'
    $ouvertures = Compter 'Ouverture '
    Appuyer $ctrl, $alt, $f9
    Verifier (Attendre { (Compter 'Ouverture ') -eq $ouvertures + 1 } 5) 'Le nouveau raccourci ouvre la scène'
    Appuyer $echap
    Regler '{ cassé'
    Verifier (Attendre { (Compter 'Réglages illisibles') -eq 1 } 3) 'Un fichier abîmé est signalé'
    $cobaye = OuvrirFenetre $cobayeExe 'Cobaye'
    Verifier (Attendre { (Compter 'Jeu détecté') -eq 2 }) 'Un jeu ajouté met le lanceur en veille, même après une faute dans le fichier'
    $cobaye.Kill(); $cobaye.WaitForExit()
    Verifier (Attendre { (Compter 'réveil') -eq 2 }) 'Le lanceur se réveille ensuite'
    Regler '{ "raccourci": "Alt+Espace" }'
    Verifier (Attendre { -not (RaccourciLibre) } 3) 'Alt + Espace revient'

    $cachee = [Natif]::FindWindow([NullString]::Value, 'Autre fenêtre')
    [Natif]::ShowWindowAsync($cachee, 6) | Out-Null
    Attendre { [Natif]::IsIconic($cachee) } 3 | Out-Null
    Valider 'autre fen'
    Verifier (Attendre { (TitreDevant) -eq 'Autre fenêtre' } 5) 'Une fenêtre réduite se retrouve par son titre'
    Verifier ((Compter 'Fenêtre affichée') -eq 1 -and (Compter 'Autre fen') -eq 0) 'Son titre n''est pas dans le journal'

    [Natif]::PostMessage($fenetre, 0x8001, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Verifier ($app.WaitForExit(5000)) 'Le lanceur s''arrête proprement'
    Verifier (RaccourciLibre) 'Alt + Espace est libre après l''arrêt'

    # Comme au démarrage de Windows : rien ne s'affiche, mais tout est prêt.
    $ouvertures = Compter 'Ouverture '
    $app = Start-Process $Executable -ArgumentList '--discret' -PassThru
    Verifier (Attendre { (Compter 'répétition en') -eq 1 }) 'Lancé avec Windows, le lanceur se prépare'
    $fenetre = [Natif]::FindWindow('BlackOrbitalExplorer', [NullString]::Value)
    Verifier ((Compter 'Ouverture ') -eq $ouvertures -and -not [Natif]::IsWindowVisible($fenetre)) 'Il ne montre rien'
    Verifier (OuvrirScene) 'Le premier Alt + Espace ouvre la scène'
    Appuyer $echap
    [Natif]::PostMessage($fenetre, 0x8001, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Verifier ($app.WaitForExit(5000)) 'Il s''arrête proprement'

    # Comme PowerToys Run, qui prend aussi Alt + Espace.
    Verifier ([Natif]::RegisterHotKey([IntPtr]::Zero, 98, 1, 0x20)) 'Une autre application prend Alt + Espace'
    $ouvertures = Compter 'Ouverture '
    $app = Start-Process $Executable -PassThru
    Verifier (Attendre { (Compter 'En attendant : Ctrl + Alt + Espace') -eq 1 -and (Compter 'Ouverture ') -eq $ouvertures + 1 }) 'Le lanceur démarre avec un raccourci de secours'
    $fenetre = [Natif]::FindWindow('BlackOrbitalExplorer', [NullString]::Value)
    Start-Sleep -Milliseconds 500
    Photographier 'ecran-secours'
    Appuyer $echap
    Start-Sleep -Milliseconds 300
    Appuyer $ctrl, $alt, $espace
    Verifier (Attendre { (Compter 'Ouverture ') -eq $ouvertures + 2 } 5) 'Le raccourci de secours ouvre la scène'
    Appuyer $echap
    [Natif]::UnregisterHotKey([IntPtr]::Zero, 98) | Out-Null
    [Natif]::PostMessage($fenetre, 0x8001, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Verifier ($app.WaitForExit(5000)) 'Il s''arrête aussi'
}
finally {
    foreach ($p in $app, $jeu, $autre, $cobaye, $script:passage) { if ($p -and -not $p.HasExited) { $p.Kill() } }
    if (Test-Path $journal) {
        Copy-Item $journal (Join-Path $Sortie 'journal.txt')
        Write-Host '--- journal ---'
        Get-Content $journal -Encoding utf8
        Verifier ((Compter 'mot-de-passe') + (Compter 'premier') + (Compter 'qzxmot') -eq 0) 'Le journal ne contient ni texte copié ni recherche'
        Verifier (-not (Select-String -Path (Join-Path $env:LOCALAPPDATA 'Black Orbital Explorer/usage.json') -Pattern 'qzxmot' -Quiet)) 'Le compteur d''usage non plus'
    }
}
exit [int]($script:echecs -gt 0)
