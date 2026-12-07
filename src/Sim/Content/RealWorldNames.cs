namespace Kardashev.Sim.Content;

/// <summary>
/// Every name that points at a real person or a real country, in one place so it can be renamed
/// in a single edit. Hugo's rule (2026-12-07): a genius inspired by a real person carries that
/// person's name with two or three letters changed, recognizable but masked ("Etton Musk").
/// Companies from real scandals follow the same rule; the full table lives in
/// docs/design/rapport-noms-parodiques.md. Never use real brands (SpaceX, Starlink, BYD) here.
/// </summary>
public static class RealWorldNames
{
    public const string UsaName = "États-Unis";
    public const string ChinaName = "Chine";

    public const string UsaGeniusName = "Etton Musk";
    public const string UsaGeniusTitle = "le Magnat des fusées";
    public const string UsaGeniusInspiration = "Inspiré des pionniers privés de l'espace du XXIe siècle.";

    public const string ChinaGeniusName = "Wang Chouanfou";
    public const string ChinaGeniusTitle = "le Roi des batteries";
    public const string ChinaGeniusInspiration = "Inspiré des bâtisseurs de l'industrie des batteries et des véhicules électriques.";

    public const string ConstellationName = "Constellation Halo";
}
