# Rapport : âge 2, lot 2 - `MaxAge` dans les formats

Lot 2 de `plan-technique-age2.md`, fait le 8 décembre 2026 en parallèle des lots 0 et 1 (plusieurs cartes dans `src/Sim`).
Aucun fichier `Simulation*.cs` existant n'est modifié.

## Ce qui change

- `MatchSetup.MaxAge` (`src/Sim/MatchSetup.cs`) : dernier âge que la partie peut atteindre, 1 par défaut.
  Deux constantes l'encadrent : `FirstAge` (1) et `MaxSupportedAge` (1 aujourd'hui, à monter quand la carte orbitale sera jouable).
  `MatchSetup.Validate()` refuse un âge hors de cet intervalle, donc `Simulation.Create`, le salon réseau, les replays et les sauvegardes refusent tous un âge que cette version ne sait pas jouer.
- Les versions montées, à partir des numéros réels du code (la nuit les avait déjà montées au-delà de ce que cite le plan) :

| Format | Avant | Après | Fichier |
| --- | --- | --- | --- |
| Protocole réseau | 5 | 6 | `src/Net/Protocol/MessageCodec.cs` |
| Replay | 5 | 6 | `src/Net/Replays/Replay.cs` |
| Sauvegarde | 1 | 2 | `src/Net/Replays/SaveGame.cs` |

- `MessageCodec.WriteSetup` écrit `MaxAge` sur un octet juste après `PlanetaryVictory` ; `ReadSetup` le relit puis valide le tout.
- `StateDump` (texte comparé après une désynchronisation) affiche `maxAge` sur sa première ligne.
- `ClientLobby` : un message de départ que le client ne sait pas lire (âge non jouable, réglages abîmés) le fait passer à l'état refusé avec « L'hôte a envoyé une partie invalide. », au lieu de l'ignorer et d'attendre indéfiniment.
- Sauvegardes : `MaxAge` voyage dans les réglages du replay ; `SaveOptions.ToOptions` le rend à `MatchOptions.MaxAge`, et `--teamcheck` vérifie qu'il revient.
- Une ancienne sauvegarde est refusée par son en-tête avec le message français existant : « Format de sauvegarde 1 non pris en charge (attendu : 2). ».
  Une sauvegarde dont l'âge n'est pas jouable donne « Sauvegarde abîmée ou d'un format inconnu. ».

## Menu et ligne de commande

- Écran « Nouvelle partie », colonne Règles : liste « Âge maximal » (`MatchSetupPanel.MaxAgeChoice`).
  L'âge 1 « Contemporain » est seul sélectionnable ; « Planétaire », « Stellaire » et « Galactique » sont listés, grisés, suffixés « (bientôt) », avec une infobulle « Bientôt : cet âge n'est pas encore jouable. ».
  Capture : `captures/menu-age-maximal.png` (liste ouverte, 1600 x 900) ; le panneau tient aussi en 1280 x 720.
  Le choix est retenu dans `user://last_match.cfg` ; un âge non jouable lu dans ce fichier retombe sur 1.
- Client : `--max-age N`.
  Un nombre non jouable est refusé au lancement (`Partie impossible`, retour au menu) ; un texte qui n'est pas un nombre retombe sur l'âge 1 avec un avertissement, comme `--scenario`.
- `src/Headless` : `--max-age N`, lu par toutes les sous-commandes (matchs, `--series`, `--teams`, `--perf`, réseau, `--save-bench`).
  Un âge non jouable arrête l'outil avec le code 2 et « --max-age 2 non pris en charge : seul l'âge 1 est jouable pour l'instant ».

## Point d'accroche laissé au lot 4

- La victoire par le Projet planétaire ne lit pas encore `MaxAge` : `CompletePlanetary` (`src/Sim/Simulation.Planetary.cs`) termine la partie sans condition.
  C'est exact tant que `MaxSupportedAge` vaut 1, puisqu'aucune partie ne peut avoir un autre âge ; le test `Completing_the_planetary_project_wins_the_match` vérifie désormais que la partie est bien d'âge 1.
- Le lot 4 (ouvrir l'orbite) devra, dans `CompletePlanetary`, ne déclarer la victoire que si `Setup.MaxAge == MatchSetup.FirstAge`, sinon ouvrir le théâtre orbital, puis monter `MaxSupportedAge` à 2.
  Je n'ai pas créé de fichier partiel avec une propriété inutilisée : du code mort que personne n'appelle n'aurait rien protégé.
- Le plan prévoit aussi que `Simulation.Create` refuse `MaxAge` supérieur à 1 avec plus de deux joueurs, et qu'un point de départ déclare son âge minimal (`orbite`) : à faire avec le lot 3 ou 4, quand ces cas existent.

## Tests

- `src/Sim.Tests/MaxAgeTests.cs` : âge 1 par défaut ; âges 0, -1, 2 et 255 refusés par `Validate` et par `Simulation.Create`.
- `src/Net.Tests/MaxAgeFormatTests.cs` :
  - aller-retour de `MatchSetup` et du message de départ avec `MaxAge` ;
  - message de départ d'un âge non jouable reçu du réseau : le client passe à l'état refusé, avec la raison ;
  - replay : aller-retour, vérification des empreintes, format 5 refusé, âge non jouable refusé ;
  - sauvegarde : reprise à l'identique (même tick, même empreinte, même âge), format 1 refusé avec le message français exact, âge non jouable refusé.

## Vérifications

- `dotnet build Kardashev.slnx` : 0 avertissement, 0 erreur.
- `dotnet test Kardashev.slnx` : Sim 196 réussis et 1 ignoré (déjà ignoré avant), Net 39 réussis.
- `--selftest` : 127/127 en 1600 x 900 et en 1280 x 720, captures regardées.
- `--endcheck` : ENDCHECK OK, écran de fin regardé.
- `--teamcheck` : TEAMCHECK OK, y compris le contrôle de sauvegarde qui compare désormais `MaxAge`.
- `--autostart --max-age 2` : la partie est refusée (« Partie impossible : Max age 2 not supported » dans la console) et le menu s'affiche.
- `src/Headless --max-age 2` ou `--max-age abc` : code de sortie 2 et message ; `--max-age 1` joue normalement.

## Revue adverse

Faite par un sous-agent sur le diff ; aucun constat bloquant.

- Corrigé : un client qui refuse le message de départ coupe maintenant sa connexion, sinon l'hôte, déjà parti, attendait ce siège indéfiniment ; le test le vérifie.
- Corrigé : le client Godot refuse `--max-age abc` comme le fait l'outil headless, au lieu de retomber sur l'âge 1.
- Corrigé : écriture de l'octet `MaxAge` en `checked`, pour qu'un âge supérieur à 255 ne redevienne pas valide une fois tronqué.
- Corrigé : le test de la sauvegarde d'âge non jouable vérifie la cause exacte, plus seulement le message générique ; commentaire de `ClientLobby` précisé ; message de l'outil headless simplifié.
- Corrigé : les numéros de version du plan (`plan-technique-age2.md`, sections 4.2, 5 et lot 2) suivent ceux du code.
- Écarté : le refus d'une partie invalide au lancement n'est visible que dans la console, en anglais ; c'est le comportement existant pour tout réglage invalide en ligne de commande, et le menu ne peut pas produire ce cas.
- Écarté : la sauvegarde d'un âge non jouable affiche « Sauvegarde abîmée ou d'un format inconnu. » alors qu'elle viendrait d'une version plus récente ; une version plus récente aurait de toute façon un autre contenu et serait refusée pour cette raison.
- Écarté : les allers-retours ne peuvent tester que l'âge 1, seul valide ; la lecture de l'octet à sa place est prouvée par les tests de refus, qui changent cet octet et voient la partie refusée.
