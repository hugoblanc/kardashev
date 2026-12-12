namespace Kardashev.Sim.Content;

/// <summary>
/// The age 2 economy on the Earth (plan-technique-age2.md, lot 6a; design-age2-planetaire.md, sections 1 and 2).
/// The flows, per minute at full power:
/// Credits -> Nanofabrique -> Advanced materials -> Pas de tir -> Orbital mass, spent in orbit;
/// Centre de données -> Compute; Cargos bring Helium-3 from the Moon and Advanced materials from the asteroids;
/// the Étoile captive burns the Helium-3 and gives half its MW without it.
/// Every building here is of age 2 (it needs the Planetary project done, so an age 1 match never sees it), but the
/// Centre de données, open from age 1.
/// The design's figures were written before the game's economy existed; they are scaled to it (lot 6a report).
/// </summary>
public sealed partial class GameContent
{
    public const string NanofactoryKey = "nanofactory";
    public const string DataCenterKey = "datacenter";
    public const string CaptiveStarKey = "captive_star";

    /// <summary>Orbital mass a Pas de tir launches per minute, for twice as many Advanced materials (lot E2: the orbit's asteroids give it cheaper).</summary>
    public const int LaunchPadMassPerMinute = 60;

    /// <summary>Climate cost of the ground grid from age 2, in thousandths of a degree per minute for each full 100 MW.</summary>
    public int ThermalLoadMilliDegPer100Mw { get; init; } = 2;

    private static void AddAge2Economy(GameContent c)
    {
        // The way into age 2's economy: paid in age 1 stocks, it turns Credits into Advanced materials. Credits, not
        // Materials: the map's Materials run out about twenty minutes after the orbit opens, and with them every ship
        // (lot 7c report). Two Credits for one Advanced material keeps a Frégate dearer than before lot 6a (240 Credits
        // and Materials then, 480 Credits now through the Pas de tir).
        c.Add(new BuildingDef
        {
            Key = NanofactoryKey, Name = "Nanofabrique", Cost = new(0, 400, 200), Hp = 1200, Size = 3, BuildTicks = Seconds(60),
            Age = 2, EnergyDelta = -20,
            ConsumesPerMinute = new(0, 0, 240), ProducesPerMinute = new(0, 0, 0, AdvancedMaterials: 120),
        });
        // Water-cooled: it warms the Climate a little, on top of the grid it draws on. Once the Datacité of age 2, it opens
        // at age 1 since Hugo's decision of 12 December 2026 (GameContent.ArtificialIntelligence.cs): dear (1 200, against
        // 1 600 for the Fusion compacte and its first plant) and hungry for power, out of reach at the start of a match.
        // Paid in the stocks of age 1, which every age still has.
        c.Add(new BuildingDef
        {
            Key = DataCenterKey, Name = "Centre de données", Cost = new(0, 400, 800), Hp = 1000, Size = 3, BuildTicks = Seconds(60),
            Age = 1, EnergyDelta = -50, EmissionsMilliDegPerMinute = 3,
            ProducesPerMinute = new(0, 0, 0, Compute: 60),
        });
        // One Helium-3 every 10 s; its waste heat is counted with the rest of the ground grid (ThermalLoad).
        c.Add(new BuildingDef
        {
            Key = CaptiveStarKey, Name = "Étoile captive", Cost = new(0, 0, 300, AdvancedMaterials: 600), Hp = 2500, Size = 4, BuildTicks = Seconds(90),
            Age = 2, EnergyDelta = 400, Source = EnergySource.Fusion, SightTiles = 9,
            ConsumesPerMinute = new(0, 0, 0, Helium3: 6), UnfueledEnergyPercent = 50,
        });
    }
}
