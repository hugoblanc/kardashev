using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>Names and tooltips of the Earth's map types, shared by the solo menu, the network menu and the lobby summary.</summary>
public static class MapTypeNames
{
    public static readonly (MapType Type, string Name, string Tip)[] All =
    [
        (MapType.Continent, "Continent", "Terre tempérée ouverte, quelques lacs et affleurements rocheux. Plate."),
        (MapType.Lakes, "Lacs", "Un grand lac central et beaucoup de petits : il faut les contourner. Plate."),
        (MapType.Highlands, "Montagnes et cols", "Une crête entre chaque base voisine, franchie par un col : on tire mieux d'en haut, et une crête cache ce qu'il y a derrière."),
        (MapType.Desert, "Désert", "Dunes, mesas riches en métal qu'on prend par une rampe, oasis boisées. Des tempêtes de sable tournent autour du centre : on n'y voit qu'à trois cases."),
        (MapType.Tundra, "Toundra", "Conifères et lacs qui gèlent l'hiver : la glace ouvre des raccourcis, le dégel renvoie à la nage ceux qui y traînent. À +2 °C de réchauffement, plus d'hiver."),
        (MapType.Jungle, "Jungle", "Forêt dense coupée de rivières qu'on ne passe qu'aux gués, où l'on avance et tire mal."),
        (MapType.Savanna, "Savane", "Plaine ouverte et un plateau central riche en métal, qu'on tient d'en haut."),
        (MapType.Archipelago, "Archipel", "Une île par base, reliées par des bancs de sable à gué : chaque passage est un goulet."),
        (MapType.Pangaea, "Pangée", "Un supercontinent qui mêle désert, jungle, savane et toundra, avec des rivières et un lac qui gèle."),
    ];

    public static string Name(MapType type)
    {
        foreach (var t in All) if (t.Type == type) return t.Name;
        return type.ToString();
    }

    /// <summary>Name of the "Aléatoire" choice of the menus, which draws one of <see cref="All"/> at launch.</summary>
    public const string RandomName = "Aléatoire";
    public const string RandomLine = "Un des neuf types, tiré au sort à partir de la graine au lancement de la partie.";

    /// <summary>What makes the type different, in one short line under its picture in the map picker.</summary>
    public static string Line(MapType type) => type switch
    {
        MapType.Continent => "Terre tempérée ouverte, quelques lacs et rochers : la carte classique.",
        MapType.Lakes => "Un grand lac central et beaucoup de petits, qu'il faut contourner.",
        MapType.Highlands => "Des crêtes franchies par des cols : avantage à qui tient les hauteurs.",
        MapType.Desert => "Mesas riches en métal, oasis, tempêtes de sable qui aveuglent.",
        MapType.Tundra => "Des lacs qui gèlent l'hiver et ouvrent des raccourcis, jusqu'au dégel.",
        MapType.Jungle => "Forêt dense et rivières qu'on ne passe qu'aux gués.",
        MapType.Savanna => "Plaine ouverte autour d'un plateau central riche en métal.",
        MapType.Archipelago => "Une île par base, reliées par des bancs de sable à gué.",
        MapType.Pangaea => "Tous les climats sur un même continent, rivières et lac qui gèle.",
        _ => "",
    };

    /// <summary>File name of the type's picture in game/assets/ui/maps, as --map spells it.</summary>
    public static string Key(MapType type) => type.ToString().ToLowerInvariant();

    /// <summary>
    /// The type "Aléatoire" stands for, drawn from the seed: the same seed always gives the same type, on every machine.
    /// Only the solo launcher and the network host call it; the guests receive the type drawn in the match setup.
    /// A SplitMix64 step, so that neighbouring seeds do not give neighbouring types.
    /// </summary>
    public static MapType Draw(ulong seed)
    {
        ulong z = seed + 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        // The enum's order, not the menu's: reordering the menu must not change the type a seed gives.
        var types = System.Enum.GetValues<MapType>();
        return types[(int)(z % (ulong)types.Length)];
    }
}
