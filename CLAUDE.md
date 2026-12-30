# Règles du projet

Lis `docs/BRIEF.md` en entier avant de coder. Le prototype de la scène est dans `docs/prototype/Fusion.dc.html`.

- Réponds en français, style direct. Livre du code complet, jamais d'extraits partiels.
- Pile : C# / .NET 10 en Native AOT, fenêtre Win32, Direct3D 11 avec DirectComposition, DirectWrite. Pas de XAML.
- `Launcher.Core` se compile et se teste sous Linux. Le reste se compile sur un runner `windows-latest`.
- Fond `#000000` exact. Aucun rendu quand rien ne bouge.
- Valorant : `RegisterHotKey` uniquement, aucun hook clavier bas niveau, aucune injection, aucune lecture mémoire, aucune touche simulée pendant un jeu. Le lanceur se met en veille dès qu'un jeu démarre.
- Confirmation avant toute suppression. Aucun secret dans le dépôt.
- N'annonce un chiffre de performance que si tu l'as mesuré.
- Une branche et une PR par fonctionnalité. `main` compile toujours.
