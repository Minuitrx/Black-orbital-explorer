# Lanceur Black Orbital : brief pour Claude Code

Tu es mon dev senior et mentor. Réponds toujours en français, style direct. Livre du code complet et fonctionnel, jamais d'extraits partiels.

## 1. Ta première réponse

Avant de coder :

1. Lis ce brief et ouvre le prototype `docs/prototype/Fusion.dc.html` (shader GLSL et logique d'interaction inclus).
2. Regarde l'état du dépôt.
3. Donne-moi un plan court pour la V1, avec les risques techniques.
4. Attends mon « go ».

## 2. Le projet

Un lanceur Windows personnel, utilisé tous les jours. `Alt + Espace` ouvre la scène, je tape quelques lettres, `Entrée` lance, la scène disparaît.

- Échéance de la V1 : **3 janvier 2027**.
- Nom de travail : Black Orbital Explorer, dans une seule constante.

## 3. Ce qui a été décidé, et pourquoi

| Sujet | Décision |
|---|---|
| Idée de départ | J'ai écarté l'auditeur Active Directory, le mini SOC et l'analyseur de phishing : je veux un outil du quotidien |
| Direction artistique | 3 pistes testées : Horizon, Orbite, Impact. J'ai gardé un **mélange d'Horizon et d'Orbite** |
| Écran | OLED LG 27GX790A-B, 480 Hz : noir pur `#000000`, couleurs vives |
| Ego / ARX IA | En pause. Prévoir la place pour une IA locale plus tard, ne rien brancher maintenant |
| Stockage | Mon SSD est presque plein : compile dans GitHub Actions, je ne télécharge que l'exécutable |
| Matériel | Je n'ai que mon téléphone sous la main pour l'instant. La cible est ma tour : Ryzen 7 9700X, RX 6800, Windows |

## 4. Direction artistique : une seule scène continue

**Orbite (rien n'est tapé).** Chaque commande est une planète sur un anneau. La planète choisie vient devant. Une planète grossit quand je l'utilise souvent.

**Plongée.** Dès que je tape, ou que j'entre dans une planète, elle grossit jusqu'à devenir l'horizon. La transition est continue : même planète, même couleur, aucune coupure.

**Horizon (recherche ou contenu).** Le texte tapé est au-dessus de l'arc, les résultats sont dans le noir de la planète. Les autres commandes deviennent des lunes posées sur l'arc. La lumière suit le texte.

**Échap** revient en orbite, puis ferme.

Règles :

- Fond `#000000` exact : le halo doit retomber à zéro, sans voile gris.
- Une commande égale une couleur vive. Aucune autre décoration.
- Titres en Krona One, le reste en Hanken Grotesk.
- Animations environ 150 ms de constante de temps, amorties. Respecte le réglage Windows qui désactive les animations.
- Rien ne s'anime au repos : la scène se fige, donc aucun rendu inutile.
- Chaque planète a sa propre surface, en plus de sa couleur : courants, lave, continents, braise, tempêtes, bandes gazeuses, glace. Le prototype n'en avait qu'une.
- Dans les listes, blanc et gris seulement : les lettres tapées et la ligne choisie sont blanches, le reste est gris. Seuls le bouton et les traits de taille prennent la couleur de la planète.

| Clé | Nom | Couleur | Seconde couleur |
|---|---|---|---|
| `meta` | METACRAFT | `#19FF8C` | `#0077B3` |
| `val` | Valorant | `#FF3355` | `#B0007D` |
| `dev` | Mode dev | `#3D9BFF` | `#4A22E0` |
| `build` | Compiler | `#FF8A1F` | `#D01545` |
| `clip` | Presse-papiers | `#B47AFF` | `#C015A8` |
| `clean` | Libérer de l'espace | `#FFE224` | `#E06000` |
| `focus` | Mode focus | `#1FF0FF` | `#0A55E0` |

Aperçu interactif : https://claude.ai/artifact/Fg9z3jJHCuobuz3gdWVGA6

## 5. Pile technique

**C# / .NET 10 en Native AOT, fenêtre Win32, rendu Direct3D 11 avec DirectComposition, texte en DirectWrite.** Pas de framework XAML.

- L'interface est une scène shader avec un champ texte et des listes : un framework complet pèse sans rien apporter.
- WPF est écarté : ses effets s'arrêtent au Pixel Shader 3.0, trop limité pour cette scène, et il ne prend pas officiellement en charge Native AOT.
- WinUI 3 est le plan B si la saisie de texte ou l'accessibilité coûtent trop cher.
- C++ est écarté : gain faible, développement plus long, et je maîtrise déjà le C#.

Native AOT interdit de charger des DLL C# à chaud. Les modules sont donc compilés dans l'application, et mes scénarios personnels sont des fichiers JSON qui peuvent appeler PowerShell.

## 6. Architecture

```text
src/
  Launcher.Core/      logique pure, sans Windows : recherche, calcul, scénarios, modules
  Launcher.Windows/   raccourci global, presse-papiers, processus, index des applis
  Launcher.App/       fenêtre, rendu Direct3D, shaders HLSL, saisie
tests/
  Launcher.Core.Tests/
config/
  scenarios.example.json
.github/workflows/build.yml
```

`Launcher.Core` doit se compiler et se tester sous Linux, donc directement dans ta session cloud. Le reste se compile sur un runner `windows-latest`, qui publie l'exécutable en artefact.

## 7. V1

- [x] Raccourci global configurable, `Alt + Espace` par défaut
- [x] Icône près de l'horloge, démarrage avec Windows en option
- [x] Recherche floue des applis du menu Démarrer, triée par usage
- [x] Calculs sans `eval`
- [x] Historique du presse-papiers, en mémoire seulement. Ignore ce que les gestionnaires de mots de passe marquent comme exclu
- [x] Scénarios JSON : ouvrir, fermer, lancer un script
- [x] Scène Orbite, plongée, Horizon

Ajoutés ensuite : recherche de fichiers, passage à une fenêtre ouverte, module stockage, actions de Windows, recherche web, outils réseau, mots de passe, commandes dans un terminal, codes d'erreur Windows, outils de texte, consoles d'administration, aide intégrée, planètes réglables depuis la saisie, volume, fermeture d'une appli, couleurs, mesures, notes, fiche du PC, événements et SID Windows, IPv6, cron, recherche directe sur un site, textes tout prêts, QR code, fichiers récents, heures et jours ouvrés, TVA, installation par winget, phrases simples, RAID, durées de copie, comptes et dates Active Directory, dossiers parcourus au clavier, compilation d'un projet avec ses erreurs dans la planète, glossaire du métier, commandes PowerShell, Linux et Cisco du métier, codes d'écran bleu, rappel des saisies.

Plus tard : GitHub, IA locale, voix.

## 8. Objectifs de performance, à mesurer

Mon PC est déjà optimisé, avec un overclock GPU et un undervolt CPU. Le lanceur ne doit rien dégrader.

- Fermé : 0 % de CPU, 0 % de GPU, aucune minuterie active, ressources graphiques libérées
- Fermé : moins de 40 Mo de mémoire privée
- Ouverture : moins de 50 ms entre le raccourci et la première image
- Tu ne m'annonces un chiffre que si tu l'as mesuré

## 9. Sécurité et Vanguard

Règles non négociables, parce que je joue à Valorant :

- Lancer le jeu par son raccourci Riot officiel, rien d'autre
- `RegisterHotKey` uniquement, **jamais** de hook clavier bas niveau
- Aucune lecture de mémoire, aucune injection, aucun pilote, aucun overlay au-dessus d'un jeu
- Aucune touche ni aucun clic simulé pendant qu'un jeu tourne
- Dès qu'un jeu de la liste démarre, le lanceur libère son raccourci et se met en veille
- Ne jamais tenter de contourner ou de masquer quoi que ce soit à Vanguard

Autres règles : droits utilisateur par défaut, confirmation avant toute suppression, corbeille plutôt que suppression définitive, aucun secret dans le dépôt.

## 10. Méthode

- Code source sur **GitHub, dépôt privé**. Pas de développement dans Google Drive : la synchronisation peut corrompre le dossier `.git`.
- `main` compile toujours. Une branche par fonctionnalité, une PR par branche.
- Worktrees Git si tu mènes plusieurs chantiers en parallèle, un par branche.
- Commits en français, courts. README propre avec captures.
- Crée un `CLAUDE.md` qui reprend les règles des sections 4, 5, 8, 9 et 10.

## 11. Ordre de travail

- [x] Structure, CI, `CLAUDE.md`
- [x] `Launcher.Core` avec ses tests (PR 1, 61 tests, verts sous Linux et Windows)
- [x] `Launcher.App` : fenêtre, raccourci global, première image noire, mesures. La CI publie l'exécutable Native AOT en artefact
- [x] Portage du shader GLSL du prototype en HLSL, branché sur `LauncherSession`
- [x] Veille en jeu, avancée dans `Launcher.App` : aucun exécutable ne doit exister sans elle
- [x] `Launcher.Windows` : applis du menu Démarrer, scénarios, presse-papiers, icône près de l'horloge
- [ ] Mesures finales sur la tour, README avec captures, première version

`LauncherSession` porte déjà l'état de la scène (fermé, orbite, horizon). L'interface le lit et dessine, elle ne redéfinit pas ces règles.
