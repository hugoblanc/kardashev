using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.World;

namespace Kardashev.Client.Ui.Guide;

/// <summary>One page of the guide: a title, a picture or a diagram, three lines at most.</summary>
public sealed record GuidePage(string Key, string Title, string[] Lines, Func<GuideArt, Control> Visual);

public sealed record GuideChapter(string Key, string Title, IReadOnlyList<GuidePage> Pages);

/// <summary>A word of the game, its picture (or the building whose flow it draws, or a diagram) and one sentence.</summary>
public sealed record LexiconEntry(string Term, string Sentence, string? Image = null, string? FlowBuilding = null, Func<Vector2, Control>? Diagram = null);

/// <summary>
/// The content of the "Comment jouer" guide: what a player who knows RTS games cannot guess. One idea per page,
/// a real capture of the game (game/assets/guide, made by game/tools/guide_images.py) or a diagram read from the
/// content, so the figures follow the balance.
/// </summary>
public static class GuideBook
{
    private static IReadOnlyList<GuideChapter>? _chapters;
    private static GameContent? _content;

    /// <summary>The default content: costs, durations and bonuses quoted by the pages.</summary>
    public static GameContent Content => _content ??= GameContent.CreateDefault();

    public static IReadOnlyList<GuideChapter> Chapters => _chapters ??= Build();

    /// <summary>Chapter and page index of a page key; the first page if the key is unknown.</summary>
    public static (int Chapter, int Page) Find(string key)
    {
        for (int c = 0; c < Chapters.Count; c++)
            for (int p = 0; p < Chapters[c].Pages.Count; p++)
                if (Chapters[c].Pages[p].Key == key) return (c, p);
        return (0, 0);
    }

    public static GuidePage Page(string key)
    {
        var (c, p) = Find(key);
        return Chapters[c].Pages[p];
    }

    private static string Minutes(int ticks) => SystemsInfo.Duration(ticks);

    /// <summary>A modifier of a technology, as a whole percentage (0 if it has none of that stat).</summary>
    private static int Percent(string tech, Stat stat) =>
        Content.Techs.Contains(tech) ? Content.Techs[tech].Modifiers.Where(m => m.Stat == stat).Sum(m => m.Value) : 0;

    private static GuideChapter[] Build()
    {
        var rules = Content.Rules;
        var petal = Content.Buildings[GameContent.PetalKey];
        var beam = Content.Buildings[GameContent.GreatBeamKey];
        var forge = Content.Buildings[GameContent.StellarForgeKey];
        var segment = Content.Buildings[GameContent.SwarmSegmentKey];
        string petalTime = Minutes(Content.PetalCountdownTicks);
        string projectTime = Minutes(rules.PlanetaryTicks);
        string beamTime = Minutes(Content.GreatBeamCountdownTicks);
        int beamSegments = Content.GreatBeamSegments;
        int shield = Simulation.ArrivalShieldTicks / Simulation.TicksPerSecond;
        string Row(int first) => string.Join(" ", Enumerable.Range(first, CommandGrid.Columns).Select(CommandGrid.Label));
        string orders = string.Join(" ", Enumerable.Range(CommandGrid.OrdersRow, CommandGrid.RepairSlot - CommandGrid.OrdersRow + 1).Select(CommandGrid.Label));
        string curtain = Content.Techs[GameContent.LightCurtainKey].Name;

        var conquest = new GuidePage("conquete", "Battre un pays sur toutes ses cartes",
        [
            "Un pays tient une carte tant qu'il y garde son ancre : le Centre de gouvernement sur Terre, un Dock orbital en orbite, une Forge stellaire dans le système solaire.",
            "Perdre une carte détruit tout ce qu'on y avait, mais le pays reste en jeu sur ses autres cartes.",
            "Il n'est éliminé que quand il n'en tient plus aucune : allez le chercher partout.",
        ], a => GuideVisuals.Picture(a, "conquete-cartes"));

        return
        [
            new("but", "Le but",
            [
                new("but", "Monter l'échelle de Kardashev",
                [
                    "L'échelle de Kardashev mesure l'énergie qu'une civilisation maîtrise : votre pays part de 0,7.",
                    "Chaque âge ouvre une nouvelle carte : la Terre, puis l'orbite, puis le système solaire ; la galaxie viendra ensuite.",
                    "Les cartes déjà ouvertes restent vivantes : on y construit et on s'y bat toujours.",
                ], GuideVisuals.Ladder),
            ]),
            new("gagner", "Comment gagner",
            [
                new("gagner", "Cinq façons de finir une partie",
                [
                    "Chaque merveille prévient tous les joueurs : l'adversaire a le temps de venir la détruire. Seule celle du dernier âge de la partie fait gagner.",
                ], a => GuideVisuals.Cards(a,
                [
                    ("gagner-projet", "Projet planétaire", $"Âge 1 : lancez-le au Centre spatial et tenez {projectTime}. Plus loin, il ouvre l'orbite."),
                    ("gagner-petale", "Premier Pétale", $"Âge 2 : bâti sur L1, il gagne s'il tient {petalTime}. À l'âge 3, il ouvre le système solaire."),
                    ("gagner-faisceau", "Grand Faisceau", $"Âge 3 : bâti dans le système sur {beamSegments} Segments, il gagne s'il tient {beamTime}, une fois les adversaires installés."),
                    ("gagner-conquete", "Conquête", "Détruisez l'ancre de chaque adversaire sur chacune de ses cartes."),
                    ("gagner-abandon", "Abandon", "Un adversaire qui abandonne a perdu. « Abandonner », en haut à droite, demande deux clics."),
                ])),
                new("petale", "Le Premier Pétale",
                [
                    $"La première voile d'un essaim de Dyson, bâtie par vos Cargos sur votre emplacement de L1, pour {Texts.CostText(petal.Cost)}.",
                    $"Achevé, il lance un décompte de {petalTime} vu de tous : défendez-le ; détruit, il est à refaire au prix plein.",
                    "Au bout du décompte : la victoire si la partie s'arrête à l'âge 2, l'ouverture du système solaire si elle va jusqu'à l'âge 3.",
                ], a => GuideVisuals.Picture(a, "petale")),
                new("faisceau", "Le Grand Faisceau",
                [
                    "Un laser géant qui pousse une sonde vers une autre étoile : la merveille de l'âge 3, bâtie dans le système solaire.",
                    $"Il faut {beamSegments} Segments d'essaim debout pour le poser. Achevé, il attend {Minutes(Content.GreatBeamGraceTicks)} après l'arrivée du dernier adversaire dans le système ({Minutes(Content.GreatBeamRivalWaitTicks)} au plus), puis lance un décompte de {beamTime} vu de tous : la victoire.",
                    "Le décompte s'arrête tant que vous ne tenez pas toutes vos cartes ; détruit, le Grand Faisceau perd tout son décompte.",
                ], a => GuideVisuals.Picture(a, "faisceau")),
                conquest,
            ]),
            new("age1", "Âge 1",
            [
                new("ressources", "Ouvriers et ressources",
                [
                    "Les ouvriers récoltent la Nourriture (fermes) et les Matériaux (forêts, gisements), et les déposent au Centre de gouvernement, à une Ferme ou à une Mine.",
                    "Les Crédits viennent du Centre de gouvernement, des Centres d'affaires et des décrets ; l'Énergie (MW), des centrales : un déficit ralentit production, recherche et revenus.",
                    "Forêts et gisements s'épuisent : le Centre de recyclage (après un Centre d'affaires) change votre plus gros stock, Nourriture ou Crédits, en Matériaux.",
                ], a => GuideVisuals.Picture(a, "ressources")),
                new("batiments", "Construire",
                [
                    "Sélectionnez des ouvriers : leur grille propose les bâtiments ; un clic sur le bouton, un clic sur la carte.",
                    "Logements pour la population, fermes et mines pour l'économie, centrales pour l'énergie.",
                    "Maj + pose : enchaîner plusieurs chantiers. Clic droit sur un chantier : aider à le bâtir.",
                ], a => GuideVisuals.Picture(a, "batiments")),
                new("armee", "L'armée",
                [
                    "Base militaire : Fantassins, Tireurs d'élite, Infirmiers. Complexe industriel : Blindés, Drones, Artillerie, Éclaireurs, Antiaériens.",
                    "Clic droit sur un ennemi : attaquer. A puis clic : attaque-déplacement, on tire sur tout ce qu'on croise. Chaque type d'unité en bat un autre : voir « Qui bat qui ».",
                    "Postures (E R T Y) : agressif poursuit, défensif revient à son poste, tenir ne bouge pas, passif ne riposte pas. Un groupe envoyé loin marche au pas du plus lent ; Alt + clic droit : chacun à sa vitesse.",
                ], a => GuideVisuals.Picture(a, "armee")),
                new("genies", "Les génies",
                [
                    "Chaque pays a son génie, inspiré d'une figure réelle : sa jauge d'émergence se remplit d'elle-même.",
                    "Pleine, accueillez-le contre des Crédits au Gouvernement (F4) : ses bonus durent toute la partie.",
                    "Il faut l'avoir accueilli pour lancer le Projet planétaire.",
                ], a => GuideVisuals.Picture(a, "genies")),
                new("ethique", "Vertueux ou prédateur",
                [
                    "Décrets, technologies et améliorations proposent souvent deux voies.",
                    "La voie prédatrice rapporte plus et tout de suite ; la Cohésion et le Climat paient la facture ensuite.",
                    "La voie vertueuse est plus lente mais plus solide. On peut gagner des deux façons.",
                ], a => GuideVisuals.Picture(a, "ethique")),
                new("climat", "Climat et Cohésion",
                [
                    "Le Climat est partagé : chaque centrale thermique réchauffe la planète de tous, et chacun voit sa part.",
                    $"Il amène des catastrophes propres à chaque carte, plus fréquentes et plus graves à +1,5, +2 et +2,5 °C, chacune avec sa parade ; le plus gros pollueur en subit les dégâts en entier, un joueur propre la moitié.",
                    "La Cohésion est celle de votre pays : au-dessus de 70, bonus et défense renforcée ; sous 30, grèves.",
                ], a => GuideVisuals.Scales(Content)),
                new("projet", "Le Projet planétaire",
                [
                    $"Il demande un Centre spatial, les Lanceurs réutilisables, le génie, {rules.RequiredLaunches} satellites lancés et {rules.RequiredMegawatts} MW.",
                    $"Lancé, il dure {projectTime} et tous les adversaires sont prévenus : s'ils détruisent le Centre spatial, il échoue.",
                    "Partie limitée à l'âge 1 : il fait gagner. Âge 2 ouvert : il ouvre l'orbite, avec un Dock et deux Cargos.",
                ], a => GuideVisuals.Picture(a, "projet")),
            ]),
            new("unites", "Qui bat qui",
            [
                new("qui-bat-qui", "Qui bat qui sur Terre",
                [
                    "Chaque flèche va du plus fort au plus faible : un bonus de dégâts contre ce type d'unité.",
                    "L'Infirmier n'a pas d'arme : il soigne l'infanterie. Mélangez les types et visez les faiblesses adverses.",
                ], a => GuideVisuals.GroundMatchups(a, Content)),
                new("unites-nations", "Les unités propres des nations",
                [
                    "Chaque nation a ses unités : une version d'une unité commune, à sa place ou en plus d'elle.",
                    "Une version reçoit les améliorations de son unité commune, et se contre comme elle : un Marine reste un fantassin.",
                    "Le choix du pays, dans le menu, détaille chacune : ce qu'elle remplace, ses forces et ses faiblesses, son prix.",
                ], a => GuideVisuals.NationUnits(Content)),
                new("qui-bat-qui-orbite", "Qui bat qui en orbite",
                [
                    "Même lecture en orbite : chaque flèche est un bonus de dégâts.",
                    "L'infobulle de chaque unité rappelle contre quoi elle est forte et faible.",
                ], a => GuideVisuals.OrbitMatchups(a, Content)),
                new("qui-bat-qui-systeme", "Qui bat qui dans le système",
                [
                    "Corvette, Nuée et Frégate forment un triangle ; la Voile pille les Essaims et les Segments, le Remorqueur abat les bâtiments.",
                    "Chaque flèche est un bonus de dégâts ; sous le schéma, ce que chacun vise en dehors des vaisseaux.",
                ], a => GuideVisuals.SystemMatchups(a, Content)),
            ]),
            new("age2", "Âge 2",
            [
                new("orbite", "La carte orbitale",
                [
                    "Le Projet planétaire achevé vous ouvre l'orbite : la Terre au centre, la Lune à l'est, le point L1 entre les deux.",
                    "Chaque joueur y reçoit un Dock orbital et deux Cargos ; un adversaire n'y entre que s'il a lui aussi achevé son Projet.",
                    "On y produit des vaisseaux, on y récolte, et c'est là que se bâtit le Premier Pétale.",
                ], a => GuideVisuals.Picture(a, "orbite")),
                new("onglets", "Changer de carte",
                [
                    "Un onglet par carte en haut à gauche ; F6 passe à la carte suivante.",
                    "Une alerte de l'autre carte s'affiche quand même : un clic dessus y emmène la caméra.",
                    "Les stocks sont nationaux ; la population et l'énergie se comptent carte par carte.",
                ], a => GuideVisuals.Picture(a, "onglets")),
                new("dock", "Dock et Cargos",
                [
                    "Le Dock orbital est votre ancre en orbite : il produit Cargos et vaisseaux et reçoit leurs récoltes. Perdre le dernier, c'est perdre l'orbite et tout ce qu'on y avait.",
                    "Les Cargos sont les ouvriers de l'orbite : ils récoltent astéroïdes et régolithe lunaire, et bâtissent.",
                    "Population pleine en orbite : un Habitat orbital loge deux fois plus qu'un Dock, pour bien moins cher.",
                ], a => GuideVisuals.Picture(a, "dock")),
                new("ressources2", "Les ressources de l'âge 2",
                [
                    "Chaque carte paie surtout ce qu'on y bâtit : en orbite, la masse orbitale des astéroïdes ; les astéroïdes métalliques, rares, vers le globe, donnent des matériaux avancés.",
                    "La Terre aide, mais cher : le Ravitaillement orbital du Centre spatial change Nourriture et Crédits en un Cargo et de la masse orbitale ; le Pas de tir, deux matériaux avancés pour une masse.",
                    $"Ouvriers sélectionnés, touche {CommandGrid.Label(CommandGrid.Slots - 1)} : la page des bâtiments d'âge 2.",
                ], a => GuideVisuals.Flows(a, Content)),
                new("debris", "Les débris",
                [
                    "Chaque vaisseau ou bâtiment orbital détruit laisse un champ de débris qui abîme ceux qui le traversent.",
                    "Il se dissipe en deux à quatre minutes ; le compteur sous la minicarte dit combien la carte en porte.",
                    "Ne livrez pas bataille au-dessus de vos propres Cargos.",
                ], a => GuideVisuals.Picture(a, "debris")),
                new("petale-chantier", "Bâtir le Premier Pétale",
                [
                    "Réunissez le coût, puis cliquez sur la carte « Prochaine étape » : vos Cargos partent bâtir sur L1.",
                    $"Plusieurs Cargos bâtissent plus vite. Le décompte de {petalTime} commence à l'achèvement.",
                    "L'emplacement de l'adversaire fait face au vôtre : c'est là que les flottes se croisent.",
                ], a => GuideVisuals.Picture(a, "petale-chantier")),
                new("retour", "Revenir sur une carte perdue",
                [
                    "Terre perdue : produisez une Capsule de retour au Dock ; elle pose un chantier de Centre de gouvernement et trois ouvriers.",
                    "Orbite perdue : bâtissez un Pas de tir sur Terre et produisez-y un Module de station, qui rend un Dock.",
                    $"Le Dock ou le chantier qui arrive est protégé {shield} secondes par un bouclier d'arrivée ; pas les ouvriers.",
                ], a => GuideVisuals.Picture(a, "retour")),
                conquest with { Key = "conquete-age2" },
            ]),
            new("age3", "Âge 3",
            [
                new("systeme", "Le système solaire",
                [
                    "Le Premier Pétale achevé vous ouvre le système : le Soleil au centre, le disque de captage autour, puis les planètes, la ceinture et les géantes, placées autrement à chaque partie.",
                    "Chaque joueur y arrive avec une Forge stellaire et deux Essaims de construction, loin des autres et dans le noir : envoyez une Sonde solaire voir le système.",
                    $"Segments et Grand Faisceau se posent où vous voulez dans le disque de captage ; un Segment, à {Content.SegmentSpacing} cases au moins de tout autre Segment. Plus près du Soleil, plus de Flux ({Content.SegmentNearYieldPercent} % au bord intérieur, {Content.SegmentFarYieldPercent} % au bord extérieur).",
                ], a => GuideVisuals.Picture(a, "systeme")),
                new("forge", "Forge et Essaims",
                [
                    $"La Forge stellaire est votre ancre dans le système : elle forme les Essaims, reçoit leurs récoltes, loge {forge.PopProvided} de population et donne {forge.FluxPerMinute} Flux par minute. Perdre la dernière, c'est perdre le système et tout ce qu'on y avait.",
                    "Les Essaims de construction sont les ouvriers du système : ils récoltent la ceinture, les planètes et les géantes, et bâtissent.",
                    "Les noyaux métalliques, dans les trouées entre secteurs, sont les gisements les plus riches et les plus disputés. La Fonderie solaire change le Flux en trop ; un Anneau d'habitat loge 20 de population.",
                ], a => GuideVisuals.Picture(a, "forge")),
                new("segments", "Segments et part du Soleil",
                [
                    $"Un Segment d'essaim se bâtit dans le disque de captage, où vous voulez. Il donne {segment.FluxPerMinute * Content.SegmentNearYieldPercent / 100} Flux par minute au bord intérieur, {segment.FluxPerMinute * Content.SegmentFarYieldPercent / 100} au bord extérieur, et {SystemsInfo.SunPercentPerSegment} % du Soleil capté.",
                    "La part du Soleil, en haut de l'écran, fait monter l'indice Kardashev au-delà du type I.",
                    "Les Segments sont fragiles : les Voiles adverses viennent les raser. Gardez une flotte dans le disque.",
                ], a => GuideVisuals.Picture(a, "segments")),
                new("ressources3", "L'économie du système",
                [
                    "Le Flux est la lumière captée : rien hors du système n'en produit, et il paie presque tout ce qui s'y bâtit.",
                    "Le Substrat de calcul change le Flux en Calcul ; la Station d'écopage reçoit l'Hélium-3 des géantes, plus près que la Forge.",
                ], a => GuideVisuals.SystemFlows(Content)),
                new("rideau", "Le Rideau de lumière",
                [
                    $"Le dilemme de l'âge : le {curtain} donne à vos Segments {Percent(GameContent.LightCurtainKey, Stat.FluxYield):+0;-0} % de Flux, et retire {-Percent(GameContent.LightCurtainKey, Stat.OthersFluxYield)} % à ceux de chaque autre joueur du système.",
                    "Il ferme la voie de l'Arche du Grand Faisceau, la moins chère. Les Orbites inclinées, la voie vertueuse, l'excluent.",
                ], a => GuideVisuals.Upgrades(Content, GameContent.SwarmSegmentKey)),
                new("faisceau-chantier", "Bâtir le Grand Faisceau",
                [
                    $"Avec {beamSegments} Segments debout, cliquez sur la carte « Prochaine étape », puis posez-le dans le disque de captage : vos Essaims le bâtissent.",
                    $"Voie de l'Arche (Cohésion au moins {Content.GreatBeamArcheCohesion}, aucun {curtain}) : {Texts.CostText(beam.Cost)}. Voie de la Conquête : +{Content.GreatBeamConquestPercent - 100} %.",
                    $"Achevé, il attend le dernier adversaire ({Minutes(Content.GreatBeamGraceTicks)} après son arrivée dans le système, {Minutes(Content.GreatBeamRivalWaitTicks)} au plus), puis lance un décompte de {beamTime} vu de tous.",
                ], a => GuideVisuals.Picture(a, "faisceau-chantier")),
                new("retour3", "Revenir dans le système",
                [
                    $"Système perdu : produisez une Graine d'essaim au Dock ; elle rend une Forge, deux Essaims et un stock, pour {Texts.CostText(Content.Units[GameContent.SwarmSeedKey].Cost)}.",
                    $"Orbite perdue : une Navette de retour, produite à la Forge pour {Texts.CostText(Content.Units[GameContent.ReturnShuttleKey].Cost)}, rend un Dock ; le Module de station marche aussi depuis la Terre.",
                    "Terre perdue : la Capsule de retour, au Dock, comme à l'âge 2.",
                ], a => GuideVisuals.Picture(a, "retour3")),
                conquest with { Key = "conquete-age3" },
            ]),
            new("controles", "Contrôles",
            [
                new("selection", "Sélectionner et donner des ordres",
                [
                    "Clic gauche ou cadre : sélectionner. Double-clic : tous ceux du même type à l'écran.",
                    "Clic droit : aller, récolter, attaquer ou réparer, selon ce qui est sous la souris.",
                    "Maj + clic droit : ajouter l'ordre à la file, marquée par des drapeaux.",
                ], a => GuideVisuals.Picture(a, "selection")),
                new("groupes", "Les groupes",
                [
                    "Ctrl + chiffre : enregistrer la sélection. Le chiffre seul : la rappeler ; deux fois : centrer la caméra.",
                    "Maj + chiffre : ajouter au groupe. Espace : centrer sur la sélection.",
                ], a => GuideVisuals.Picture(a, "groupes")),
                new("grille", "La grille de commandes",
                [
                    $"Les boutons suivent la position des touches : {Row(0)}, puis {Row(CommandGrid.Columns)} ; ordres sur {orders}.",
                    "Survolez un bouton : son coût, ce qu'il fait et ce qui manque. Maj + production : 5 unités.",
                ], a => GuideVisuals.Picture(a, "grille")),
                new("raccourcis", "Les raccourcis utiles",
                [
                    "F1 : toutes les touches. F3 : pause. F4 : Gouvernement (décrets, génie).",
                    "F5 : sauvegarde rapide, F9 : la recharger. F6 : carte suivante, dès l'âge 2.",
                    "Le bouton « ? » en haut à droite rouvre ce guide à la page de la carte affichée.",
                ], a => GuideVisuals.Picture(a, "raccourcis")),
            ]),
            new("lexique", "Lexique", LexiconPages()),
        ];
    }

    /// <summary>The words of the game, eight to a page.</summary>
    public static IReadOnlyList<LexiconEntry> Lexicon()
    {
        var rules = Content.Rules;
        int shield = Simulation.ArrivalShieldTicks / Simulation.TicksPerSecond;
        var segment = Content.Buildings[GameContent.SwarmSegmentKey];
        var lance = Content.Buildings[GameContent.BeamLanceKey];
        return
        [
            new("Premier Pétale", $"La première voile d'un essaim de Dyson : {Minutes(Content.PetalCountdownTicks)} sur pied et vous gagnez, ou, à l'âge 3, le système solaire s'ouvre.", "lex-petale"),
            new("L1", "Point d'équilibre entre la Terre et la Lune, au milieu de l'orbite : on y bâtit les Pétales.", "lex-l1"),
            new("Dock orbital", "L'ancre de l'orbite : il produit Cargos et vaisseaux. Le dernier perdu, l'orbite est perdue.", "lex-dock"),
            new("Cargo", "L'ouvrier de l'orbite : il récolte, bâtit, et livre au Dock.", "lex-cargo"),
            new("Pas de tir", "Bâtiment terrestre d'âge 2 : change deux Matériaux avancés en une Masse orbitale, lance le Module de station.", "lex-pas-de-tir"),
            new("Ravitaillement", "Lancé du Centre spatial vers l'orbite, ou du Dock vers le système : la Nourriture et d'autres stocks deviennent un ouvrier et un stock à l'arrivée.", "lex-module"),
            new("Module de station", "Produit au Pas de tir quand l'orbite est perdue : il y rend un Dock.", "lex-module"),
            new("Capsule de retour", "Produite au Dock quand la Terre est perdue : un chantier de Centre de gouvernement et trois ouvriers.", "lex-capsule"),
            new("Constellation", "Un satellite lancé quand on tient l'orbite y devient une Constellation, qui dévoile un morceau de la Terre.", "lex-constellation"),
            new("Débris", "Ce que laisse un vaisseau détruit : un champ qui abîme ceux qui le traversent, puis se dissipe.", "lex-debris"),
            new("Génie", "Une figure inspirée d'une personne réelle, accueillie une fois sa jauge pleine : des bonus pour toute la partie.", "lex-genie"),
            new("Cohésion", "L'humeur de votre pays, de 0 à 100 : bonus au-dessus de 70, grèves sous 30, émeutes sous 15.", "lex-cohesion"),
            new("Climat", "Le réchauffement que tous partagent : chaque palier franchi coûte des récoltes ou des bâtiments à chacun.", "lex-climat"),
            new("Vertueux ou prédateur", "Les deux voies des décrets et des améliorations : le gain tout de suite, ou la solidité ensuite.", "lex-ethique"),
            new("Indice Kardashev", $"L'énergie de votre civilisation sur l'échelle de Kardashev : 0,80 demande {rules.RequiredMegawatts} MW.", "lex-kardashev"),
            new("Calcul", "Produit par les Centres de données, et dans le système par les Substrats : il paie les Torpilleurs, les Nuées, les améliorations et les merveilles.", null, GameContent.DataCenterKey),
            new("Matériaux avancés", "Récoltés sur les astéroïdes métalliques de l'orbite et dans le système par les Essaims, fabriqués sur Terre par la Nanofabrique, ou tirés du Flux par la Fonderie solaire.", null, GameContent.SolarFoundryKey),
            new("Masse orbitale", "Récoltée sur les astéroïdes de l'orbite par les Cargos, ou envoyée de la Terre : la matière des vaisseaux et des Docks.", "lex-materiaux-avances"),
            new("Hélium-3", "Récolté sur le régolithe lunaire et autour des géantes gazeuses : le combustible de l'Étoile captive, des Frégates et des Remorqueurs.", "lex-helium3"),
            new("Étoile captive", "La centrale à fusion de l'âge 2 : pleine puissance en brûlant de l'Hélium-3, moitié sans.", null, GameContent.CaptiveStarKey),
            new("Centre de recyclage", "Bâtiment d'âge 1 : change le plus gros de vos stocks de Nourriture ou de Crédits en Matériaux, quand les gisements s'épuisent.", null, GameContent.RecyclingKey),
            new("Nanofabrique", "Bâtiment terrestre d'âge 2 : change les Crédits en Matériaux avancés.", null, GameContent.NanofactoryKey),
            new("Centre de données", "Bâtiment terrestre, dès l'âge 1 : produit le Calcul du Programme d'IA (et de l'orbite), consomme beaucoup d'énergie et réchauffe un peu le Climat. Ses technologies : le choix entre IA alignée et IA débridée.", null, GameContent.DataCenterKey),
            new("Programme d'IA", $"Bouton « Programme d'IA » à gauche : il dépense le Calcul de vos Centres de données. Niveaux : {string.Join(", ", Content.Ai.Levels.Select(l => $"{l.Name} ({l.Threshold})"))} de capacité. Agents : les ouvriers inactifs se remettent seuls au travail.", null, GameContent.DataCenterKey),
            new("Alignement", $"La part du Calcul mise dans la sûreté de votre IA, de 0 à 100. Sous {Content.Ai.ConcernBelow}, dès le niveau Agents, la population la craint et la Cohésion baisse ; la superintelligence alignée ne conseille qu'au-dessus de {Content.Ai.BenevolentAlignment}.", null, GameContent.DataCenterKey),
            new("IA alignée ou débridée", "Le choix du niveau IA générale, au Centre de données. Alignée : l'alignement pèse double, conseiller bienveillant à la superintelligence. Débridée : capacité +50 %, unités autonomes +15 % de dégâts, Cohésion en baisse, et un risque de dérive.", null, GameContent.DataCenterKey),
            new("Dérive de l'IA", $"Seule une IA débridée y est exposée. Tant que son Alignement reste sous {Content.Ai.DriftSafeAlignment} et qu'un Centre de données la fait tourner, un risque monte chaque seconde, sans hasard, {Content.Ai.DriftSuperMultiplier} fois plus vite pour une superintelligence ; une alerte prévient à {Content.Ai.DriftRiskWarning / 100} %. À 100 %, l'IA s'échappe : {Content.Ai.DriftTakenPercent} % de vos unités autonomes passent à l'IA rebelle (vert acide), et {Content.Ai.DriftSwarmsPerCentre} Essaims sortent de chacun de vos Centres de données (au plus {Content.Ai.DriftCentres}), plus {Content.Ai.DriftRobotsPerSuperCentre} Robot par Centre pour une superintelligence. Elle attaque tout le monde, son créateur d'abord. Parades : remonter l'alignement, détruire ses Centres de données (Suppr), le brouillage des Batteries antiaériennes.", null, GameContent.DataCenterKey),
            new("Brouillage", $"La Batterie antiaérienne brouille les unités autonomes ennemies à {Content.Units[GameContent.AntiAirKey].JamRadiusTiles} cases : un Essaim perd {Content.Ai.JamCrashPercentPerSecond} % de sa vie par seconde, un Robot ne tire plus qu'à {Content.Ai.JamDamagePercent} %.", null, GameContent.AntiAirKey),
            new("Bouclier d'arrivée", $"{shield} secondes d'invulnérabilité pour l'ancre ou le chantier qui arrive sur une carte perdue ; les ouvriers ne sont pas protégés.", "lex-bouclier"),
            new("Plateforme de défense", "Tourelle orbitale bâtie par les Cargos : sa portée dépasse celle de tous les vaisseaux.", "unit-defense_platform"),
            new("Flux", "La lumière du Soleil captée par vos Segments et votre Forge : la monnaie du système solaire. Rien d'autre n'en produit.", null, GameContent.SwarmSegmentKey),
            new("Segment d'essaim", $"Collecteur de Dyson posé dans le disque de captage : jusqu'à {segment.FluxPerMinute * Content.SegmentNearYieldPercent / 100} Flux par minute près du Soleil et {SystemsInfo.SunPercentPerSegment} % du Soleil. Fragile.", "lex-segment"),
            new("Part du Soleil", $"« Soleil capté » en haut de l'écran : {SystemsInfo.SunPercentPerSegment} % par Segment debout. Elle porte l'indice Kardashev au-delà du type I.", "lex-soleil"),
            new("Disque de captage", "Le disque autour du Soleil où se posent Segments et Grand Faisceau, à qui veut : plus près du Soleil, plus de Flux.", "lex-anneau"),
            new("Forge stellaire", "L'ancre du système : elle forme les Essaims et la Navette de retour. La dernière perdue, le système est perdu.", "lex-forge"),
            new("Essaim de construction", "L'ouvrier du système : il récolte la ceinture, les planètes et les géantes, et bâtit Segments et bâtiments.", "lex-essaim"),
            new("Substrat de calcul", "Bâtiment du système : change le Flux en Calcul, sans passer par l'énergie de la Terre.", null, GameContent.ComputeSubstrateKey),
            new("Lance-faisceau", $"Tourelle du système qui tire plus loin que tout vaisseau ; chaque tir coûte {lance.FluxPerShot} Flux.", "lex-lance"),
            new("Grand Faisceau", $"La merveille de l'âge 3 : {Content.GreatBeamSegments} Segments pour la poser, un délai laissé aux adversaires, {Minutes(Content.GreatBeamCountdownTicks)} de décompte, et la sonde part : victoire.", "lex-faisceau"),
            new(Content.Techs[GameContent.LightCurtainKey].Name, "Amélioration prédatrice du Segment : plus de Flux pour vous, de l'ombre sur les Segments de tous les autres.",
                Diagram: size => GuideVisuals.ShadeTile(Content, size)),
            new("Graine d'essaim", "Produite au Dock quand le système est perdu : elle y rend une Forge, deux Essaims et un stock.", "lex-graine"),
            new("Navette de retour", "Produite à la Forge quand l'orbite est perdue : elle y rend un Dock, payée en Flux seulement.", "lex-navette"),
        ];
    }

    public const int LexiconPerPage = 8;

    private static GuidePage[] LexiconPages()
    {
        var all = Lexicon();
        int pages = (all.Count + LexiconPerPage - 1) / LexiconPerPage;
        return Enumerable.Range(0, pages).Select(i =>
        {
            var slice = all.Skip(i * LexiconPerPage).Take(LexiconPerPage).ToList();
            return new GuidePage($"lexique-{i + 1}", $"Lexique ({i + 1} / {pages})", [], a => GuideVisuals.Lexicon(a, slice, Content));
        }).ToArray();
    }
}
