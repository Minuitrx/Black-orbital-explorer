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
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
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

$alt = 0x12; $espace = 0x20; $echap = 0x1B
$powershell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
$faux = Join-Path $env:RUNNER_TEMP 'VALORANT.exe'
Copy-Item $powershell $faux -Force
$app = $jeu = $autre = $null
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

    Appuyer $alt, $espace
    Verifier (Attendre { (Compter 'Ouverture ') -eq 3 }) 'La scène est ouverte quand le jeu démarre'
    $jeu = OuvrirFenetre $faux 'Faux jeu'
    Verifier (Attendre { (Compter 'Jeu détecté') -eq 1 }) 'Le jeu met le lanceur en veille'
    Verifier (-not [Natif]::IsWindowVisible($fenetre)) 'La scène ouverte se ferme'
    Verifier (Attendre { RaccourciLibre } 3) 'Alt + Espace est rendu pendant le jeu'
    Appuyer $alt, $espace
    Start-Sleep -Seconds 1
    Verifier ((Compter 'Ouverture ') -eq 3) 'Alt + Espace n''ouvre rien pendant le jeu'
    Appuyer $echap

    $jeu.Kill(); $jeu.WaitForExit()
    $autre = OuvrirFenetre $powershell 'Autre fenêtre'
    Verifier (Attendre { (Compter 'réveil') -eq 1 }) 'Le lanceur se réveille après le jeu'
    Verifier (-not (RaccourciLibre)) 'Le lanceur reprend Alt + Espace'

    [Natif]::PostMessage($fenetre, 0x8001, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Verifier ($app.WaitForExit(5000)) 'Le lanceur s''arrête proprement'
    Verifier (RaccourciLibre) 'Alt + Espace est libre après l''arrêt'
}
finally {
    foreach ($p in $app, $jeu, $autre) { if ($p -and -not $p.HasExited) { $p.Kill() } }
    if (Test-Path $journal) {
        Copy-Item $journal (Join-Path $Sortie 'journal.txt')
        Write-Host '--- journal ---'
        Get-Content $journal -Encoding utf8
    }
}
exit [int]($script:echecs -gt 0)
