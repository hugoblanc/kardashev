namespace Kardashev.Sim.Content;

/// <summary>
/// Every name that points at a real person or a real country, in one place so it can be renamed
/// in a single edit. Provisional transparent parodies, pending Hugo's decision on the legal risk
/// (docs/design/GDD.md, "Points à trancher"). Never use real brands (SpaceX, Starlink, BYD) here.
/// </summary>
public static class RealWorldNames
{
    public const string UsaName = "États-Unis";
    public const string ChinaName = "Chine";

    public const string UsaGeniusName = "Elian Rusk";
    public const string UsaGeniusTitle = "le Magnat des fusées";
    public const string UsaGeniusInspiration = "Inspiré des pionniers privés de l'espace du XXIe siècle.";

    public const string ChinaGeniusName = "Wang Voltai";
    public const string ChinaGeniusTitle = "le Roi des batteries";
    public const string ChinaGeniusInspiration = "Inspiré des bâtisseurs de l'industrie des batteries et des véhicules électriques.";

    public const string ConstellationName = "Constellation Halo";
}
