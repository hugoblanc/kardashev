# Analyser ses parties avec Claude

Après une partie contre l'IA, Claude peut vous dire pourquoi vous avez gagné ou perdu : un tableau minute par minute, deux ou trois causes chiffrées et des conseils pour la suivante.
Il s'appuie sur deux pièces, faites pour être publiées avec chaque version du jeu :

- `kardashev-analyse`, un petit programme (serveur MCP local) qui rejoue exactement vos parties archivées et en tire les chiffres ;
- le skill `kardashev-bilan`, qui apprend à Claude à faire un bon bilan à partir de ces chiffres.

Il faut Claude Code ou Claude Desktop ; claude.ai dans un navigateur ne peut pas lancer un programme sur votre ordinateur.

## Ce que fait le serveur, et ce qu'il ne fait pas

- Il lit les parties solo que le jeu archive dans son dossier `replays`, quand une partie se termine ou quand vous la quittez.
  Il n'analyse que les parties finies (victoire, défaite ou abandon) : il montre tout l'état de l'adversaire, et une partie quittée avant la fin peut encore être reprise depuis une sauvegarde rapide.
- Il ne lit que les fichiers de ce dossier, par leur nom de partie (`partie-2026-12-11_20-32-23`) : aucun chemin donné par Claude ne mène ailleurs.
  Il refuse les liens et les fichiers de plus de 16 Mo.
- Il ne modifie aucun fichier et ne contacte aucun réseau ; il garde ses résultats en mémoire, jamais sur le disque.
  (Comme tout programme .NET, il ouvre seulement un canal de diagnostic local dans le dossier temporaire du système.)
- Il ne rejoue que les parties de sa propre version du jeu : les règles changent d'une version à l'autre, et rejouer une partie avec d'autres règles donnerait de faux chiffres.
  Une partie d'une autre version est refusée avec un message qui le dit.

Ses cinq outils, tous en lecture seule :

| Outil | Ce qu'il donne |
| --- | --- |
| `list_games` | Les parties archivées : date, durée, joueurs, niveaux d'IA, carte, issue. |
| `game_summary` | Le bilan d'une partie : issue, chiffres de chaque joueur, écarts qui expliquent l'issue. |
| `game_timeline` | L'état de chaque joueur minute par minute : ouvriers, armée, bâtiments, stocks, récolte, pertes, âge. |
| `game_events` | Les moments clés : premiers combats, batailles, bâtiments perdus, catastrophes, âges. |
| `compare_players` | Deux joueurs face à face, période par période, et les écarts classés. |

Le premier outil appelé sur une partie la rejoue en entier : de 5 à 20 secondes de calcul pour une partie de 30 minutes à deux selon l'ordinateur et sa charge, davantage pour une longue partie à huit ; les suivants répondent tout de suite.

## Installer

Prenez le serveur de la même version que votre jeu.
Les archives du serveur ne sont publiées sur la page des versions qu'à partir de la version qui les ajoute à la publication ; d'ici là, un développeur les construit depuis le dépôt avec `tools/export-analysis.sh`.
Le jeu se met à jour tout seul, pas le serveur : après une mise à jour du jeu, refaites l'étape 1 (le serveur le dit quand une partie est trop récente pour lui).

### Avec Claude Code

Le plus simple : demandez-le à Claude Code, en lui donnant cette page.
À la main, dans un terminal :

Mac avec puce Apple (remplacer `arm64` par `x86_64` pour un Mac Intel) :

```sh
mkdir -p ~/Kardashev && cd ~/Kardashev
curl -fsSLO https://github.com/hugoblanc/kardashev/releases/latest/download/Kardashev-analyse-macos-arm64.zip
curl -fsSLO https://github.com/hugoblanc/kardashev/releases/latest/download/SHA256SUMS-analyse.txt
shasum -a 256 -c --ignore-missing SHA256SUMS-analyse.txt
unzip -o Kardashev-analyse-macos-arm64.zip
claude mcp add --scope user kardashev -- ~/Kardashev/kardashev-analyse
mkdir -p ~/.claude/skills && cp -R ~/Kardashev/kardashev-bilan ~/.claude/skills/
```

Windows, dans PowerShell :

```powershell
$d = "$env:LOCALAPPDATA\Kardashev\analyse"; New-Item -ItemType Directory -Force $d | Out-Null
Invoke-WebRequest https://github.com/hugoblanc/kardashev/releases/latest/download/Kardashev-analyse-windows.zip -OutFile "$d\analyse.zip"
Expand-Archive -Force "$d\analyse.zip" $d
claude mcp add --scope user kardashev -- "$d\kardashev-analyse.exe"
New-Item -ItemType Directory -Force "$env:USERPROFILE\.claude\skills" | Out-Null
Copy-Item -Recurse -Force "$d\kardashev-bilan" "$env:USERPROFILE\.claude\skills\"
```

- `--scope user` rend le serveur disponible dans tous vos projets.
- Le skill va dans `~/.claude/skills/kardashev-bilan/SKILL.md` ; Claude Code le charge tout seul quand vous parlez d'une partie.
- Téléchargé avec `curl`, le programme ne porte pas la marque de quarantaine de macOS : Gatekeeper ne le bloque pas.
  Téléchargé avec un navigateur, il faut la retirer une fois : `xattr -d com.apple.quarantine ~/Kardashev/kardashev-analyse`.

### Avec Claude Desktop

1. Téléchargez et décompressez l'archive de votre système, comme ci-dessus (dans `~/Kardashev` sur Mac, `%LOCALAPPDATA%\Kardashev\analyse` sous Windows).
2. Dans Claude Desktop : Réglages, Développeur, « Modifier la configuration ».
   Le fichier est `~/Library/Application Support/Claude/claude_desktop_config.json` sur Mac, `%APPDATA%\Claude\claude_desktop_config.json` sous Windows.
   Ajoutez le serveur, avec le chemin complet du programme :

   ```json
   {
     "mcpServers": {
       "kardashev": {
         "command": "/Users/VOTRE_NOM/Kardashev/kardashev-analyse"
       }
     }
   }
   ```

   Sous Windows, les barres obliques inverses sont doublées : `"command": "C:\\Users\\VOTRE_NOM\\AppData\\Local\\Kardashev\\analyse\\kardashev-analyse.exe"`.
3. Quittez complètement Claude Desktop, puis relancez-le.
4. Le skill : Réglages, Capacités, activer « Exécution de code et création de fichiers », puis ajouter le skill en téléversant `kardashev-bilan.zip` (publié avec la version, ou le dossier `kardashev-bilan` de l'archive, compressé).
   Sans le skill, le serveur marche aussi : Claude fait alors un bilan moins guidé.

### Vérifier

Demandez à Claude : « Analyse ma dernière partie de Kardashev. »
Il doit appeler `list_games` puis `game_summary`.
Si Claude ne voit pas le serveur : `claude mcp list` dans un terminal (Claude Code), ou les journaux de Claude Desktop (`~/Library/Logs/Claude` sur Mac, `%APPDATA%\Claude\logs` sous Windows).

## Où sont les parties

Le jeu garde les 10 dernières parties solo dans son dossier `replays`, plus une copie de la dernière, `derniere-partie.kdsave` :

| Système | Dossier |
| --- | --- |
| Mac | `~/Library/Application Support/Godot/app_userdata/Kardashev/replays` |
| Windows | `%APPDATA%\Godot\app_userdata\Kardashev\replays` |
| Linux | `~/.local/share/godot/app_userdata/Kardashev/replays` |

Le serveur le trouve tout seul.
Les parties regardées en spectateur sont dans son sous-dossier `spectateur`, que le serveur ne lit pas tout seul.
Pour en lire un autre (ce sous-dossier, ou des parties envoyées par un ami), ajoutez `--replays DOSSIER` après le programme dans la commande ou la configuration (`"args": ["--replays", "DOSSIER"]` pour Claude Desktop).

Les parties en réseau ne sont pas archivées par le jeu : seules les parties solo s'analysent.

## Pour les développeurs

- Le code : `src/Analysis.Mcp` (le serveur, en C#, avec le SDK MCP officiel `ModelContextProtocol`), ses tests dans `src/Analysis.Mcp.Tests`.
  `GameAnalyzer` rejoue la partie avec `src/Sim` et `src/Net` ; `MatchWatcher` relève l'état chaque seconde et chaque minute ; `Report` écrit les réponses.
- Lancer depuis le dépôt : `dotnet run --project src/Analysis.Mcp -c Release -- --replays DOSSIER` (il attend alors un client MCP sur l'entrée standard).
- Les archives publiées : `tools/export-analysis.sh` (binaires autonomes d'un seul fichier pour Mac Apple Silicon, Mac Intel et Windows, le skill, et leurs sommes SHA-256 dans `SHA256SUMS-analyse.txt`).
- Le skill : `docs/skills/kardashev-bilan/SKILL.md`.
