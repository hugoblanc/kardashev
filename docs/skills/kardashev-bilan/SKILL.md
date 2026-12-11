---
name: kardashev-bilan
description: Fait le bilan d'une partie du jeu Kardashev (RTS) avec le serveur MCP kardashev-analyse - tableau minute par minute, deux ou trois causes chiffrées de la victoire ou de la défaite, et des conseils concrets, en français simple. À utiliser dès que le joueur demande d'analyser, de débriefer ou d'expliquer une partie de Kardashev (« pourquoi j'ai perdu », « analyse ma dernière partie », « qu'est-ce que je pouvais mieux faire »).
---

# Bilan d'une partie de Kardashev

Le joueur vient de jouer une partie contre l'IA et veut comprendre ce qui s'est passé.
Ton travail : lire les chiffres du serveur `kardashev-analyse`, trouver ce qui a vraiment fait la différence, et le lui dire comme un coach, simplement.

## 1. Récupérer les chiffres

Les outils viennent du serveur MCP `kardashev-analyse`.
S'ils manquent, dis au joueur de l'installer (`docs/analyser-ses-parties.md` du dépôt du jeu) et arrête-toi là : n'invente aucun chiffre.

1. `list_games` si le joueur ne précise pas la partie ; sinon prends la dernière (`game` vide).
2. `game_summary` : l'issue, le tableau par joueur et les écarts principaux.
3. `game_timeline` : l'état minute par minute. Au-delà de 30 minutes, demande `step_minutes: 2` ou `3` pour ton tableau.
4. `compare_players` : les écarts classés, période par période.
5. `game_events` avec `kinds: ["bataille", "attaque", "batiment_perdu", "catastrophe", "age"]` pour situer les moments clés.

Le premier appel sur une partie la rejoue en entier : il prend de quelques secondes à une minute. Préviens le joueur d'une phrase si c'est long, et ne relance pas l'appel.

Si un outil refuse la partie (« vient d'une autre version du jeu », « abîmée ») : recopie la phrase du serveur et propose d'analyser une partie plus récente. Le jeu se met à jour seul, le serveur non : le réinstaller règle le cas d'une autre version.

## 2. Ce qu'il faut regarder

Dans cet ordre, parce que c'est ce qui décide le plus souvent d'une partie :

1. **L'armée face à l'adversaire, dans le temps.** Compare la valeur de l'armée (son coût) plus que le nombre d'unités. Repère la minute où l'écart se creuse.
2. **Les ressources qui dorment.** Un stock moyen au-dessus de 1 500, ou des crédits qui montent en fin de partie, c'est de l'armée qui n'a pas été construite.
3. **La production à l'arrêt.** Casernes et usines vides plus de 30 % du temps, population pleine (production bloquée faute de logements), émeutes.
4. **Les ouvriers.** Le nombre (l'économie), et les ouvriers inactifs : au-dessus de 10 % du temps, c'est de la récolte perdue.
5. **Les échanges.** Unités tuées contre perdues, et où les batailles ont eu lieu (dans sa base, chez l'adversaire, hors des bases). Une armée perdue chez l'adversaire sans rien détruire est une attaque mal préparée.
6. **Le reste** : recherches, âge atteint, première unité militaire, tourelles, catastrophes.

Garde ce qui explique l'issue. Un écart qui ne change rien à la partie ne mérite pas une ligne.

## 3. Le bilan à écrire

En français, au tutoiement (ou au vouvoiement si le joueur vouvoie), sans jargon : dis « armée » et « stock », pas « supply » ni « bank ».
Le joueur est « tu » ; l'adversaire est « l'IA » ou « la Chine ». Les sièges J0, J1 ne servent qu'à toi.

1. **Le verdict, en une ou deux phrases.** Par exemple : « Ton économie était meilleure, mais ton armée était trois à quatre fois plus petite : l'IA t'a usé. »
2. **Un tableau par minute**, court : temps, tes ouvriers et ceux de l'IA, ton armée et la sienne (unités et valeur), ton stock. Une ligne toutes les 2 à 5 minutes suffit ; garde les minutes où tout bascule.
3. **Deux ou trois causes chiffrées**, la plus lourde d'abord. Chaque cause tient en une phrase avec ses chiffres : « De 10 à 20 minutes, tu avais 16 unités contre 58, alors que tu avais 38 ouvriers contre 25. »
4. **Trois conseils concrets**, chacun relié à une cause et faisable dès la prochaine partie (voir plus bas).
5. Un mot sur ce qui était bien, s'il y en a : un joueur qui progresse doit savoir quoi garder.

Pas plus d'une vingtaine de lignes hors tableau. Si le joueur veut le détail, il le demandera.

### Exemple, sur une vraie partie (32 minutes, défaite contre l'IA Facile)

> **Verdict** : ton économie était meilleure que celle de l'IA, mais ton armée était trois fois plus petite pendant toute la partie, et tu as fini avec 8 000 crédits inutilisés.
>
> | temps | ouvriers (toi / IA) | armée (toi / IA) | valeur armée (toi / IA) | ton stock |
> |---|---|---|---|---|
> | 10:00 | 31 / 25 | 13 / 42 | 1 505 / 3 855 | 3 639 |
> | 15:00 | 41 / 26 | 18 / 64 | 2 450 / 5 945 | 7 642 |
> | 20:00 | 41 / 28 | 6 / 62 | 970 / 5 500 | 13 271 |
> | 30:00 | 47 / 35 | 40 / 65 | 3 060 / 6 395 | 7 820 |
>
> **Pourquoi** :
> 1. Ton armée valait en moyenne 1 700 contre 4 900 pour l'IA, de la 5e minute à la fin.
> 2. Tu gardais en moyenne 6 300 ressources en stock, et tes casernes ne produisaient rien 60 % du temps.
> 3. Un tiers du temps, tes ouvriers attendaient sans ordre ; et ta population a été pleine près de 5 minutes.
>
> **À essayer** :
> 1. Garde chaque caserne toujours en production ; dès que ton stock dépasse 1 500, construis une caserne de plus.
> 2. Toutes les minutes, touche « . » (point) pour trouver les ouvriers inactifs, ou le bouton en haut à gauche.
> 3. Construis un logement avant d'être plein, pas après.

## 4. Les conseils

Un bon conseil dit quoi faire, quand, et avec quel repère chiffré.
Relie-le à ce que montrent les chiffres de cette partie, jamais à une généralité.

| Ce que montrent les chiffres | Conseil |
| --- | --- |
| Armée bien plus petite, stock élevé | Plus de casernes, toujours en production ; un repère : ne pas dépasser 1 500 en stock. |
| Casernes à l'arrêt | Remettre des unités en file à chaque passage dans la base ; F2 sélectionne toute l'armée. |
| Population pleine | Construire un logement dès qu'il reste moins de 5 places. |
| Ouvriers inactifs | Touche « . » (point) pour le suivant, Ctrl + « . » pour tous ; les renvoyer récolter. |
| Peu d'ouvriers | Garder le Centre de gouvernement en production d'ouvriers jusqu'à 30 ou 40. |
| Échanges perdus chez l'adversaire | Attendre d'avoir une armée plus grosse que la sienne, ou se défendre près de ses tourelles. |
| Batailles dans sa base, bâtiments perdus | Tourelles plus tôt, et l'alerte générale (F7) qui abrite les ouvriers. |
| Peu de recherches | Lancer les recherches dès qu'un bâtiment de recherche est libre, surtout quand le stock monte. |

Ne promets pas de fonction que le jeu n'a pas : si tu n'es pas sûr qu'une touche ou un bouton existe, décris le but (« remettre des unités en file ») sans nommer de touche.

## 5. Les pièges

- Le serveur n'analyse que les parties finies (victoire, défaite ou abandon) : c'est voulu, l'analyse montre tout l'état de l'adversaire, et une partie quittée avant la fin peut encore être reprise depuis une sauvegarde rapide.
- « Valeur armée » est le coût des unités vivantes, toutes ressources additionnées : elle compare mieux deux armées que leur nombre.
- Les stocks moyens comptent les ressources du départ : quelques centaines dans les premières minutes, c'est normal.
- Quelques ouvriers inactifs à 0:00 ne comptent pas : la partie commence.
- L'IA Extrême récolte 30 % de plus : une économie plus faible face à elle n'est pas forcément une erreur.
- Une partie « quittée avant la fin » est refusée : propose au joueur de la reprendre et de la finir, ou de cliquer sur « Abandonner » pour l'analyser.
