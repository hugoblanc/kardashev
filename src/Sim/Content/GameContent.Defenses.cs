using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Defending a base at age 1 (manques-genre.md, elements 2 and 3): the Tourelle de défense, and the shelter that the
/// Centre de gouvernement and the Tourelle give to workers and foot soldiers, each of them adding to its fire.
/// The Tourelle outranges every unit of age 1 but the artillery, whose shells (+300 % against buildings) break it from
/// beyond its reach: infantry alone breaks on it, a siege takes guns. Registered after every other definition.
/// </summary>
public sealed partial class GameContent
{
    public const string TowerKey = "tower";

    /// <summary>Tourelles a player may have at once, sites included: a few guard the base, the map is not paved with them.</summary>
    public const int MaxTowers = 6;
    /// <summary>Reach of the Tourelle in tiles: beyond every unit of age 1 but the artillery (11) and the marksman (9).</summary>
    public const int TowerRangeTiles = 8;

    private static void AddDefenses(GameContent c)
    {
        c.Add(new BuildingDef
        {
            Key = TowerKey, Name = "Tourelle de défense", Cost = new(0, 175, 75), Hp = 1800, Size = 2, BuildTicks = Seconds(40),
            EnergyDelta = -1, RequiresBuildings = ["barracks"], MaxPerPlayer = MaxTowers,
            Damage = 22, Range = Fix.FromInt(TowerRangeTiles), AttackCooldownTicks = Seconds(1), SightTiles = 10,
            GarrisonSlots = 5, GarrisonShotDamage = 4,
        });
        var hq = c.Buildings["hq"];
        hq.GarrisonSlots = 10;
        hq.GarrisonShotDamage = 3;
    }
}
