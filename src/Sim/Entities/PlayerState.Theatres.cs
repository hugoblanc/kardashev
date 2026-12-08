using Kardashev.Sim.Math;

namespace Kardashev.Sim.Entities;

/// <summary>
/// Population and power grid of one player on one map (plan-technique-age2.md, section 3.6): each map has its
/// own, while the stocks, the Cohesion and the research stay national. Recomputed every step from the entities.
/// </summary>
public sealed class MapEconomy
{
    public int PopUsed { get; internal set; }
    public int PopCap { get; internal set; }
    /// <summary>MW produced on this map, every source included.</summary>
    public int EnergyProduced { get; internal set; }
    public int EnergyConsumed { get; internal set; }
    public int EnergyFossil { get; internal set; }
    public int EnergyRenewable { get; internal set; }
    public int EnergyFusion { get; internal set; }

    /// <summary>
    /// Production speed multiplier of the buildings of this map: 1 when production covers consumption,
    /// otherwise production / consumption (80 MW for 100 MW demanded gives 0.8).
    /// </summary>
    public Fix EnergyRatio =>
        EnergyConsumed <= EnergyProduced || EnergyConsumed == 0
            ? Fix.One
            : Fix.Ratio(EnergyProduced, EnergyConsumed);

    internal void Reset()
    {
        PopUsed = 0; PopCap = 0;
        EnergyProduced = 0; EnergyConsumed = 0;
        EnergyFossil = 0; EnergyRenewable = 0; EnergyFusion = 0;
    }
}

/// <summary>
/// The maps a player holds. The flat properties (PopUsed, EnergyProduced...) read the Earth, so that an age 1
/// screen or bot sees what it always saw; the national figures (Kardashev index, clean share) sum every map.
/// </summary>
public sealed partial class PlayerState
{
    /// <summary>One per theatre of the match, in theatre order (resized by the simulation when a theatre is added).</summary>
    internal MapEconomy[] Economies = [new()];

    /// <summary>Theatres the player holds, one bit per theatre index. The Earth from the start; see <see cref="Simulation"/> CheckVictory.</summary>
    public int EnteredTheatres { get; internal set; } = 1 << Simulation.Ground;

    /// <summary>The Planetary project was completed: in a match beyond age 1 it opened the orbit and is never run again.</summary>
    public bool PlanetaryDone { get; internal set; }

    /// <summary>
    /// The First Petal was completed: in a match beyond age 2 it opens the solar system and is never run again (set
    /// from lot 4 of plan-technique-age3.md; until then a Petal always wins, and this stays false).
    /// </summary>
    public bool PetalDone { get; internal set; }

    /// <summary>
    /// The highest age the player reached, for good: each gate passed opens the next one (2 with the Planetary
    /// project, 3 with the First Petal). It unlocks that age's buildings and the maps whose age it reaches.
    /// </summary>
    public int Age => PetalDone ? 3 : PlanetaryDone ? 2 : 1;

    public bool InTheatre(int theatre) => (EnteredTheatres & (1 << theatre)) != 0;

    /// <summary>Population and grid of one map; an empty one for a theatre the simulation has not sized yet (added this step).</summary>
    public MapEconomy EconomyIn(int theatre) => theatre < Economies.Length ? Economies[theatre] : new();

    private MapEconomy Earth => Economies[Simulation.Ground];
    public int PopUsed => Earth.PopUsed;
    public int PopCap => Earth.PopCap;
    public int EnergyProduced => Earth.EnergyProduced;
    public int EnergyConsumed => Earth.EnergyConsumed;
    public int EnergyFossil => Earth.EnergyFossil;
    public int EnergyRenewable => Earth.EnergyRenewable;
    public int EnergyFusion => Earth.EnergyFusion;
    /// <summary>Grid ratio of the Earth; a building uses the one of its own map (<see cref="EconomyIn"/>).</summary>
    public Fix EnergyRatio => Earth.EnergyRatio;

    /// <summary>MW produced on every map: the Kardashev index and the Planetary requirement count them all.</summary>
    public int TotalEnergyProduced
    {
        get
        {
            int mw = 0;
            foreach (var e in Economies) mw += e.EnergyProduced;
            return mw;
        }
    }

    /// <summary>Share of installed MW that is renewable or fusion, in percent, on every map.</summary>
    public int CleanEnergyPercent
    {
        get
        {
            int produced = 0, clean = 0;
            foreach (var e in Economies) { produced += e.EnergyProduced; clean += e.EnergyRenewable + e.EnergyFusion; }
            return produced <= 0 ? 0 : clean * 100 / produced;
        }
    }
}
