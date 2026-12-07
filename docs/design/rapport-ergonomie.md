# Rapport ergonomie : défilement aux bords et passe d'interface

Agent ergonomie, nuit du 2026-12-07.
Décisions d'Hugo appliquées : zone de bord plus large sans blocage du curseur, calculée en pixels réels ; interface « regrouper sans rien cacher ».

## 1. Défilement aux bords

### Constat

Avant, la bande faisait 2,8 % du petit côté du canevas virtuel (1600 x 900), soit 25 px de canevas.
Sa taille réelle dépendait donc de la fenêtre et de l'écran.
Mesure sur ce Mac (Retina, 254 dpi, `DisplayServer.ScreenGetDpi` donne bien la densité physique, `WindowGetSize` les pixels physiques) : une fenêtre de 1600 x 900 pixels physiques donnait une bande de 25 px réels, soit 2,5 mm.
Sur un écran 4K de 27 pouces (163 dpi) en fenêtre, environ 4 mm : c'est le « bord du bord » dont parlait Hugo.
En double écran, le curseur sortait de la fenêtre et le défilement s'arrêtait (`NotificationWMMouseExit` coupait tout).

### Ce qui change (`game/scripts/Render/RtsCamera.cs`)

- La bande se mesure en millimètres sur l'écran physique : `EdgeMillimetres = 15`.
  `EdgeBand(viewport, fenêtre, dpi, mm)` convertit millimètres en pixels réels avec la densité de l'écran, puis en pixels du canevas avec le rapport canevas / fenêtre.
  Résultat : 15 mm sur le portable Retina comme sur un 4K, en plein écran comme en fenêtre.
- Plafond : jamais plus de 10 % du petit côté (`EdgeMaxFraction`), pour qu'une petite fenêtre ne devienne pas tout entière une zone de défilement.
- Densité : `ScreenDpi()` lit `ScreenGetDpi` ; si la valeur est absurde, repli sur 96 dpi fois `ScreenGetScale`.
  Elle n'est relue que quand la fenêtre change d'écran.
  Sous Windows, Godot renvoie la densité effective (96 x l'échelle d'affichage), ce qui donne une bande proportionnelle à l'échelle choisie par le joueur : acceptable.
- Souris sortie de la fenêtre : tant que la fenêtre a le focus, la position réelle du curseur (`DisplayServer.MouseGetPosition`) est ramenée sur le bord franchi (`OutsidePointer`) et la carte défile de ce côté à pleine vitesse.
  Curseur sur l'autre écran à droite : la carte défile à droite.
  Aucun blocage du curseur ; cliquer ailleurs retire le focus et arrête le défilement.
- Au-dessus de l'interface, comportement d'avant gardé :
  - bouton, infobulle, minicarte, et désormais les valeurs de la barre du haut (curseur d'aide, dont la jauge de climat) : bande de 5 px de canevas, pour viser ou lire sans que la carte bouge ;
  - tout le reste, panneaux compris : 15 mm.
  Garder la bande pleine au-dessus du panneau d'information compte : le bord bas est presque entièrement couvert par l'interface, et c'est le défilement vers le bas qui en dépend.
  La bande de 5 px reste en pixels de canevas : en plein écran le curseur s'arrête sur le dernier pixel, toujours dedans.
- Un rectangle de sélection tiré au-delà du bord (bouton enfoncé, la fenêtre reçoit encore les mouvements) fait aussi défiler : le pointeur est ramené sur le bord.

### Limites connues

- En fenêtre, passer la souris sur la barre de titre pour déplacer la fenêtre fait défiler vers le haut tant que la fenêtre a le focus.
  C'est la conséquence directe de « défiler quand le curseur est sorti du côté d'un bord ».
- Le défilement réel aux bords n'est joué par l'autotest que si la fenêtre a le focus ; lancé par un agent, elle ne l'a pas.
  Les calculs (taille physique, plafond, sortie de fenêtre) sont vérifiés par des fonctions pures dans tous les cas.
- 15 mm est un réglage à valider à la main par Hugo sur son 4K ; c'est une constante.
- Non vérifié (déduit du code de Godot par la revue) : un Mac Retina branché sur un écran externe à l'échelle 1 pourrait donner une demi-bande (7,5 mm) sur l'écran externe.
  Correction possible si Hugo le constate : multiplier la densité par `ScreenGetMaxScale() / ScreenGetScale(écran)`.

## 2. Audit de l'interface

Captures prises en 1600 x 900, 1280 x 720 et 3840 x 2160 (limitée à 3456 x 2104 par l'écran de ce Mac).
Rappel utile : le canevas est en `canvas_items` / `expand` sur une base de 1600 x 900.
En 1280 x 720, le canevas reste 1600 x 900 réduit à 80 % ; en 4K, il est agrandi.
Un débordement en 1600 x 900 existe donc à toutes les résolutions.

### Barre du haut

- Défaut grave : la barre débordait de l'écran.
  En 1600 x 900, le bouton « Abandonner » était coupé au bord droit (« Aband ») ou complètement hors écran, et l'horloge collait au bord.
  Cause : neuf valeurs, la jauge de climat, l'horloge et le bouton sur une seule ligne, environ 1 500 px pour 1 256 disponibles entre les deux colonnes de coin.
- Densité : une seule ligne de onze éléments de même poids, sans hiérarchie, séparateurs à des endroits arbitraires (Cohésion et Kardashev séparés l'un de l'autre, horloge collée à Kardashev).
- Les valeurs changeaient de largeur avec les nombres : la barre centrée bougeait latéralement.

Corrigé (`game/scripts/Ui/Hud.TopBar.cs`, nouveau fichier partiel) :

- deux lignes en colonnes alignées : d'abord ce que le pays possède (Nourriture, Matériaux, Crédits, Population), puis l'état de la civilisation (Énergie, Cohésion, Kardashev, Climat) ;
- la jauge de climat, l'élément le plus large, en dernière colonne : aucun trou dans la première ligne ;
- l'horloge, la vitesse et « Abandonner » passent dans un bloc du coin haut droit, symétrique de la colonne des inactifs à gauche ;
- largeur minimale de chaque valeur selon son contenu le plus long habituel (stock à cinq chiffres, « 500 / 410 MW », « 114 / 120 », « 62 ↗ 70 », jauge de climat avec le nom de palier le plus long) : la barre ne bouge plus dans une partie normale ; un stock à six chiffres l'élargit encore un peu ;
- la hauteur de la barre est un plancher (`TopBarHeight`), dont partent la carte Prochaine étape, le Gouvernement, les bandeaux et l'aide F1 ;
- toutes les valeurs et toutes les infobulles restent : rien n'est caché.

### Colonne en haut à gauche

- Ouvriers inactifs (150 x 48), militaires inactifs (150 x 36) et Gouvernement (150 x 36) sont alignés et de même largeur : correct.
- Le bouton Gouvernement est un bouton texte sans icône alors que les deux compteurs ont une icône : écart de style mineur, laissé (pas d'icône de gouvernement dans `IconFactory`).

### Carte « Prochaine étape »

- Elle commençait à 50 px, sous une barre d'une ligne ; elle se place maintenant sous la barre de deux lignes (`TopBarHeight + 8`).
- Défaut : l'aide F1 et le détail du climat (survol de la jauge) se dessinaient par-dessus la carte, dont un morceau dépassait à droite (« HAINE ÉTAPE », « matériaux. » visible à travers l'aide).
  Corrigé : la carte s'efface tant que le Gouvernement, l'aide ou le détail du climat est ouvert (`GuideCovered`).

### Panneau Gouvernement (F4)

- Hiérarchie de la Cohésion : une seule ligne « monte vers 70, 5 points par minute   (base 60   décrets +10) » mêlait tendance et calcul.
  Corrigé : la tendance sur une ligne, le calcul de la cible en dessous en plus petit (« Cible 70 = base 60, décrets +10 »).
- Incohérence des délais de décret : « Modifiable dans 60 s » d'un côté, « Modifiable (60 s entre deux changements) » de l'autre.
  Corrigé : « Modifiable dans 52 s » pendant le délai, « Modifiable maintenant, puis 60 s d'attente » sinon.
- Énergie et indice Kardashev : un bloc de quatre lignes grises d'un seul tenant.
  Corrigé : une information par ligne (production par source, coût du Projet planétaire, climat et part du réchauffement).
- Laissé : la colonne de droite (Génie, Projet planétaire) est plus courte que celle de gauche ; le panneau reste lisible et ne chevauche rien.

### Panneau du bas et grille de commande

- Défaut : au Centre de gouvernement, les deux boutons d'annulation (F et G) étaient deux croix identiques ; impossible de savoir laquelle annule la recherche et laquelle l'unité sans lire l'infobulle.
  Corrigé : une légende sous la croix, « recherche » et « unité » (`UiTheme.Caption`).
- Le panneau d'information garde une large zone vide à droite pour un bâtiment seul ; laissé, l'agent des améliorations y ajoute du contenu.
- Grille vide sans sélection : un grand cadre vide ; laissé, il garde la mise en page stable.

### Alertes et bandeaux

- Les bandeaux du Projet planétaire s'empilent sous la barre et ne chevauchent ni la carte Prochaine étape ni les colonnes de coin, en 1600 x 900 comme en 4K.
- Les messages en bas au centre ont des largeurs différentes selon le texte : voulu (un message court reste discret).

### Écran de fin, menu principal

- Écran de fin : rien à reprendre ; en mode « Carte révélée », le bloc horloge affiche l'horloge et la vitesse, le bouton Abandonner y est masqué.
- Menu principal : propre ; l'agent du menu le refait, je n'y ai pas touché.

## 3. Garde-fou ajouté

`SelfTest.LayoutCheck` (`game/scripts/Game/SelfTest.Layout.cs`) vérifie qu'aucun bloc de l'interface (barre du haut, horloge, colonne de gauche, panneau du bas, Prochaine étape, Gouvernement, bandeaux) n'en chevauche un autre ni ne sort de l'écran.
Il tourne en partie, Gouvernement ouvert et pendant le compte à rebours du Projet planétaire, à chaque résolution de l'autotest.
Attention : 1280 x 720 et 3840 x 2160 donnent le même canevas de 1600 x 900 ; ce qui change la mise en page, ce sont les proportions.
L'autotest est donc aussi passé en 1440 x 900 (16:10, format des MacBook, canevas 1600 x 1000).
Un contrôle vérifie aussi que l'aide F1 fait disparaître la carte Prochaine étape.
`Hud.LayoutBoxes()` donne la liste des blocs : un agent qui ajoute un bloc de premier niveau l'y ajoute.

## 4. Vérifications

- `dotnet build Kardashev.slnx` sans avertissement, `dotnet test` vert (Sim 94 + 1 ignoré, Net 28).
- `--selftest` vert en 1600 x 900, 1280 x 720, 1440 x 900 et 3840 x 2160, captures regardées.
- Revue adverse par un sous-agent : un constat important (j'avais réduit la bande à 5 mm au-dessus des panneaux, ce qui rendait le défilement vers le bas plus difficile qu'avant sur un 4K) et onze mineurs.
  Corrigés : bande pleine au-dessus des panneaux, valeurs de la barre du haut traitées comme cibles précises, densité mise en cache, glisser-sélection au-delà du bord, tests aux valeurs calculées à la main (4K, 1080p, petite fenêtre, sortie à gauche en position négative), largeurs de la barre, hauteur plancher, aide F1 sous la barre, contrôle de la carte sous l'aide, 16:10, noms des bandeaux, majuscule écrite en dur, largeur inutile du bloc horloge.
  Laissés : l'écran de fin a son propre décalage en dur (58 px, autre agent, il ne chevauche rien) ; l'écran externe à l'échelle 1 (non vérifié, voir limites) ; la barre de titre (à décider par Hugo).
- `--endcheck` OK.

## 5. À décider par Hugo

- La largeur de bande (15 mm) et la vitesse : à essayer sur son 4K, une constante à ajuster.
- Défilement quand le curseur est sur la barre de titre de la fenêtre, la barre de menus ou le Dock (voir limites) : accepter, ou ne défiler hors de la fenêtre que du côté où elle touche le bord de son écran (garde le double écran en plein écran, supprime le cas de la barre de titre).
