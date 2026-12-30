# Black Orbital Explorer

Lanceur Windows personnel. `Alt + Espace` ouvre la scène, quelques lettres suffisent, `Entrée` lance.

**État : la scène fonctionne, les lancements restent à écrire.** `Entrée` ferme la scène sans rien lancer pour l'instant.

- [Brief complet](docs/BRIEF.md)
- [Prototype de la scène](docs/prototype/Fusion.dc.html)

## Télécharger

Onglet **Actions**, dernière compilation verte, artefact **BlackOrbital**. Un seul fichier, rien à installer.
L'exécutable n'est pas signé : Windows peut afficher un avertissement au premier lancement.

## Touches

| Touche | Effet |
|---|---|
| `Alt + Espace` | Ouvre ou ferme la scène |
| Lettres | Cherche ou calcule |
| Flèches | Change de planète ou de résultat |
| `Tab` | Plonge dans la planète choisie |
| `Entrée` | Valide |
| `Échap` | Revient en orbite, puis ferme |
| `F3` | Affiche les mesures |

Pour arrêter le lanceur, relance l'exécutable : il propose de le fermer.

## Fichiers

- Réglages (raccourci, autres jeux) : `%APPDATA%\Black Orbital Explorer\reglages.json`
- Journal et mesures : `%LOCALAPPDATA%\Black Orbital Explorer\journal.txt`. Le texte tapé n'y est jamais écrit.

## Mesurer sur sa machine

Ferme d'abord le lanceur et tout jeu, puis lance dans un terminal :

```powershell
.\BlackOrbital.exe --controle rapport
```

La scène s'anime toute seule, puis `rapport\rapport.txt` donne les temps, la mémoire et les vérifications.

## Jeux et Vanguard

Dès qu'un jeu de la liste ouvre une fenêtre, le lanceur ferme la scène, rend `Alt + Espace` et dort. Il compare des noms de processus et n'ouvre jamais celui du jeu. Valorant est toujours dans la liste. Un test refuse tout appel Windows interdit par le brief.

## Compiler

SDK .NET 10 et, pour l'exécutable, Windows avec les outils C++ et le SDK Windows.

```powershell
dotnet test tests/Launcher.Core.Tests
dotnet publish src/Launcher.App -c Release -o publication
```

Polices Krona One et Hanken Grotesk sous licence OFL, dans `src/Launcher.App/Fonts`.
