namespace Kardashev.Sim.Content;

/// <summary>
/// The Centre de recyclage (Hugo's networked match of 2026-12-08, rapport-materiaux.md): the Materials around a base
/// run out in the middle of age 1 while Food and Credits pile up unused. It turns whichever of the two the player
/// holds most of into Materials, with no worker and no end. A miner stays the cheaper way to get Materials while
/// the map has some: three Credits or four Food for one Material, paid in stocks, power and a building.
/// Paid mostly in Credits: a player who hits the wall must still afford the way out.
/// </summary>
public sealed partial class GameContent
{
    public const string RecyclingKey = "recycling";

    /// <summary>Materials a Centre de recyclage makes per minute at full power.</summary>
    public const int RecyclingMaterialsPerMinute = 40;

    private static void AddRecycling(GameContent c) => c.Add(new BuildingDef
    {
        Key = RecyclingKey, Name = "Centre de recyclage", Cost = new(0, 50, 250), Hp = 800, Size = 3, BuildTicks = Seconds(35),
        EnergyDelta = -5, RequiresBuildings = ["business"],
        ConsumesPerMinute = new(160, 0, 120), DrawsLargestStock = true,
        ProducesPerMinute = new(0, RecyclingMaterialsPerMinute, 0),
    });
}
