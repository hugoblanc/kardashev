using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui.Guide;

/// <summary>One page of the guide: a title, a picture or a diagram, three lines at most.</summary>
public sealed record GuidePage(string Key, string Title, string[] Lines, Func<GuideArt, Control> Visual);

public sealed record GuideChapter(string Key, string Title, IReadOnlyList<GuidePage> Pages);

/// <summary>A word of the game, its picture (or the building whose flow it draws) and one sentence.</summary>
public sealed record LexiconEntry(string Term, string Sentence, string? Image = null, string? FlowBuilding = null);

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

    private static string Minutes(int ticks) => $"{ticks / Simulation.TicksPerSecond / 60} minutes";

    private static GuideChapter[] Build()
    {
        var rules = Content.Rules;
        var petal = Content.Buildings[GameContent.PetalKey];
        string petalTime = Minutes(Content.PetalCountdownTicks);
        string projectTime = Minutes(rules.PlanetaryTicks);
        int shield = Simulation.ArrivalShieldTicks / Simulation.TicksPerSecond;
        string Row(int first) => string.Join(" ", Enumerable.Range(first, CommandGrid.Columns).Select(CommandGrid.Label));
        string orders = string.Join(" ", Enumerable.Range(CommandGrid.OrdersRow, CommandGrid.RepairSlot - CommandGrid.OrdersRow + 1).Select(CommandGrid.Label));

        var conquest = new GuidePage("conquete", "Battre un pays sur toutes ses cartes",
        [
            "Un pays tient une carte tant qu'il y garde son ancre : le Centre de gouvernement sur Terre, un Dock orbital en orbite.",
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
                    "Chaque âge ouvre une nouvelle carte : la Terre, puis l'orbite ; le système solaire et la galaxie viendront ensuite.",
                    "Les cartes déjà ouvertes restent vivantes : on y construit et on s'y bat toujours.",
                ], GuideVisuals.Ladder),
            ]),
            new("gagner", "Comment gagner",
            [
                new("gagner", "Quatre façons de finir une partie",
                [
                    "Le Projet planétaire et le Pétale préviennent tous les joueurs : l'adversaire a le temps de venir les détruire.",
                ], a => GuideVisuals.Cards(a,
                [
                    ("gagner-projet", "Projet planétaire", $"Partie limitée à l'âge 1 : lancez-le au Centre spatial et tenez {projectTime}. Âge 2 ouvert : il ouvre l'orbite au lieu de gagner."),
                    ("gagner-petale", "Premier Pétale", $"Âge 2 : vos Cargos le bâtissent sur L1. S'il reste debout {petalTime}, vous gagnez."),
                    ("gagner-conquete", "Conquête", "Détruisez l'ancre de chaque adversaire sur chacune de ses cartes : Centre de gouvernement, Dock orbital."),
                    ("gagner-abandon", "Abandon", "Un adversaire qui abandonne a perdu. « Abandonner », en haut à droite, demande deux clics."),
                ])),
                new("petale", "Le Premier Pétale",
                [
                    "La première voile d'un essaim de Dyson, le nuage de capteurs qui finira par entourer le Soleil.",
                    $"Vos Cargos le bâtissent sur votre emplacement de L1, pour {Texts.CostText(petal.Cost)}.",
                    $"Achevé, il lance un décompte de {petalTime} vu de tous : défendez-le ; détruit, il est à refaire au prix plein.",
                ], a => GuideVisuals.Picture(a, "petale")),
                conquest,
            ]),
            new("age1", "Âge 1",
            [
                new("ressources", "Ouvriers et ressources",
                [
                    "Les ouvriers récoltent la Nourriture (fermes) et les Matériaux (forêts, gisements), et les déposent au Centre de gouvernement, à une Ferme ou à une Mine.",
                    "Les Crédits viennent du Centre de gouvernement, des Centres d'affaires et des décrets ; l'Énergie (MW), des centrales.",
                    "Un déficit d'énergie ralentit production, recherche et revenus. Touche . (point) : ouvrier inactif suivant.",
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
                    "Clic droit sur un ennemi : attaquer. A puis clic : attaque-déplacement, on tire sur tout ce qu'on croise.",
                    "Chaque type d'unité en bat un autre : voir « Qui bat qui ».",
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
                    "À +1,5, +2 et +2,5 °C : récoltes en baisse, puis inondations qui détruisent des bâtiments, puis sécheresses.",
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
                new("qui-bat-qui-orbite", "Qui bat qui en orbite",
                [
                    "Même lecture en orbite : chaque flèche est un bonus de dégâts.",
                    "L'infobulle de chaque unité rappelle contre quoi elle est forte et faible.",
                ], a => GuideVisuals.OrbitMatchups(a, Content)),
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
                    "Le Dock orbital est votre ancre en orbite : il produit Cargos et vaisseaux et reçoit ce qu'ils récoltent.",
                    "Les Cargos sont les ouvriers de l'orbite : ils récoltent astéroïdes et régolithe lunaire, et bâtissent.",
                    "Perdre son dernier Dock fait perdre l'orbite et tout ce qu'on y avait.",
                ], a => GuideVisuals.Picture(a, "dock")),
                new("ressources2", "Les ressources de l'âge 2",
                [
                    "Sur Terre, les bâtiments d'âge 2 transforment vos stocks ; en orbite, les Cargos récoltent.",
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
                    "Réunissez le coût, puis cliquez la carte « Prochaine étape » : vos Cargos partent bâtir sur L1.",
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
        return
        [
            new("Premier Pétale", $"La première voile d'un essaim de Dyson : {Minutes(Content.PetalCountdownTicks)} sur pied et vous gagnez.", "lex-petale"),
            new("L1", "Point d'équilibre entre la Terre et la Lune, au milieu de l'orbite : on y bâtit les Pétales.", "lex-l1"),
            new("Dock orbital", "L'ancre de l'orbite : il produit Cargos et vaisseaux. Le dernier perdu, l'orbite est perdue.", "lex-dock"),
            new("Cargo", "L'ouvrier de l'orbite : il récolte, bâtit, et livre au Dock.", "lex-cargo"),
            new("Pas de tir", "Bâtiment terrestre d'âge 2 : change les Matériaux avancés en Masse orbitale, lance le Module de station.", "lex-pas-de-tir"),
            new("Module de station", "Produit au Pas de tir quand l'orbite est perdue : il y rend un Dock.", "lex-module"),
            new("Capsule de retour", "Produite au Dock quand la Terre est perdue : un chantier de Centre de gouvernement et trois ouvriers.", "lex-capsule"),
            new("Constellation", "Un satellite lancé quand on tient l'orbite y devient une Constellation, qui dévoile un morceau de la Terre.", "lex-constellation"),
            new("Débris", "Ce que laisse un vaisseau détruit : un champ qui abîme ceux qui le traversent, puis se dissipe.", "lex-debris"),
            new("Génie", "Une figure inspirée d'une personne réelle, accueillie une fois sa jauge pleine : des bonus pour toute la partie.", "lex-genie"),
            new("Cohésion", "L'humeur de votre pays, de 0 à 100 : bonus au-dessus de 70, grèves sous 30, émeutes sous 15.", "lex-cohesion"),
            new("Climat", "Le réchauffement que tous partagent : chaque palier franchi coûte des récoltes ou des bâtiments à chacun.", "lex-climat"),
            new("Vertueux ou prédateur", "Les deux voies des décrets et des améliorations : le gain tout de suite, ou la solidité ensuite.", "lex-ethique"),
            new("Indice Kardashev", $"L'énergie de votre civilisation sur l'échelle de Kardashev : 0,80 demande {rules.RequiredMegawatts} MW.", "lex-kardashev"),
            new("Calcul", "Produit par les Datacités : il paie les Torpilleurs, les améliorations d'âge 2 et le Pétale.", null, GameContent.DatacityKey),
            new("Matériaux avancés", "Récoltés sur les astéroïdes par les Cargos, ou fabriqués sur Terre par la Nanofabrique.", "lex-materiaux-avances"),
            new("Masse orbitale", "Ce que la Terre envoie en orbite par le Pas de tir : la matière des vaisseaux et des Docks.", null, GameContent.LaunchPadKey),
            new("Hélium-3", "Récolté sur le régolithe lunaire : le combustible de l'Étoile captive et de la Capsule de retour.", "lex-helium3"),
            new("Étoile captive", "La centrale à fusion de l'âge 2 : pleine puissance en brûlant de l'Hélium-3, moitié sans.", null, GameContent.CaptiveStarKey),
            new("Centre de recyclage", "Bâtiment d'âge 1 : change le plus gros de vos stocks de Nourriture ou de Crédits en Matériaux, quand les gisements s'épuisent.", null, GameContent.RecyclingKey),
            new("Nanofabrique", "Bâtiment terrestre d'âge 2 : change les Crédits en Matériaux avancés.", null, GameContent.NanofactoryKey),
            new("Datacité", "Bâtiment terrestre d'âge 2 : produit du Calcul, consomme beaucoup d'énergie et réchauffe un peu le Climat.", null, GameContent.DatacityKey),
            new("Bouclier d'arrivée", $"{shield} secondes d'invulnérabilité pour le Dock du Module et le chantier de la Capsule ; les ouvriers ne sont pas protégés.", "lex-bouclier"),
            new("Plateforme de défense", "Tourelle orbitale bâtie par les Cargos : sa portée dépasse celle de tous les vaisseaux.", "unit-defense_platform"),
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
