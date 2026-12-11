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
}
