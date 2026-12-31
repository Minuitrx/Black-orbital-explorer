# Essai sur la tour

Une vingtaine de minutes, dans cet ordre. Garde cette page ouverte sur ton téléphone.

La CI a déjà joué les étapes marquées « déjà vu en CI », mais sans carte graphique, sur un seul petit écran, en anglais et avec un faux Valorant. Tout le reste est neuf.

## 1. Mesurer, sans aucun jeu ouvert

- [ ] Télécharge l'artefact **BlackOrbital** de la dernière compilation verte de `main`, puis décompresse-le dans un dossier à toi, comme `C:\Outils`.
- [ ] Au lancement, Windows peut prévenir que l'éditeur est inconnu : l'exécutable n'est pas signé.
- [ ] Dans un terminal ouvert dans ce dossier :

```powershell
.\BlackOrbital.exe --controle rapport
```

La scène s'anime toute seule pendant une à deux minutes. Ne touche à rien : changer de fenêtre la ferme.

- [ ] Garde `rapport\rapport.txt`. À regarder : `RÉSULTAT : CONFORME`, la carte graphique (`RX 6800`), l'ouverture (objectif : moins de 50 ms) et la mémoire fermée (objectif : moins de 40 Mo).

## 2. L'écran

- [ ] Lance `BlackOrbital.exe`. Le fond est vraiment noir : dans une pièce sombre, les pixels de l'OLED sont éteints hors des planètes.
- [ ] `F3`, puis deux fois une flèche, en laissant la scène se poser entre les deux : la dernière animation affichée doit approcher de 480 images/s.
- [ ] La taille des textes te va à ta distance habituelle, en 2560 x 1440.
- [ ] Fais défiler les planètes. Rien ne saccade et aucun texte ne se chevauche.
- [ ] Si tu as deux écrans : la scène s'ouvre sur celui de la fenêtre active.

## 3. L'usage

- [ ] `Alt + Espace` ouvre et ferme (déjà vu en CI).
- [ ] Si `Alt + Espace` ouvre autre chose, comme PowerToys : le lanceur l'écrit en bas de l'écran et répond à `Ctrl + Alt + Espace`.
- [ ] Tape le nom d'une appli à toi, puis d'une appli du Microsoft Store. Les deux se lancent.
- [ ] `Ctrl + Maj + Entrée` sur une appli : Windows demande l'autorisation d'administrateur.
- [ ] `lock`, `wifi` et `gpedit` font ce qu'ils disent. `gpedit` n'apparaît pas sur Windows Famille.
- [ ] `rdp` suivi d'une de tes machines ouvre le Bureau à distance. `ping 1.1.1.1` ouvre un terminal.
- [ ] Dans l'explorateur, clic droit sur un dossier, **Copier en tant que chemin**, puis `Ctrl + V` dans le lanceur : il l'ouvre.
- [ ] Copie un mot de passe depuis ton gestionnaire, puis tape `clip` : il ne doit pas y être.
- [ ] `clean` : la mesure se remplit peu à peu, sans ralentir le PC.
- [ ] `volume 30` puis `muet` : le son suit. `muet` une seconde fois le rétablit.
- [ ] `pc` : la carte graphique et son pilote sont les bons.
- [ ] `note essai`, puis `notes` : la ligne est dans le fichier.
- [ ] `#19c8ff` : l'horizon devient bleu.
- [ ] Écris comme tu parles : `mets le son à 20`, `c'est quoi mon ip`, `lance spotify stp`. Note les phrases qu'il ne comprend pas.
- [ ] Tape `C:\` puis descends dans tes dossiers avec `Tab`. La liste suit sans attendre.
- [ ] Télécharge un fichier, puis tape `recents` : il est en tête après un instant.
- [ ] `installe vlc` ouvre un terminal avec winget (jamais lancé pour de vrai en CI).
- [ ] `mode sombre`, `captures` et `corbeille` ouvrent la bonne page ou le bon dossier.
- [ ] Copie un lien, puis tape `qr` : ton téléphone le lit à l'écran.
- [ ] `C:\` puis `Tab` jusqu'à un de tes projets. Écris `build = ` devant : la planète Build le compile. `Entrée` sur une erreur ouvre le fichier.
- [ ] Lance une longue compilation et ferme la scène : Windows t'avertit à la fin. Clique sur l'avis, il ouvre le résultat.
- [ ] `Ctrl + ↑` dans la scène vide : ta dernière saisie revient.
- [ ] `débloquer un compte ad`, `c'est quoi un vlan`, `ecran bleu 0x7e` : relis ces réponses avec ton œil de TSSR, et note ce qui est faux.
- [ ] `erreur 5` : le message est en français.
- [ ] Clic droit sur l'icône, **Démarrer avec Windows**, puis redémarre. Rien ne s'affiche, et `Alt + Espace` marche.

## 4. Valorant, en dernier

À faire en partie personnalisée, pas en classé. Le lanceur ne touche jamais au jeu, mais je n'ai pas pu l'essayer avec le vrai Vanguard.

- [ ] Ouvre la scène, tape `val`, `Entrée` : Valorant se lance par son raccourci Riot.
- [ ] L'icône dit « En veille : un jeu tourne » dès que la fenêtre du jeu est là.
- [ ] En jeu, `Alt + Espace` n'ouvre rien.
- [ ] Quitte le jeu, puis change de fenêtre : `Alt + Espace` remarche.
- [ ] Au moindre message de Vanguard, clic droit sur l'icône, **Quitter**, et envoie-moi le message exact.

## 5. Ce que tu m'envoies

- `rapport\rapport.txt`
- Le journal : tape `journal` dans le lanceur. Il ne contient ni ce que tu tapes ni ce que tu copies, mais il cite les applis, fichiers et scénarios lancés : relis-le avant de l'envoyer.
- Une phrase par case ratée.
- Metacraft et Build sont encore vides. Remplis-les toi-même : `meta = ` puis le nom de l'appli, ou un dossier ou un fichier collé. `meta + ` en ajoute un autre. Pour Build, `build = ` suivi du dossier d'un projet le compile dans la planète.
