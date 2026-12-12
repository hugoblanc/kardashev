# Distribution du jeu et mise à jour automatique

Les joueurs téléchargent le jeu une fois depuis la page `https://kardashev.neverblunder.com`, puis le jeu se met à jour tout seul.
Chaque push sur `main` qui touche au jeu publie une nouvelle version dans les GitHub Releases du dépôt public `hugoblanc/kardashev`.

## Version du jeu

- Format : le tag de la release, `vAAAA.MM.JJ-<sha court>` (date du commit en UTC, 7 caractères du commit), par exemple `v2026.12.11-1a3594f`.
- Hors du workflow de release, la version est `<sha court>-dev`, suivie de `+modifs` si l'arbre n'était pas propre au build ; `dev` sans git (image Docker du serveur).
- Injection : `src/Sim/Version.props` en fait la version informative de `Sim.dll`, à partir des variables d'environnement `KardashevVersion`, `KardashevBuild` et `KardashevDate` (MSBuild lit l'environnement, y compris pendant l'export de Godot).
- Elle s'affiche dans le coin du menu principal, à la fin du titre de la fenêtre, dans le rapport de désynchronisation (avec le système et le processeur) et dans la raison d'une partie grisée de la liste en ligne (« version X de l'hôte, vous avez Y »).
- C'est la même chaîne que le salon compare (`SimBuild.Current`) : deux joueurs de versions différentes ne jouent pas ensemble.
- Elle ne change pas l'empreinte du contenu, calculée sur `GameContent`.
- `KardashevBuild` est le nombre de commits de `main` : il croît à chaque version, et c'est lui que la mise à jour compare.

## Ce que publie chaque release

| Fichier | Contenu |
| --- | --- |
| `Kardashev-macos.zip` | `Kardashev.app` universelle (Apple Silicon et Intel), signée ad hoc ; c'est le lien « Télécharger pour Mac » de la page. |
| `Kardashev-macos-arm64.zip` | La même application réduite au processeur Apple Silicon (environ 82 Mo au lieu de 147) : la mise à jour automatique des Mac Apple Silicon. |
| `Kardashev-macos-x86_64.zip` | La même pour les Mac Intel. |
| `Kardashev-windows.zip` | `Kardashev.exe`, `Kardashev.pck` et `data_Game_windows_x86_64/` à la racine (environ 94 Mo). |
| `latest.json` | Le manifeste, ci-dessous. |
| `latest.json.sig` | Sa signature ECDSA P-256 sur SHA-256, en DER puis base64. |

Les noms ne changent jamais : `https://github.com/hugoblanc/kardashev/releases/latest/download/Kardashev-macos.zip` (et `-windows.zip`) mène toujours à la dernière version.
La page lit la version et la date par `https://api.github.com/repos/hugoblanc/kardashev/releases/latest` (`tag_name`, `published_at`).
Le workflow garde les 20 dernières releases et supprime les plus anciennes avec leur tag.

### Format de `latest.json`

```json
{
  "format": 1,
  "build": 452,
  "version": "v2026.12.11-1a3594f",
  "date": "2026-12-11T14:03:00Z",
  "commit": "1a3594f…(40 caractères)",
  "protocol": 7,
  "content": "43c5fb92…(empreinte du contenu, 64 caractères)",
  "simBuild": "v2026.12.11-1a3594f",
  "downloads": {
    "macos":        { "name": "Kardashev-macos.zip",        "url": "https://github.com/hugoblanc/kardashev/releases/download/v2026.12.11-1a3594f/Kardashev-macos.zip", "sha256": "…", "size": 154361536 },
    "macos-arm64":  { "name": "Kardashev-macos-arm64.zip",  "url": "…", "sha256": "…", "size": 85498885 },
    "macos-x86_64": { "name": "Kardashev-macos-x86_64.zip", "url": "…", "sha256": "…", "size": 91168041 },
    "windows":      { "name": "Kardashev-windows.zip",      "url": "…", "sha256": "…", "size": 98327169 }
  }
}
```

- `format` : la disposition du manifeste et des versions installées ; un jeu qui ne la connaît pas renvoie vers la page au lieu d'installer.
- `build` : le seul nombre comparé ; `version` et `date` sont pour l'affichage.
- `protocol`, `content`, `simBuild` : l'identité que la liste en ligne compare, pour savoir qui peut jouer avec qui.
- `downloads` : par plateforme, l'URL dans la release, le sha256 et la taille de l'archive.
  Un Mac prend d'abord l'archive de son processeur, puis l'universelle.

Écrit par `tools/release-manifest.py` à partir des archives et de `identity.json` (`dotnet run --project src/Headless -- --identity`).

## Mise à jour automatique dans le jeu

### Le choix : remplacer le jeu entier, à côté de l'application téléchargée

La piste « ne télécharger que le `.pck` et les assemblies » ne tient pas sur macOS :

- Godot .NET lit toujours ses assemblies dans `data_Game_<plateforme>_<arch>` à côté de l'exécutable, ou dans `Contents/Resources` sur macOS (`modules/mono/godotsharp_dirs.cpp`), sans autre chemin possible.
- Les mettre dans le `.pck` (option `dotnet/embed_build_outputs`, puis `--main-pack`) est refusé pour macOS par l'exporteur de Godot (`ExportPlugin.cs` : `platform != OS.Platforms.MacOS`) ; vérifié : le `.pck` exporté n'en contient aucune.
- Écrire dans l'application elle-même casserait sa signature, échoue quand macOS la lance depuis une copie en lecture seule (App Translocation, application ouverte depuis Téléchargements avec la quarantaine) et dans `/Applications` quand le joueur n'en est pas propriétaire.
- Il faudrait donc assembler une copie de l'application ailleurs, y superposer les fichiers changés et la re-signer : c'est déjà la piste B, avec en plus une re-signature et un calcul des fichiers communs, fragiles.

Le jeu installe donc l'archive entière de la version, telle que la CI l'a produite, dans un dossier à lui, et redémarre dessus :

- macOS : `~/Library/Application Support/Kardashev/versions/<build>/Kardashev.app` ; Windows : `%LOCALAPPDATA%\Kardashev\versions\<build>\Kardashev.exe`.
- L'application que le joueur a téléchargée n'est jamais modifiée ; elle sert de lanceur : à chaque lancement, si une version installée plus récente existe, elle la démarre avec les mêmes arguments et se ferme (`UpdateService.HandOver`).
- Chaque version installée est octet pour octet l'archive publiée : pas de re-signature, et un changement de moteur (nouvelle version de Godot ou de .NET) passe comme une mise à jour ordinaire.
- Les fichiers écrits par le jeu lui-même ne portent pas la quarantaine (vérifié : seul l'attribut `com.apple.provenance`, posé par macOS sur tout fichier écrit par une application) : pas de nouvelle alerte Gatekeeper ; sous Windows, pas de marque « venu d'Internet », donc pas de SmartScreen.
- Une version installée lancée trois fois de suite sans garder son menu affiché cinq secondes est sautée : l'application téléchargée démarre à sa place.
- Le redémarrage sur la nouvelle version n'a lieu que depuis le menu : une mise à jour finie pendant une partie attend le retour au menu.
- Les versions plus anciennes que celle qui tourne sont supprimées au lancement.
- Coût : la mise à jour pèse le jeu entier, environ 82 Mo sur un Mac Apple Silicon et 94 Mo sous Windows.

Le parcours du joueur :

1. Au lancement, le jeu lit `latest.json` et sa signature (en arrière-plan, sans rien afficher en cas d'échec).
2. Si la version est plus récente : bandeau « Mise à jour disponible : version X (82 Mo) », « Mettre à jour » ou « Plus tard », en haut du menu.
3. Le même bandeau est dans la page Multijoueur et la liste des parties en ligne, sans « Plus tard » : les parties en ligne ne réunissent que des joueurs de la même version.
4. « Mettre à jour » : téléchargement avec sa progression (« Annuler » possible), vérification, installation, puis « Version X installée : le jeu redémarre dessus ».
5. Si le manifeste a un `format` inconnu ou pas d'archive pour cette machine : « Ouvrir la page » au lieu de « Mettre à jour ».

### Chaîne de confiance

- Le manifeste vient seulement de `https://github.com/hugoblanc/kardashev/releases/latest/download/latest.json` (adresse fixée dans le jeu, `UpdateTrust`), en HTTPS ; les redirections ne repassent jamais en HTTP.
- Il doit être signé par la clé de release : le jeu embarque la clé publique (`game/update-public-key.pem`, dans le `.pck`) et refuse tout manifeste dont la signature ne vérifie pas.
  Sans cette clé dans le jeu, la mise à jour est coupée.
- Chaque archive doit être sous `https://github.com/hugoblanc/kardashev/releases/download/`, sans `..`, `%` ni paramètre, avec une taille entre 1 octet et 1 Gio.
- Téléchargée à côté, elle n'est gardée que si sa taille et son sha256 sont ceux du manifeste signé.
- Décompressée à part, puis déplacée : refus des chemins hors du dossier, des liens symboliques, de plus de 20 000 fichiers ou 4 Gio ; jamais de bit setuid.
- Une version n'est jamais installée si elle n'est pas strictement plus récente (`build`) : pas de retour en arrière forcé.
- Rien de téléchargé n'est exécuté avant ces vérifications.

### Où c'est coupé

- Builds de développement (sans `KardashevBuild`), lancements automatiques (`--selftest`, captures, `--nettest`...), agents (`tools/godot.sh` pose `KARDASHEV_NO_REPLAY=1`), `KARDASHEV_NO_UPDATE=1` et `--no-update`.
- Le selftest (section `age1`) et `--updatecheck DOSSIER` jouent quand même tout le parcours sur un manifeste local signé par une clé faite pour l'occasion, qui pointe vers une archive locale ; le redémarrage n'est pas lancé, seulement vérifié.
  `--update-archive F.zip` installe une vraie archive exportée.

## Construction automatique

Workflow `.github/workflows/release.yml`, à chaque push sur `main` qui touche `game/`, `src/Sim`, `src/Bots`, `src/Net`, les scripts d'export ou le workflow (et à la main, « Run workflow ») :

1. `test` (Ubuntu) : `dotnet test` de `src/Sim.Tests` et `src/Net.Tests`.
2. `export` (macOS 15) : Godot 4.7.2 .NET et ses modèles d'export, téléchargés depuis `godotengine/godot-builds`, vérifiés par sha512 fixés dans le workflow, mis en cache ; puis `tools/export-release.sh`, qui exporte les quatre archives et vérifie que l'application Mac exportée démarre et dit la bonne version.
3. `publish` (Ubuntu), seulement si les deux autres passent : `latest.json`, sa signature, puis la release, créée en brouillon et publiée une fois tous les fichiers envoyés.

- Permissions : `contents: read` partout, `contents: write` seulement pour `publish`.
- Actions épinglées par SHA (`checkout`, `setup-dotnet`, `cache`, `upload-artifact`, `download-artifact`), aucune action tierce.
- Seuls secrets : le `GITHUB_TOKEN` du workflow et `RELEASE_SIGNING_KEY`, lu par la seule étape qui signe, écrit dans un fichier temporaire en `0600` et effacé.
  Le workflow vérifie la signature avec la clé publique du dépôt avant de publier.
- Pas de déclenchement sur les pull requests : le secret n'est jamais exposé à du code venu d'ailleurs.
- Une publication à la fois : un push pendant une publication attend, et seul le plus récent en attente est gardé.
- Seul `main` est publié, par un job lié à l'environnement GitHub `release`.

En local : `tools/export-release.sh` (arbre propre et `game/update-public-key.pem` requis ; `ALLOW_DIRTY=1` pour un essai) écrit les mêmes archives dans `game/export/release/`.

### Clé de signature (une fois, par Hugo)

Sur son Mac, hors du dépôt :

```sh
openssl ecparam -name prime256v1 -genkey -noout -out ~/kardashev-release-key.pem
openssl ec -in ~/kardashev-release-key.pem -pubout -out game/update-public-key.pem
```

1. Commiter `game/update-public-key.pem` (la clé publique) sur `main`.
2. GitHub, dépôt `hugoblanc/kardashev`, Settings > Secrets and variables > Actions > New repository secret : nom `RELEASE_SIGNING_KEY`, valeur le contenu entier de `~/kardashev-release-key.pem` (lignes `BEGIN` et `END` comprises).
   Ou : `gh secret set RELEASE_SIGNING_KEY < ~/kardashev-release-key.pem`.
3. Ranger la clé privée dans le gestionnaire de mots de passe, puis l'effacer du disque.

État au 12/12/2026 : la clé est rangée dans le trousseau macOS d'Hugo (élément « Kardashev release signing key », PEM en base64 ; relire avec `security find-generic-password -s 'Kardashev release signing key' -w | base64 -D`), le fichier est effacé, et le secret vit dans l'environnement `release`, limité à la branche `main`.
Remettre le secret depuis le trousseau : `security find-generic-password -s 'Kardashev release signing key' -w | base64 -D | gh secret set RELEASE_SIGNING_KEY --env release`.

Durcissement conseillé : Settings > Environments > `release` > Deployment branches : `main` seulement, et y ranger le secret (`gh secret set RELEASE_SIGNING_KEY --env release ...`) au lieu du secret de dépôt ; aucun workflow d'une autre branche ne pourra alors le lire.

Changer de clé : les jeux déjà installés ne font confiance qu'à l'ancienne clé ; leurs joueurs devront retélécharger le jeu depuis la page une fois.

## Premier lancement chez un joueur

- Mac : Gatekeeper bloque une application signée ad hoc venue d'Internet ; la marche à suivre est dans `docs/jouer-en-reseau.md`.
  Les mises à jour suivantes ne repassent pas par Gatekeeper.
- Windows : décompresser tout le zip (pas seulement l'exe), puis SmartScreen affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même ».

## Risque connu : Mac ARM contre Windows x86

Aucune partie réseau entre un Mac Apple Silicon et un PC Windows x86 n'a encore été jouée.
La simulation est en virgule fixe et un test interdit les constructions non déterministes, mais c'est la première vraie partie qui le confirmera.
Si elle se désynchronise, le rapport (`user://reseau/desync-*`) donne la version, le système et le processeur des deux côtés, et l'état des deux machines.
