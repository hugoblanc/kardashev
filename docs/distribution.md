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
| `Kardashev-macos.zip` | `Kardashev.app` universelle (Apple Silicon et Intel), signée Developer ID et notarisée ; c'est le lien « Télécharger pour Mac » de la page. |
| `Kardashev-macos-arm64.zip` | La même application réduite au processeur Apple Silicon, signée et notarisée elle aussi (environ 82 Mo au lieu de 147) : la mise à jour automatique des Mac Apple Silicon. |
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
- Chaque version installée est octet pour octet l'archive publiée, signée et notarisée par la CI : pas de re-signature, et un changement de moteur (nouvelle version de Godot ou de .NET) passe comme une mise à jour ordinaire.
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
3. `sign-mac` (macOS 15, `main` seulement, environnement `release`) : les trois archives Mac signées Developer ID, notarisées et agrafées par `tools/sign-mac.sh`, puis l'application signée lancée une fois (`--print-version`) ; il publie l'artefact `release-signed` (archives Mac signées, archive Windows inchangée, `identity.json`).
4. `publish` (Ubuntu), seulement si les trois autres passent : `latest.json` calculé sur les archives de `release-signed` (les sha256 sont donc ceux des archives signées), sa signature, puis la release, créée en brouillon et publiée une fois tous les fichiers envoyés.

- Permissions : `contents: read` partout, `contents: write` seulement pour `publish`.
- Actions épinglées par SHA (`checkout`, `setup-dotnet`, `cache`, `upload-artifact`, `download-artifact`), aucune action tierce : la signature Mac n'utilise que les outils d'Apple (`security`, `codesign`, `notarytool`, `stapler`).
- Secrets : le `GITHUB_TOKEN` du workflow, `RELEASE_SIGNING_KEY` et ceux de la signature Mac (ci-dessous), tous dans l'environnement `release` et lus chacun par la seule étape qui s'en sert, écrits dans `$RUNNER_TEMP` en `0600` et effacés.
  Le workflow vérifie la signature de `latest.json` avec la clé publique du dépôt avant de publier.
- Pas de déclenchement sur les pull requests : le secret n'est jamais exposé à du code venu d'ailleurs.
- Une publication à la fois : un push pendant une publication attend, et seul le plus récent en attente est gardé.
- Seul `main` est publié, par un job lié à l'environnement GitHub `release`.

En local : `tools/export-release.sh` (arbre propre et `game/update-public-key.pem` requis ; `ALLOW_DIRTY=1` pour un essai) écrit les mêmes archives dans `game/export/release/`, signées ad hoc ; `tools/sign-mac.sh` les signe et les notarise ensuite comme la CI (section suivante).

### Signature et notarisation Mac

Sans signature Apple, Gatekeeper tue une application venue d'Internet au premier lancement, et le joueur doit passer par le Terminal (`docs/jouer-en-reseau.md`).
Les archives Mac de chaque release sont donc signées avec un certificat « Developer ID Application » et notarisées par Apple, avec le ticket agrafé dans l'application : Gatekeeper l'accepte même hors ligne.
Windows reste non signé (un certificat de signature Windows est un service payant) : SmartScreen avertit au premier lancement.

`tools/sign-mac.sh ARCHIVE.zip...` (ou des `Kardashev.app`), pour chaque application :

1. Signe chaque binaire Mach-O de l'application (bibliothèques et `createdump` de .NET dans `Contents/Resources/data_Game_macos_*`), les plus profonds d'abord, puis l'application avec ses droits, tous en runtime renforcé et horodatés.
2. Vérifie : `codesign --verify --deep --strict`, autorité Developer ID, runtime renforcé, horodatage.
3. Envoie l'application à `xcrun notarytool submit --wait` avec la clé API (toutes les archives en parallèle, quelques minutes) ; en cas de refus, affiche le journal d'Apple.
4. Agrafe le ticket (`xcrun stapler staple`) et refait l'archive à sa place (`ditto -c -k --norsrc --noextattr --keepParent`, comme `tools/export-mac.sh` : signature et ticket sont des fichiers de l'application, et les fichiers `._` qu'un outil de décompression créerait sinon casseraient le sceau).
5. Redézippe l'archive et vérifie ce que verra le joueur : signature, ticket (`stapler validate`) et `spctl -a -vv -t exec`, qui doit dire `source=Notarized Developer ID`.

`--sign-only` signe et vérifie sans notariser (`spctl` dit alors `Unnotarized Developer ID`).

Les droits (`tools/sign-mac.entitlements`) se limitent à ceux du compilateur à la volée de .NET : `allow-jit` et `allow-unsigned-executable-memory`.
Godot pose aussi `disable-library-validation` et `allow-dyld-environment-variables` sur ses exports .NET ; on ne les met pas : toutes les bibliothèques de .NET sont signées par la même équipe que l'application, et sans eux aucun autre programme ne peut injecter de code dans le jeu notarisé.
Conséquence : `tools/godot.sh` refuse de lancer l'application signée avec une fenêtre (il ne peut pas y charger `tools/nofocus`) ; les contrôles d'un agent sur l'application signée se font `--headless`.
Pas de bac à sable (sandbox) : il n'est exigé que sur l'App Store.

En local, avec l'identité du trousseau d'Hugo (la clé API passe par un fichier, jamais par la ligne de commande) :

```sh
KEY=$(mktemp)   # créé en 0600
security find-generic-password -s 'Kardashev App Store Connect API key' -w | base64 -D > "$KEY"
APPLE_API_KEY_PATH="$KEY" APPLE_API_KEY_ID=5WB5UV5TLW APPLE_API_ISSUER=<émetteur, dans le commentaire de l'élément du trousseau> \
  tools/sign-mac.sh game/export/release/Kardashev-macos*.zip
rm -f "$KEY"
```

Mesuré le 12/12/2026 : les trois archives signées, notarisées (acceptées toutes les trois) et agrafées en 5 minutes.

Dans la CI, le job `sign-mac` :

- crée un trousseau dans `$RUNNER_TEMP` avec un mot de passe aléatoire jamais écrit ailleurs, y importe le `.p12` et l'intermédiaire Apple « Developer ID Certification Authority G2 » (téléchargé chez Apple, sha256 fixé dans le workflow), et autorise `codesign` à s'en servir sans dialogue (`security set-key-partition-list`) ;
- écrit la clé API dans `$RUNNER_TEMP/AuthKey.p8` (`0600`) le temps de l'étape de signature, et retire son contenu de l'environnement avant de lancer quoi que ce soit ;
- efface le trousseau et les fichiers temporaires dans une étape `if: always()`, même en échec, avant de lancer l'application signée.

Secrets de l'environnement `release` (Settings > Environments > `release`, branche `main` seulement) :

| Secret | Contenu |
| --- | --- |
| `MACOS_CERT_P12` | Le `.p12` du certificat « Developer ID Application: Hugo Blanc (3V5QFA3LEY) » et de sa clé privée, en base64. Certificat dédié à la CI, clé RSA 2048, `.p12` chiffré en PBE-SHA1-3DES (un format que `security import` accepte). |
| `MACOS_CERT_PASSWORD` | Le mot de passe de ce `.p12`. |
| `APPLE_API_KEY` | Le contenu du fichier `.p8` de la clé API App Store Connect (rôle Developer), lignes `BEGIN` et `END` comprises. |
| `APPLE_API_KEY_ID` | `5WB5UV5TLW`. |
| `APPLE_API_ISSUER` | L'identifiant d'émetteur de l'équipe (App Store Connect > Utilisateurs et accès > Intégrations > Clés de l'API d'équipe). |

La clé `.p8` est aussi rangée dans le trousseau d'Hugo (élément « Kardashev App Store Connect API key », en base64, identifiant de clé et d'émetteur en commentaire).
La notarisation exige que le compte développeur ait accepté le dernier contrat d'Apple : sinon `notarytool` répond « HTTP 403 A required agreement is missing or has expired », et le job échoue sans rien publier (developer.apple.com > Account : accepter le contrat ; la prise en compte peut prendre quelques heures).

#### Renouveler le certificat

Il existe deux certificats « Developer ID Application: Hugo Blanc (3V5QFA3LEY) », à ne pas confondre (surtout pour révoquer) :

- celui de la CI (portail Apple, id `PHZDXA6M3N`), dont la seule copie est le secret `MACOS_CERT_P12` : il expire le 11 janvier 2028 ; le job `sign-mac` écrit sa date d'expiration dans chaque journal et avertit à moins de 60 jours ;
- celui du trousseau Système du Mac d'Hugo, pour signer en local : il expire le 8 février 2031 (`security find-certificate -c "Developer ID Application: Hugo Blanc" -p | openssl x509 -noout -enddate`).

Les applications déjà signées et notarisées restent valides après son expiration : leur signature est horodatée.
Quelques semaines avant :

1. Sur le Mac d'Hugo : Trousseaux > Assistant de certification > Demander un certificat à une autorité de certificat (enregistré sur disque), clé RSA 2048.
2. developer.apple.com > Certificates > « + » > Developer ID Application (G2 Sub-CA), envoyer la demande, télécharger le `.cer` et l'ouvrir : il rejoint sa clé dans le trousseau.
3. Exporter certificat et clé en `.p12` dans un format que `security import` lit : depuis Trousseaux (Exporter, format `.p12`), ou avec OpenSSL 3 en `-certpbe PBE-SHA1-3DES -keypbe PBE-SHA1-3DES -macalg sha1` (le chiffrement AES par défaut d'OpenSSL 3 est refusé).
4. `base64 -i developer-id.p12 | gh secret set MACOS_CERT_P12 --env release`, puis `gh secret set MACOS_CERT_PASSWORD --env release` (le mot de passe est demandé, jamais tapé dans la ligne).
5. Effacer le `.p12` du disque, lancer le workflow à la main (« Run workflow » sur `main`) et vérifier le job `sign-mac`.

Si Apple change d'intermédiaire, remplacer son URL et son sha256 dans l'étape « Trousseau temporaire » du workflow.

#### Révoquer

- Certificat volé ou `.p12` fuité : developer.apple.com > Certificates > le certificat (celui de la CI : id `PHZDXA6M3N`) > Revoke, puis en refaire un (ci-dessus).
  Attention : révoquer un Developer ID peut aussi faire refuser par Gatekeeper les applications déjà signées avec lui ; republier aussitôt une version signée avec le nouveau certificat (les jeux installés se mettent à jour seuls, les autres joueurs retéléchargent depuis la page).
- Clé API fuitée : App Store Connect > Utilisateurs et accès > Intégrations > la clé > Révoquer, en créer une (rôle Developer), puis `gh secret set APPLE_API_KEY --env release < AuthKey_XXXX.p8` et `gh secret set APPLE_API_KEY_ID --env release`, et mettre à jour l'élément du trousseau.
  Une clé API ne sert qu'à notariser : elle ne permet pas de signer.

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

- Mac : l'application est signée et notarisée ; macOS demande seulement de confirmer l'ouverture d'une application téléchargée.
  Les mises à jour suivantes ne repassent pas par Gatekeeper.
  Seule une application exportée en local par `tools/export-mac.sh` (signée ad hoc) demande encore le contournement de `docs/jouer-en-reseau.md`.
- Windows : décompresser tout le zip (pas seulement l'exe), puis SmartScreen affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même ».

## Risque connu : Mac ARM contre Windows x86

Aucune partie réseau entre un Mac Apple Silicon et un PC Windows x86 n'a encore été jouée.
La simulation est en virgule fixe et un test interdit les constructions non déterministes, mais c'est la première vraie partie qui le confirmera.
Si elle se désynchronise, le rapport (`user://reseau/desync-*`) donne la version, le système et le processeur des deux côtés, et l'état des deux machines.
