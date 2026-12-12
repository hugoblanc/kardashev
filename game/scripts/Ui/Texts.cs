using System.Collections.Generic;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>Player-facing French texts that are not in the game content.</summary>
public static class Texts
{
    public static string Nation(string key) => key == "sandbox" ? "Joueur" : NationCatalog.Name(key);

    /// <summary>
    /// How a player is named to <paramref name="viewer"/>: "Vous", or the nation, numbered by seat
    /// when the nation appears twice (two Chinas in a 4-player match).
    /// </summary>
    /// <summary>A short duration: "45 s", "4 min 05 s".</summary>
    public static string Duration(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min {seconds % 60:00} s";

    /// <summary>The rogue AI born of a player (Simulation.AiDrift.cs), named after its creator.</summary>
    public static string RogueName(Kardashev.Sim.Simulation sim, int owner, int viewer)
    {
        int creator = Kardashev.Sim.Simulation.RogueCreator(owner);
        return creator == viewer ? "votre IA rebelle" : $"IA rebelle ({PlayerName(sim, creator, viewer)})";
    }

    public static string PlayerName(Kardashev.Sim.Simulation sim, int player, int viewer)
    {
        if (player == viewer) return "Vous";
        var nation = sim.Players[player].Nation;
        int same = 0;
        foreach (var p in sim.Players) if (p.Nation == nation) same++;
        return same > 1 ? $"{Nation(nation)} {player + 1}" : Nation(nation);
    }

    /// <summary>Name on the end screen: the local player keeps the bare nation name, the others are numbered when nations repeat.</summary>
    public static string SeatName(Kardashev.Sim.Simulation sim, int player, int local) =>
        player == local ? Nation(sim.Players[player].Nation) : PlayerName(sim, player, -1);

    /// <summary>
    /// The role of a unit, building or deposit in one or two sentences, or null. Figures that the balance may move (a
    /// countdown, a share of the Sun, a price per shot, a speed bonus) are read from <paramref name="content"/>.
    /// </summary>
    public static string? BlurbOf(GameContent content, string key) => key switch
    {
        GameContent.PetalKey when content.Buildings.Contains(key) =>
            $"Premier collecteur de Dyson, bâti sur L1. S'il tient {SystemsInfo.Duration(content.PetalCountdownTicks)} : la victoire, ou le système solaire à l'âge 3.",
        GameContent.SwarmSegmentKey =>
            $"Collecteur de Dyson, dans le disque de captage : du Flux en continu, plus près du Soleil plus de Flux, et {SystemsInfo.SunPercentPerSegment} % du Soleil capté. Fragile.",
        GameContent.GreatBeamKey when content.Buildings.Contains(key) =>
            $"Merveille de l'âge 3 : un laser pousse une sonde vers une étoile. Achevé, il attend les adversaires puis gagne en {SystemsInfo.Duration(content.GreatBeamCountdownTicks)}.",
        GameContent.LayeredBrainKey when content.Buildings.Contains(key) =>
            $"Merveille de l'âge 4, dans le disque d'une étoile tenue hors des zones de départ. Achevé, il attend les adversaires puis gagne en {SystemsInfo.Duration(content.LayeredBrainCountdownTicks)} : la transcendance.",
        GameContent.BeamLanceKey when content.Buildings.Contains(key) =>
            $"Tourelle à très longue portée, plus que tous les vaisseaux. Chaque tir coûte {content.Buildings[key].FluxPerShot} Flux : sans Flux, elle se tait.",
        GameContent.WallKey when content.Buildings.Contains(key) =>
            "Glissez de case en case pour tracer une ligne : les ouvriers choisis se la partagent.\n"
            + "Les ennemis doivent l'abattre pour passer. Solide contre les fusils, fragile face à l'artillerie.",
        GameContent.GateKey when content.Buildings.Contains(key) =>
            "S'ouvre d'elle-même devant vos unités et celles de vos alliés, se referme derrière elles.\n"
            + "Un ennemi peut s'y glisser tant qu'elle est ouverte. Se pose sur un de vos murs, qu'elle remplace.",
        GameContent.TowerKey when content.Buildings.Contains(key) =>
            $"Portée {GameContent.TowerRangeTiles} : contre l'infanterie, les éclaireurs et les drones.\n"
            + "Craint l'artillerie, qui la brise de plus loin, et les blindés en nombre.\n"
            + $"Abrite {content.Buildings[key].GarrisonSlots} ouvriers ou fantassins (+{content.Buildings[key].GarrisonShotDamage} à ses tirs chacun). {GameContent.MaxTowers} au plus.",
        GameContent.SolarSailKey when content.Units.Contains(key) =>
            $"Pillard poussé par la lumière : {content.Units[key].FastNearHubPercent} % plus rapide près du Soleil, chasse les Essaims et rase les Segments fragiles. Perd contre tout vaisseau de guerre.",
        // A nation's unit says its own role (UnitDef.Description, from its civilisation's file).
        _ when content.Units.Contains(key) && content.Units[key].Description.Length > 0 => content.Units[key].Description,
        _ => Blurb.GetValueOrDefault(key),
    };

    private static readonly Dictionary<string, string> Blurb = new()
    {
        ["hq"] = "Siège du pouvoir. Forme les ouvriers, reçoit nourriture et matériaux. Le perdre, c'est perdre la partie.",
        ["housing"] = "Loge 10 habitants de plus.",
        ["farm"] = "Source de nourriture inépuisable, 3 ouvriers à la fois.",
        ["mine"] = "Dépôt de matériaux à placer près des gisements et des forêts.",
        ["thermal"] = "Beaucoup d'énergie, bon marché, mais brûle du combustible payé en Crédits et réchauffe le climat.",
        ["solar"] = "Énergie propre, plus chère et moins puissante.",
        ["business"] = "Produit des Crédits en continu, consomme de l'énergie.",
        ["barracks"] = "Forme fantassins, tireurs d'élite et infirmiers.",
        ["factory"] = "Forme blindés, drones, artillerie, éclaireurs et batteries antiaériennes ; avec le Programme d'IA, essaims autonomes et robots de combat.",
        ["spaceport"] = "Première étape vers l'âge planétaire : lancements de satellites et Projet planétaire.",
        ["fusion"] = "Énorme production d'énergie propre, sans combustible ni CO2.",
        ["nuclear_plant"] = "Énergie dense et propre, sans CO2 : chère à bâtir, un peu de combustible payé en Crédits. Une cible de choix pour un raid.",
        ["recycling"] = "Quand les gisements s'épuisent : votre Nourriture ou vos Crédits deviennent des Matériaux, sans ouvrier.",
        ["worker"] = "Récolte, construit et répare.",
        ["infantry"] = "Polyvalent, efficace contre les drones.",
        ["tank"] = "Lourd, écrase l'infanterie.",
        ["drone"] = "Rapide, vole au-dessus des obstacles, chasse les blindés.",
        ["artillery"] = "Très longue portée, détruit les bâtiments. Ses obus frappent une zone : ils écrasent une armée groupée et manquent ce qui bouge. Ne tire pas à moins de 3 cases, ni sur les drones.",
        ["sniper"] = "Longue portée, abat les fantassins avant qu'ils approchent. Fragile.",
        ["medic"] = "Sans arme. Soigne les fantassins, tireurs et infirmiers blessés autour de lui et reste en retrait du combat.",
        ["recon"] = "Le plus rapide au sol : harcèle les ouvriers, chasse l'artillerie et les tireurs. Perd les combats francs.",
        ["antiair"] = "Abat les drones de loin. Presque inoffensif contre le reste. Brouille les unités autonomes à 6 cases : les essaims tombent, les robots tirent mal.",
        // The AI's units (GameContent.ArtificialIntelligence.cs).
        ["autonomous_swarm"] = "Drones autonomes, sans pilote : harcèlent ouvriers, tireurs d'élite, drones et artillerie. Les fantassins, les éclaireurs et surtout le brouillage d'une batterie antiaérienne les abattent.",
        ["combat_robot"] = "Machine de guerre sans moral ni infirmier, que les ouvriers réparent : broie l'infanterie et tient tête aux blindés. Les drones d'attaque la chassent ; une batterie antiaérienne la brouille.",
        // Age 2: the orbit and the ways back to a lost map.
        ["launch_pad"] = "Change deux matériaux avancés en une masse orbitale : cher, les astéroïdes de l'orbite en donnent pour rien. Lance aussi le Module de station si vous avez perdu l'orbite.",
        ["nanofactory"] = "Change les Crédits en matériaux avancés, sans arrêt tant que les Crédits suffisent : la base de l'économie de l'âge 2.",
        ["datacenter"] = "Produit le Calcul dès l'âge 1 : il nourrit le Programme d'IA (bouton à gauche), puis paie le Premier Pétale, les Torpilleurs et des améliorations de l'âge 2.",
        ["captive_star"] = "Centrale à fusion géante : brûle l'Hélium-3 rapporté de la Lune, et ne donne que la moitié de ses MW sans lui.",
        ["orbital_dock"] = "Ancre armée de l'orbite : forme Cargos et vaisseaux, reçoit les matériaux. Tant qu'il tient, vous tenez l'orbite.",
        ["cargo"] = "Récolte la masse orbitale des astéroïdes, les matériaux avancés des astéroïdes métalliques et l'Hélium-3 du régolithe ; construit en orbite. Sans arme.",
        ["orbital_probe"] = "Éclaireur de l'orbite : rapide, voit loin, ne coûte presque rien. Sans arme : trouve les gisements et les Docks adverses.",
        ["fighter"] = "Rapide et léger : chasse les Cargos et les Torpilleurs.",
        ["frigate"] = "Lente et blindée, portée moyenne : ses lasers déchirent les Chasseurs.",
        ["torpedo"] = "Longue portée, lent : brise les Frégates et les bâtiments de l'orbite, rate les Chasseurs. Coûte du Calcul.",
        ["defense_platform"] = "Tourelle laser bâtie par les Cargos : sa portée dépasse celle de tous les vaisseaux.",
        ["constellation"] = "Satellites mis en orbite par un lancement. Immobile : une cible à défendre.",
        ["station_module"] = "Lancé depuis le Pas de tir : rend un Dock orbital achevé si vous avez perdu l'orbite.",
        ["return_capsule"] = "Lancée depuis le Dock : pose un chantier de Centre de gouvernement et trois ouvriers si vous avez perdu la Terre.",
        ["regolith"] = "Régolithe lunaire : l'Hélium-3 que récoltent les Cargos.",
        ["asteroid"] = "Astéroïde : masse orbitale à récolter par les Cargos.",
        // Lot E2: what each map gathers, its housing, and the supplies from one map to the next.
        ["metal_asteroid"] = "Astéroïde métallique, vers le globe : les seuls matériaux avancés de l'orbite. Rare et disputé.",
        ["metal_core"] = "Noyau métallique, dans les trouées entre les secteurs : le gisement de matériaux avancés le plus riche du système. Disputé.",
        ["orbital_habitat"] = "Loge 20 de population en orbite, deux fois un Dock, pour bien moins cher.",
        ["solar_habitat"] = "Loge 20 de population dans le système, deux fois une Forge, pour bien moins cher.",
        ["solar_foundry"] = "Change le Flux en matériaux avancés, trois pour un : moins bien qu'un gisement, mais le Flux ne dort plus.",
        ["orbit_supply"] = "Lancé depuis le Centre spatial : la Nourriture et les Crédits de la Terre deviennent un Cargo et 150 de masse orbitale au Dock.",
        ["solar_supply"] = "Lancé depuis le Dock : de la Nourriture et de la masse orbitale deviennent un Essaim et 150 matériaux avancés à la Forge.",
        // Age 3: the solar system and the ways back to it.
        ["stellar_forge"] = "Ancre armée du système : forme les Essaims et reçoit leurs récoltes. Tant qu'elle tient, vous tenez le système.",
        ["construction_swarm"] = "Récolte la ceinture, les planètes et les géantes, bâtit les Segments et les bâtiments du système. Sans arme.",
        ["solar_probe"] = "Éclaireur du système : rapide, voit loin, ne coûte presque rien. Sans arme : trouve les planètes, les gisements et les Forges adverses.",
        ["swarm_seed"] = "Lancée depuis le Dock : rend une Forge stellaire, deux Essaims et un stock si vous avez perdu le système.",
        ["return_shuttle"] = "Lancée depuis la Forge stellaire : rend un Dock orbital achevé si vous avez perdu l'orbite.",
        // Age 3: the war in the system (lot 6b).
        ["stellar_yard"] = "Forme les vaisseaux de guerre du système : Corvettes, Nuées, Frégates, Voiles et Remorqueurs.",
        ["corvette"] = "Rapide et légère : balaie les Nuées de drones et rattrape les Remorqueurs. Laissez-en dans le disque de captage contre les Voiles.",
        ["drone_swarm"] = "Des milliers de drones en une seule unité : submerge les Frégates, mais rate les Corvettes. Coûte du Calcul.",
        ["stellar_frigate"] = "Ligne de bataille au bouclier de glace : encaisse et brûle les Corvettes. Coûte de l'Hélium-3.",
        ["tug"] = "Lent, lance des astéroïdes de loin : abat les Forges et les bâtiments, sans défense contre les Corvettes.",
        // Age 4: the ways to and from the galaxy (lot 4 of plan-technique-age4.md).
        ["galactic_seed"] = "Lancée depuis la Forge stellaire : rend une Citadelle, deux Réplicateurs et un stock si vous avez perdu la galaxie.",
        ["galactic_return"] = "Lancé depuis la Citadelle, payé en Flux seul : rend une Forge stellaire, un Essaim et 150 matériaux avancés si vous avez perdu le système.",
        ["galactic_supply"] = "Lancé depuis la Forge : des matériaux avancés et de l'Hélium-3 deviennent deux Réplicateurs et 80 Matière exotique à la Citadelle.",
        // Age 4: the galaxy's economy (lot 6a).
        ["exotic_refinery"] = "Dépôt de la Matière exotique : posez-la près d'une étoile morte ou du disque d'accrétion, vos Réplicateurs y déposent sans aller jusqu'à la Citadelle.",
        ["condenser"] = "Change le Flux en trop en Matière exotique, dix pour un : moins bien qu'un gisement, mais jamais à sec. Deux au plus.",
        ["galactic_habitat"] = "Loge 20 de population dans la galaxie, deux fois une Citadelle.",
        // Age 4: the war in the galaxy (lot 6b).
        ["galactic_yard"] = "Forme les vaisseaux de guerre de la galaxie : Sentinelles, Brise-coques, Vaisseaux-mondes et Lanceurs.",
        ["bastion"] = "Tourelle de la galaxie : tire plus loin que tous les vaisseaux, sauf le Lanceur relativiste.",
        ["sentinel"] = "Légère et rapide : chasse les Brise-coques, les Lanceurs et les Réplicateurs, mais fond sous les canons d'un Vaisseau-monde.",
        ["hull_breaker"] = "Torpilles à singularité : brise les Vaisseaux-mondes, mais trop lent pour viser une Sentinelle.",
        ["world_ship"] = "Ligne de bataille : lent, encaisse et brûle les Sentinelles, mais cède aux torpilles des Brise-coques.",
        ["relativistic_launcher"] = "Tire de plus loin que le Bastion et la Citadelle : c'est lui qui abat une base. Sans défense contre les Sentinelles.",
        // Age 4: the Portals (lot 6d).
        ["portal"] = "Relié à vos autres Portails : un ordre lointain y passe tout seul quand c'est plus court. Six au plus.",
    };

    /// <summary>A map's name where room is short (end screen columns): "Orbite" for "Orbite terrestre".</summary>
    public static string ShortMapName(TheatreDef map) => map.Key switch
    {
        GameContent.OrbitTheatre => "Orbite",
        GameContent.SolarTheatre => "Système",
        GameContent.GalaxyTheatre => "Galaxie",
        _ => map.Name,
    };

    /// <summary>A map in a sentence: "la Terre", "l'orbite", "le système solaire", "le bras galactique".</summary>
    public static string MapWithArticle(TheatreDef map) => map.Key switch
    {
        GameContent.GroundTheatre => "la Terre",
        GameContent.OrbitTheatre => "l'orbite",
        GameContent.SolarTheatre => "le système solaire",
        GameContent.GalaxyTheatre => "le bras galactique",
        _ => map.Name,
    };

    public static string Order(Entity e) => e.Order switch
    {
        OrderKind.Idle => "Au repos",
        OrderKind.Move => "En déplacement",
        OrderKind.AttackMove => "Attaque-déplacement",
        OrderKind.Attack => "Au combat",
        OrderKind.Gather => "Récolte",
        OrderKind.ReturnCargo => "Rapporte sa cargaison",
        OrderKind.Build => "Construction",
        OrderKind.Patrol => "En patrouille",
        OrderKind.Repair => "Réparation",
        OrderKind.Ruin => "Vers une ruine",
        OrderKind.Garrison => "Court se mettre à l'abri",
        _ => "",
    };

    public static string Resource(ResourceKind k) => StockStyle.Lower(k);

    /// <summary>A number the French way: 0,6 rather than 0.6.</summary>
    public static string Number(double v, string format = "0.#") =>
        v.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

    public static string Signed(double v) => System.Math.Abs(v) < 0.05 ? "0" : (v > 0 ? "+" : "-") + Number(System.Math.Abs(v));

    /// <summary>A whole amount with French thousands: 2 500 (non-breaking space, never split across lines).</summary>
    public static string Count(double v) =>
        System.Math.Round(v).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", "\u00A0");

    public static string CostText(Cost c)
    {
        var parts = new List<string>();
        foreach (var k in Cost.Kinds)
            if (c[k] > 0) parts.Add($"{Count(c[k])} {StockStyle.Lower(k)}");
        return parts.Count == 0 ? "Gratuit" : string.Join(", ", parts);
    }

    /// <summary>The sentence with its first letter in capitals: "il manque..." starts a line.</summary>
    public static string Capitalized(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
