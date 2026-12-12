using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The age 2 economy (design-age2-planetaire.md, section 1; plan-technique-age2.md, lot 6a): buildings that turn
/// stocks into other stocks (Nanofabrique, Pas de tir, Centre de données), plants that burn a fuel (Étoile captive and its
/// helium-3), and the Thermal load, the waste heat of the ground grid that warms the shared Climate.
/// </summary>
public sealed partial class Simulation
{
    private const int TicksPerMinute = 60 * TicksPerSecond;

    /// <summary>
    /// One tick of a converter or a fuelled plant. A converter works at the pace of its map's grid; a plant burns
    /// at full pace, since it is what feeds the grid. Without every input in stock, nothing is used nor made.
    /// </summary>
    private void RunConversion(Entity b, BuildingDef def, PlayerState p)
    {
        var pace = def.EnergyDelta > 0 ? Fix.One : p.EconomyIn(b.Theatre).EnergyRatio;
        int input = BuildingPercent(p, def, Stat.BuildingInput), output = BuildingPercent(p, def, Stat.BuildingOutput);
        var inputs = Inputs(p, def);
        if (!HasInputs(p, inputs, pace, input)) return;
        foreach (var kind in Cost.Kinds)
        {
            if (inputs[kind] != 0) p.AddResource(kind, -PerTick(inputs[kind], pace) * input / 100);
            if (def.ProducesPerMinute[kind] != 0) p.AddResource(kind, PerTick(def.ProducesPerMinute[kind], pace) * output / 100);
        }
    }

    /// <summary>What a converter draws this tick: all its inputs, or only the largest stock among them (<see cref="BuildingDef.DrawsLargestStock"/>).</summary>
    public static Cost Inputs(PlayerState p, BuildingDef def)
    {
        if (!def.DrawsLargestStock) return def.ConsumesPerMinute;
        ResourceKind? largest = null;
        foreach (var kind in Cost.Kinds)
            if (def.ConsumesPerMinute[kind] != 0 && (largest is not { } l || p.Get(kind) > p.Get(l))) largest = kind;
        return largest is { } k ? Cost.Of(k, def.ConsumesPerMinute[k]) : Cost.None;
    }

    /// <summary>
    /// A converter of this player has every input it draws at full pace (a Substrat de calcul without Flux does not),
    /// for the screens: read only, never by the step.
    /// </summary>
    public bool ConverterFed(int player, BuildingDef def)
    {
        var p = _players[player];
        return HasInputs(p, Inputs(p, def), Fix.One, BuildingPercent(p, def, Stat.BuildingInput));
    }

    /// <summary>Percent of its inputs a converter of this player draws (100 plus its upgrades), for the screens.</summary>
    public static int BuildingInputPercent(PlayerState p, BuildingDef def) => BuildingPercent(p, def, Stat.BuildingInput);

    private static bool HasInputs(PlayerState p, Cost inputs, Fix pace, int inputPercent)
    {
        foreach (var kind in Cost.Kinds)
            if (inputs[kind] != 0 && p.Get(kind) < PerTick(inputs[kind], pace) * inputPercent / 100) return false;
        return true;
    }

    /// <summary>
    /// 100 plus the upgrades of this building type on one of its flows (<see cref="Stat.BuildingOutput"/>,
    /// <see cref="Stat.BuildingInput"/>), never below zero. Exactly 100 for every age 1 building.
    /// </summary>
    internal static int BuildingPercent(PlayerState p, BuildingDef def, Stat stat) =>
        System.Math.Max(0, 100 + p.BuildingModifier(def.Index, stat));

    private static Fix PerTick(int perMinute, Fix pace) => Fix.Ratio(perMinute, TicksPerMinute) * pace;

    private static bool IsConverter(BuildingDef def) => def.ConsumesPerMinute != Cost.None || def.ProducesPerMinute != Cost.None;

    /// <summary>MW of a plant this tick: without its fuel in stock, only <see cref="BuildingDef.UnfueledEnergyPercent"/> of it.</summary>
    private static int FuelledEnergy(PlayerState p, BuildingDef def, int mw) =>
        def.ConsumesPerMinute == Cost.None || HasInputs(p, def.ConsumesPerMinute, Fix.One, BuildingPercent(p, def, Stat.BuildingInput)) ? mw : mw * def.UnfueledEnergyPercent / 100;

    /// <summary>
    /// Waste heat of the player's ground grid, in thousandths of a degree per minute: each full 100 MW produced on the
    /// Earth adds <see cref="GameContent.ThermalLoadMilliDegPer100Mw"/>. Only from age 2, when power stops being
    /// scarce; what is produced in orbit does not heat the Earth.
    /// </summary>
    public int ThermalLoad(int player)
    {
        var p = _players[player];
        if (p.Age < 2 || p.Defeated) return 0;
        return p.EconomyIn(Ground).EnergyProduced / 100 * Content.ThermalLoadMilliDegPer100Mw;
    }

    private void AddThermalLoad()
    {
        foreach (var p in _players)
        {
            int milli = ThermalLoad(p.Index);
            if (milli <= 0) continue;
            long nano = (long)milli * 1_000_000 / TicksPerMinute;
            ClimateNanoDeg += nano;
            p.EmittedNanoDeg += nano;
        }
    }
}
