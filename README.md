# Black Orbital Explorer

Lanceur Windows personnel. `Alt + Espace` ouvre la scène, quelques lettres suffisent, `Entrée` lance.

**État : toutes les fonctions de la V1 sont écrites et testées en CI. Reste l'essai sur un vrai PC de jeu.**

![La scène en orbite](docs/captures/orbite.jpg)

| Plongée | Presse-papiers |
|---|---|
| ![Plongée vers une planète](docs/captures/plongee.jpg) | ![Historique du presse-papiers](docs/captures/presse-papiers.jpg) |

| Sous-réseau | Ce qui remplit le disque |
|---|---|
| ![Réponse à une adresse IP avec son masque](docs/captures/reseau.jpg) | ![Plus gros fichiers et dossiers](docs/captures/stockage.jpg) |

- [Brief complet](docs/BRIEF.md)
- [Fiche d'essai sur un vrai PC](docs/ESSAI.md)
- [Prototype de la scène](docs/prototype/Fusion.dc.html)

## Télécharger

Un seul fichier, `BlackOrbital.exe`, rien à installer.

- **Version publiée** : page **Releases**, avec son empreinte SHA-256. Pour la vérifier : `(Get-FileHash .\BlackOrbital.exe).Hash`.
- **Dernière compilation** : onglet **Actions**, dernière compilation verte de `main`, artefact **BlackOrbital**.

La version et le commit d'origine sont dans le menu de l'icône et dans le journal. Pour publier une version, pousse un tag `v` suivi du numéro, comme `v1.0.0` : la CI compile, teste, puis publie seulement si tout est vert. Le texte de la page vient de `docs/versions/v1.0.0.md`, ou de la liste des changements si ce fichier manque.
L'exécutable n'est pas signé : Windows peut afficher un avertissement au premier lancement.

## Touches

| Touche | Effet |
|---|---|
| `Alt + Espace` | Ouvre ou ferme la scène |
| Lettres | Cherche ou calcule |
| Flèches ou molette | Change de planète ou de résultat |
| `←` `→` pendant la saisie | Déplace le curseur, d'un mot ou d'un dossier avec `Ctrl`. `Début`, `Fin` et `Suppr` marchent aussi |
| `Page ↑` `Page ↓` | Avance d'un écran dans une longue liste |
| `Ctrl + ↑` `Ctrl + ↓` | Rappelle les saisies précédentes. Elles restent en mémoire vive et disparaissent quand le lanceur quitte |
| `Ctrl + V` | Colle dans la saisie, première ligne seulement |
| `Tab` | Plonge dans la planète choisie, ou entre dans le dossier choisi |
| `Entrée` | Lance, ou copie le résultat d'un calcul ou un texte de l'historique |
| `Ctrl + Entrée` | Sur un fichier ou un chemin : le montre dans son dossier |
| `Ctrl + Maj + Entrée` | Sur une appli : la lance en administrateur, avec la demande de Windows |
| `Ctrl + 1` à `Ctrl + 7` | Valide directement cette ligne. Les numéros apparaissent tant que `Ctrl` est enfoncé |
| `Ctrl + C` | Copie le chemin, l'adresse ou le texte de la ligne choisie |
| `Échap` | Revient en orbite, puis ferme |
| `F3` | Affiche les mesures |

Si une autre application tient déjà `Alt + Espace`, comme PowerToys Run, le lanceur prend `Ctrl + Alt + Espace` en attendant et l'écrit en bas de l'écran.

L'icône près de l'horloge ouvre la scène d'un clic. Relancer `BlackOrbital.exe` l'ouvre aussi. Un clic droit donne les fichiers à modifier, le démarrage avec Windows (désactivé d'origine) et `Quitter`.

## Ce qu'on peut taper

- **Une appli** du menu Démarrer ou du Microsoft Store. Les plus utilisées remontent. `lance spotify` ou `ouvre la calculatrice` marchent comme le nom seul.
- **`?`** : l'aide, rangée en six thèmes. `Entrée` ouvre un thème, puis essaie l'exemple choisi. `? raid` cherche un mot, `? tout` montre tous les exemples.
- **Une phrase simple**, comme `mets le son à 30`, `quelle heure est-il à Tokyo ?`, `combien font 12*8`, `c'est quoi l'erreur 0x80070005`, `traduis bonjour en anglais` ou `lofi sur youtube`. Ce sont des tournures écrites dans le lanceur : aucune IA, rien n'est envoyé. Une phrase qu'il ne connaît pas reste une recherche.
- **Une fenêtre déjà ouverte**, par son titre : `Entrée` y passe, même si elle est réduite. Les titres ne sont ni gardés ni écrits.
- **`recents`** : tes derniers fichiers modifiés ou téléchargés. `recents pdf` les filtre par nom, dossier ou type. La liste défile, jusqu'aux 200 derniers.
- **`eventvwr`**, **`ncpa`**, **`mode sombre`**, **`corbeille`** : un outil, un réglage ou un dossier de Windows se trouve aussi par son nom courant.
- **`installe vlc`** : lance `winget install vlc` dans un terminal, ou cherche le nom exact.
- **`ferme spotify`** : demande à ses fenêtres de se fermer, comme un clic sur la croix. Cherche dans les titres et les noms d'applis, jamais dans un jeu.
- **`volume 30`**, **`volume +10`** ou **`muet`** : le volume général de Windows.
- **Un fichier ou un dossier** de Bureau, Documents, Téléchargements, Images, Vidéos ou Musique, dès trois lettres. Seuls les noms sont lus, et gardés en mémoire. Un fichier que tu ouvres d'ici est noté dans le compteur d'usage, sur ton PC seulement, pour remonter la fois suivante. `"fichiers": false` dans les réglages le coupe.
- **Un chemin**, comme `C:\Users\` ou `~\Documents\` : ce que contient le dossier, filtré au fil des lettres. `Tab` entre dans le dossier choisi, `Ctrl + Retour arrière` remonte. Un partage réseau s'ouvre mais ne se liste pas : chaque lettre interrogerait le serveur.
- **Un calcul**, comme `45*1,2`, `20% de 150`, `150+20%`, `2^10`, `racine(144)`, `17 mod 5` ou `2*pi`. Connaît aussi `log`, `ln`, `abs` et `arrondi`. Rouvre la scène et tape `*2` ou `+20%` : le calcul repart du dernier résultat.
- **Une adresse IP avec son masque**, comme `192.168.1.10/26` : réseau, masque, plage, diffusion et masque inversé, chacun copiable.
- **`/26`**, **`255.255.255.192`** ou **`50 machines`** : le masque, sa taille et son inverse. `192.168.1.1` ouvre la page de la box ou du switch.
- **`raid 5 4x4 to`** : la place utile et les pannes supportées. **`10 go à 100 mbps`** : la durée d'une copie.
- **`uac 66050`** et **`lastlogon 133485408000000000`** : un compte et une date Active Directory en clair. **`robocopy 3`** : son code de sortie.
- **`osi`**, **`rj45`** et **`fsmo`** : trois aide-mémoire.
- **Un réseau à découper**, comme `192.168.1.0/24 en /26` : chaque sous-réseau avec sa plage.
- **Une adresse IPv6**, seule ou avec son préfixe, comme `2001:db8::1/64` : réseau, écritures courte et complète, nom PTR et type.
- **Une adresse MAC**, comme `00:1a:2b:3c:4d:5e` ou `mac 001a2b3c4d5e` : réécrite pour Windows, Linux et Cisco.
- **`event 4625`** : ce que veut dire un événement Windows, et la commande PowerShell qui le cherche. **`event verrouillé`** retrouve le numéro.
- **`S-1-5-32-544`** ou **`sid administrateurs`** : les identifiants de sécurité connus, dans les deux sens.
- **`cron 0 3 * * 1`** : une planification Linux en français, avec ses cinq prochaines exécutions.
- **`port 3389`** ou **`port ldap`** : les ports connus, dans les deux sens.
- **`chmod 754`** ou **`chmod rwxr-xr--`** : des droits Linux, dans les deux sens.
- **`erreur 5`**, **`erreur 0x80070005`** ou **`http 503`** : le code en clair, avec le message de Windows. Connaît aussi les échecs d'ouverture de session (événement 4625), Windows Update, DISM et les plantages. Un code complet comme `0xC000006A` marche sans le mot `erreur`.
- **`dans 45 jours`**, **`il y a 2 mois`** ou **`date 3/1/2027`** : la date, l'écart et le numéro de semaine.
- **`ip`** : adresse, passerelle, DNS et MAC de ce PC, sans rien envoyer sur le réseau.
- **`mdp`** ou **`mdp 20`** : un mot de passe aléatoire. Ni l'historique de Windows ni celui du lanceur ne le gardent.
- **`base64 texte`**, **`sha256 texte`**, **`url texte`**, **`uuid`** ou **`epoch 1735689600`** : les petits outils qu'on cherche d'habitude sur un site web. Ici, le texte ne quitte pas le PC. `base64` décode aussi, y compris une commande `powershell -EncodedCommand`.
- **Une taille ou une base** : `500 go en to`, `1 to`, `100 mbit en mo`, `0xff`, `255 hex`.
- **Une mesure** : `27 pouces en cm`, `350 f en c`, `100 km/h en mph`, ou `10 km` seul pour les unités courantes.
- **`ecran 2560x1440 27 pouces 480 hz`** : finesse, format, taille réelle, durée d'une image. **`pile ou face`**, **`dé`** ou **`nombre entre 1 et 100`** : un tirage au sort.
- **`différence entre tcp et udp`** ou **`gpo vs intune`** : les deux définitions l'une sous l'autre.
- **`gpu`**, **`ram`** ou **`cpu`** : la fiche du PC, cette ligne en tête.
- **`débloquer un compte ad`**, **`commande partage`**, **`qui utilise le port 443`** : 89 commandes du métier, PowerShell, Linux (`services linux`) et Cisco (`créer un vlan cisco`). `Entrée` copie la commande, sans la lancer. Les mots en capitales sont à remplacer.
- **`ecran bleu 0x7e`** : ce que dit le code, et où chercher d'abord. **`ecran bleu`** les liste tous.
- **`192.168.1.10/26 en binaire`** : bit par bit. **`ports ad`** : ce qu'un poste ouvre vers son contrôleur de domaine.
- **`heure tokyo`** : l'heure dans une grande ville, et l'écart avec ici.
- **Une couleur**, comme `#ff8a1f`, `rgb(255, 138, 31)` ou `hsl 29 100 56` : l'horizon prend cette couleur, et `Entrée` la copie sous l'écriture choisie.
- **`note rappeler Paul`** : une ligne datée dans `Documents\Notes rapides.txt`. **`notes`** ouvre ce fichier.
- **`pc`** : version de Windows, processeur, carte graphique et pilote, mémoire, disque, BIOS… La dernière ligne copie tout, pour un ticket.
- **Un site** : `yt lofi`, `gh black orbital`, `wiki trou noir`, `maps lyon`, `trad good morning`, `learn robocopy` ou `so regex`. `reglages` permet d'en ajouter ou d'en retirer.
- **Un texte tout prêt** : `sign = "Cordialement, le support"`, puis `sign` le copie. `sign = clip` prend le dernier texte copié, même sur plusieurs lignes. `sign + "…"` ajoute une ligne.
- **`texte`** : le dernier texte copié en JSON lisible, majuscules, minuscules, sans accents, sur une ligne, trié ou sans doublon.
- **`qr https://…`** : un QR code à l'écran, à viser avec ton téléphone. `qr` seul prend le dernier texte copié. `qr wifi NomDuRéseau motdepasse` partage un Wi-Fi. Tout est dessiné ici, rien n'est envoyé.
- **`hash C:\iso\windows.iso`** : l'empreinte SHA-256 d'un fichier, dans un terminal.
- **`vlan`** ou **`c'est quoi le dhcp`** : une centaine de mots du métier (réseau, Active Directory, stockage, sécurité, support) avec une définition courte, écrite dans le lanceur. Rien n'est cherché en ligne, et `Entrée` la copie. Une appli ou un réglage du même nom passe avant.
- **`8h45 à 12h30 et 13h30 à 17h`** ou **`14h30 + 2h15`** : des heures comptées, en minutes et en heures décimales.
- **`3/1/2027`**, **`3 janvier`**, **`lundi prochain`** ou **`âge 12/05/2004`** : une date en clair, le nombre de jours, la semaine.
- **`jours avant noel`**, **`du 4/1/2027 au 29/1/2027`**, **`semaine 12`**, **`feries`** : des jours comptés, avec les jours ouvrés de France.
- **`100 ht`**, **`120 ttc`**, **`moyenne 12 15 18`**, **`ascii é`** : les petits calculs du travail.
- **`ipconfig /all`**, **`gpresult /r`**, **`Get-Service`** : un outil de Windows reconnu à son nom part dans un terminal, sans taper `>`.
- **`>` et une commande**, comme `> ipconfig /all` : lancée dans PowerShell, avec tes droits habituels, ou en administrateur avec `Ctrl + Maj + Entrée`. La commande n'est écrite nulle part par le lanceur.
- **Un emplacement**, comme `C:\Windows\Temp`, `\\srv01\partage`, `%appdata%`, `~\Downloads` ou `shell:startup` : comme la fenêtre Exécuter de Windows. Les guillemets de « Copier en tant que chemin » sont acceptés. Rien n'est cherché sur le réseau avant `Entrée`.
- **Une machine** : `rdp srv01` ouvre le Bureau à distance. `ssh root@10.0.0.5`, `ping srv01`, `tracert`, `nslookup` et `tnc srv01 3389` (test d'un port) s'ouvrent dans un terminal.
- **Une action de Windows** : `lock`, `veille`, `hibernation`, `reboot`, `bios` (redémarre dans le BIOS), `off`, `capture`, `son`, `wifi`, `maj`, `services`, `regedit`, `gpedit`, `taskschd`, `certmgr`, `resmon`… Seuls les outils présents sur ton Windows apparaissent. Éteindre, redémarrer et se déconnecter demandent confirmation.
- **Une adresse ou une recherche web**, toujours en dernière ligne. Rien ne part avant `Entrée`, et la saisie n'est écrite nulle part.
- **`clip`** : les 30 derniers textes copiés, gardés en mémoire vive seulement. Les copies marquées confidentielles par un gestionnaire de mots de passe sont ignorées. Le texte choisi revient dans le presse-papiers, puis `Ctrl + V` le colle. `clip facture` cherche dans ces textes.
- **`val`** : Valorant, uniquement par son raccourci officiel Riot.
- **`clean`** : l'espace libre, la corbeille, tes plus gros fichiers et tes dossiers les plus lourds. `Entrée` montre le fichier dans l'explorateur ou vide la corbeille, avec la confirmation de Windows. Le lanceur ne supprime aucun fichier lui-même. La mesure couvre ton dossier utilisateur, les applis et les jeux du même disque, sauf les dossiers de Riot et de Windows. Pour une appli ou un jeu, `Entrée` ouvre la désinstallation de Windows. Tout s'arrête dès que la scène se ferme.
- **Un scénario**, par sa clé ou son nom.
- **`meta = spotify`** : ce qu'une planète ouvre. Marche avec une appli, un fichier, un dossier ou un site. `meta = C:\` parcourt tes dossiers, et `Tab` entre dedans. `meta + code` ajoute une étape. Une clé nouvelle, comme `compta = budget.xlsx`, crée ta propre commande. Remplacer des étapes demande confirmation, et l'ancien fichier reste à côté sous le nom `scenarios.json.bak`.
- **`build = C:\Projets\MonProjet`**, puis **`build`** : compile le projet sans ouvrir de terminal, et montre les erreurs dans la planète, les plus graves en tête. `Entrée` sur une erreur ouvre le fichier à la bonne ligne avec VS Code, ou dans le Bloc-notes. `Ctrl + C` la copie. Tu peux fermer la scène : un avis de Windows te prévient, et le résultat attend dans la planète.
- **`scenarios`**, **`reglages`** ou **`journal`** : les fichiers du lanceur, dans le Bloc-notes. **`version`** ouvre la page où télécharger la dernière.

## Scénarios

Pour ouvrir une ou plusieurs choses, `meta = …` puis `meta + …` suffisent. Le fichier sert pour le reste : fermer une appli, lancer un script, donner des arguments, changer un nom ou une couleur.

Fichier `%APPDATA%\Black Orbital Explorer\scenarios.json`, relu à l'ouverture de la scène. Exemple complet :

```json
[
  {
    "key": "build",
    "name": "Build",
    "description": "Ferme Discord, ouvre le terminal et compile",
    "color": "#FF8A1F",
    "glow": "#C21A4A",
    "steps": [
      { "action": "close", "process": "Discord" },
      { "action": "open", "target": "wt" },
      { "action": "script", "path": "build.ps1" }
    ]
  }
]
```

- Les clés `meta`, `dev`, `build`, `clean` et `focus` remplissent les planètes. Une autre clé se trouve par la recherche. `val` et `clip` sont réservées.
- `open` accepte une appli, un fichier, un dossier ou une adresse. `"args"` lui donne des arguments : `{ "action": "open", "target": "code", "args": "C:\\Projets\\Metacraft" }`. Un argument qui nomme un jeu est refusé.
- `close` demande à l'appli de se fermer, comme un clic sur la croix. Rien n'est tué. `explorer` ferme les dossiers ouverts, jamais le bureau. Une appli qui se réduit près de l'horloge peut donc rester ouverte.
- `copy` copie un texte : `{ "action": "copy", "text": "Bonjour,\nTon ticket est clos." }`. Plusieurs `copy` font plusieurs lignes.
- `build` compile un projet : `{ "action": "build", "target": "C:\\Projets\\Robot", "command": "pio run" }`. C'est alors la seule étape du scénario. Sans `command`, la commande est devinée d'après les fichiers du dossier : `build.ps1`, .NET, Gradle, Maven, Cargo, npm, PlatformIO, CMake ou Make. Les erreurs de MSBuild, TypeScript, GCC, Clang, Java, Kotlin et Rust sont reconnues. Sinon, les dernières lignes écrites s'affichent.
- `script` lance un fichier PowerShell après confirmation. `"confirm": false` retire la question. Un chemin relatif part du dossier de `scenarios.json`.

## Fichiers

- Réglages (raccourci, autres jeux, moteur de recherche, sites, fichiers) : `%APPDATA%\Black Orbital Explorer\reglages.json`. Un changement est pris en compte sans relancer, dès que tu changes de fenêtre. En cas de faute, les réglages précédents restent actifs.
- Scénarios : `%APPDATA%\Black Orbital Explorer\scenarios.json`
- Compteur d'usage : `%LOCALAPPDATA%\Black Orbital Explorer\usage.json`
- Journal et mesures : `%LOCALAPPDATA%\Black Orbital Explorer\journal.txt`. Ni le texte tapé ni le texte copié n'y sont écrits.

## Mesurer sur sa machine

Ferme d'abord le lanceur et tout jeu, puis lance dans un terminal :

```powershell
.\BlackOrbital.exe --controle rapport
```

La scène s'anime toute seule, puis `rapport\rapport.txt` donne les temps, la mémoire et les vérifications.

## Jeux et Vanguard

Dès qu'un jeu de la liste ouvre une fenêtre, le lanceur ferme la scène, rend `Alt + Espace`, n'écoute plus le presse-papiers et dort. Un scénario en cours s'arrête à l'étape suivante, et aucun scénario ne peut ouvrir ni fermer directement un jeu. Il compare des noms de processus et n'ouvre jamais celui du jeu. Valorant est toujours dans la liste. Un test refuse tout appel Windows interdit par le brief.

## Compiler

SDK .NET 10 et, pour l'exécutable, Windows avec les outils C++ et le SDK Windows.

```powershell
dotnet test tests/Launcher.Core.Tests
dotnet publish src/Launcher.App -c Release -o publication
```

Polices Krona One et Hanken Grotesk sous licence OFL, dans `src/Launcher.App/Fonts`.
