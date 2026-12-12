using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Entities;

public enum PlanetaryPath : byte { None, Transition, Power }

/// <summary>Age 1 systems state of a player: research, decrees, cohesion, genius, planetary project.</summary>
public sealed partial class PlayerState
{
    public const int NotResearched = -1;
    public const int NeverChanged = -1_000_000;

    /// <summary>Index in GameContent.Nations, or -1 for a nation without content (no bonus, no genius).</summary>
    public int NationIndex { get; internal set; } = -1;

    public Fix CohesionTarget { get; internal set; }
    /// <summary>Cohesion under the riot threshold: unit production is blocked.</summary>
    public bool Rioting { get; internal set; }

    /// <summary>0 to GeniusGaugeMax. Full means the genius can be hosted.</summary>
    public Fix GeniusGauge { get; internal set; }
    public bool GeniusHosted { get; internal set; }
    public int GeniusHostedTick { get; internal set; } = -1;
    public bool GeniusReadyAnnounced { get; internal set; }

    public int Launches { get; internal set; }
    /// <summary>
    /// Most living workers of the Earth the player has had at once, counted only when its genius' signature asks for it
    /// (GeniusDef.SignatureWorkers, Simulation.Genius.cs): 0 for every other player.
    /// </summary>
    public int PeakWorkers { get; internal set; }
    /// <summary>
    /// Trees standing near the Centre de gouvernement when first counted, for a genius whose condition keeps them standing
    /// (GeniusCondition.ForestStanding, Simulation.Genius.cs); <see cref="StartForestCounted"/> once counted. Unused otherwise.
    /// </summary>
    public int StartForest { get; internal set; }
    public bool StartForestCounted { get; internal set; }

    /// <summary>Total warming caused by this player, in nano-degrees.</summary>
    public long EmittedNanoDeg { get; internal set; }

    /// <summary>Position of the headquarters this tick, for the home defense bonus.</summary>
    public FixVec2? Home { get; internal set; }

    public PlanetaryPath PlanetaryPath { get; internal set; }
    public int PlanetarySpaceportId { get; internal set; }
    public int PlanetaryTicksDone { get; internal set; }
    /// <summary>The project is counting down. Once done it stays done: in a match beyond age 1 it opened the orbit and never restarts.</summary>
    public bool PlanetaryActive => PlanetaryPath != PlanetaryPath.None && !PlanetaryDone;

    internal int[] TechTicks = [];
    internal int[] DecreeOptions = [];
    internal int[] DecreeTicks = [];
    internal static readonly int StatCount = System.Enum.GetValues<Stat>().Length;
    internal readonly int[] ModifierTotals = new int[StatCount];
    /// <summary>Modifiers scoped to a building type, at [building index * StatCount + stat].</summary>
    internal int[] BuildingTotals = [];
    /// <summary>Modifiers scoped to a unit type, at [unit index * StatCount + stat].</summary>
    internal int[] UnitTotals = [];
    private static readonly int ArmorCount = System.Enum.GetValues<ArmorClass>().Length;
    /// <summary><see cref="Stat.BuildingDamage"/> of a building type against an armour class, at [building index * armour count + class].</summary>
    internal int[] BuildingDamageTotals = [];

    internal void InitSystems(GameContent content)
    {
        TechTicks = new int[content.Techs.Count];
        System.Array.Fill(TechTicks, NotResearched);
        DecreeOptions = new int[content.Decrees.Count];
        DecreeTicks = new int[content.Decrees.Count];
        BuildingTotals = new int[content.Buildings.Count * StatCount];
        UnitTotals = new int[content.Units.Count * StatCount];
        BuildingDamageTotals = new int[content.Buildings.Count * ArmorCount];
        System.Array.Fill(DecreeTicks, NeverChanged);
        Cohesion = Fix.FromInt(content.Rules.CohesionBase);
        CohesionTarget = Cohesion;
    }

    public bool HasTech(int techIndex) => TechTicks[techIndex] != NotResearched;
    /// <summary>Tick at which the technology was researched, or -1.</summary>
    public int TechResearchedTick(int techIndex) => TechTicks[techIndex];
    /// <summary>Active option of a decree (0 = status quo).</summary>
    public int DecreeOption(int decreeIndex) => DecreeOptions[decreeIndex];
    public int DecreeChangedTick(int decreeIndex) => DecreeTicks[decreeIndex];

    /// <summary>Sum of the active modifiers of a stat (see <see cref="Stat"/> for the unit).</summary>
    public int Modifier(Stat stat) => ModifierTotals[(int)stat];
    /// <summary>Sum of the active modifiers of a stat scoped to one building type.</summary>
    public int BuildingModifier(int buildingIndex, Stat stat) => BuildingTotals[buildingIndex * StatCount + (int)stat];
    /// <summary>Sum of the active modifiers of a stat scoped to one unit type.</summary>
    public int UnitModifier(int unitIndex, Stat stat) => UnitTotals[unitIndex * StatCount + (int)stat];
    /// <summary>Damage percent added to one building type's defense against an armour class.</summary>
    public int BuildingDamageModifier(int buildingIndex, ArmorClass against) => BuildingDamageTotals[DamageSlot(buildingIndex, against)];
    internal static int DamageSlot(int buildingIndex, ArmorClass against) => buildingIndex * ArmorCount + (int)against;
    internal int Percent(Stat stat) => System.Math.Max(0, 100 + ModifierTotals[(int)stat]);
    internal Fix Scale(Stat stat, Fix value) => value * Percent(stat) / 100;
    internal int Scale(Stat stat, int value) => value * Percent(stat) / 100;

    internal Cost Scale(Stat stat, Cost cost) => cost.Percent(Percent(stat));
}
