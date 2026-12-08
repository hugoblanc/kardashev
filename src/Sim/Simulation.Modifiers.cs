using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>Sums every active modifier (nation, techs, decrees, genius, climate, cohesion) once per tick.</summary>
public sealed partial class Simulation
{
    private void RecomputeModifiers()
    {
        foreach (var p in _players)
        {
            System.Array.Clear(p.ModifierTotals);
            System.Array.Clear(p.BuildingTotals);
            AddNationModifiers(p);
            AddTechModifiers(p);
            AddDecreeModifiers(p);
            AddGeniusModifiers(p);
            for (int t = 0; t < ClimateTier; t++) AddModifiers(p, Content.ClimateTiers[t].Modifiers, 0);
            AddCohesionBonus(p);
        }
    }

    private void AddNationModifiers(PlayerState p)
    {
        if (p.NationIndex >= 0) AddModifiers(p, Content.Nations[p.NationIndex].Modifiers, 0);
    }

    private void AddTechModifiers(PlayerState p)
    {
        for (int t = 0; t < Content.Techs.Count; t++)
            if (p.HasTech(t)) AddModifiers(p, Content.Techs[t].Modifiers, p.TechTicks[t]);
    }

    private void AddDecreeModifiers(PlayerState p)
    {
        for (int d = 0; d < Content.Decrees.Count; d++)
            AddModifiers(p, Content.Decrees[d].Options[p.DecreeOptions[d]].Modifiers, p.DecreeTicks[d]);
    }

    private void AddGeniusModifiers(PlayerState p)
    {
        var genius = GeniusOf(p);
        if (genius == null || !p.GeniusHosted) return;
        AddModifiers(p, genius.Modifiers, p.GeniusHostedTick);
        if (genius.SignatureLaunches > 0 && p.Launches >= genius.SignatureLaunches)
            AddModifiers(p, genius.SignatureModifiers, p.GeniusHostedTick);
    }

    /// <summary>A united country works and defends itself better; a divided one drags its feet.</summary>
    private void AddCohesionBonus(PlayerState p)
    {
        var rules = Content.Rules;
        int bonus = p.Cohesion > Fix.FromInt(rules.CohesionBonusAbove) ? rules.CohesionBonusPercent
            : p.Cohesion < Fix.FromInt(rules.CohesionMalusBelow) ? -rules.CohesionMalusPercent : 0;
        p.ModifierTotals[(int)Stat.UnitProductionSpeed] += bonus;
        p.ModifierTotals[(int)Stat.ResearchSpeed] += bonus;
        p.ModifierTotals[(int)Stat.GatherRate] += bonus;
        if (bonus > 0) p.ModifierTotals[(int)Stat.HomeDefense] += rules.CohesionDefensePercent;
    }

    private void AddModifiers(PlayerState p, Modifier[] modifiers, int sinceTick)
    {
        int minutes = System.Math.Max(0, Tick - sinceTick) / (60 * TicksPerSecond);
        foreach (var m in modifiers)
        {
            int value = m.Value + Drift(m, minutes);
            if (m.Building == null) p.ModifierTotals[(int)m.Stat] += value;
            else p.BuildingTotals[Content.Buildings.IndexOf(m.Building) * PlayerState.StatCount + (int)m.Stat] += value;
        }
    }

    private static int Drift(Modifier m, int minutes)
    {
        int drift = m.PerMinute * minutes;
        return m.PerMinute < 0 ? System.Math.Max(drift, m.Cap) : System.Math.Min(drift, m.Cap);
    }

    // Effective costs (what the player really pays) ----------------------------------------------

    public Cost BuildingCost(int player, BuildingDef def) =>
        def.Source == EnergySource.Renewable ? _players[player].Scale(Stat.RenewableCost, def.Cost) : def.Cost;

    public Cost TechCost(int player, TechDef tech) =>
        tech.IsLaunch ? _players[player].Scale(Stat.LaunchCost, tech.Cost) : tech.Cost;

    public Cost PlanetaryCost(int player, PlanetaryPath path) => path switch
    {
        PlanetaryPath.Transition => _players[player].Scale(Stat.PlanetaryCost, Content.Rules.TransitionCost),
        PlanetaryPath.Power => _players[player].Scale(Stat.PlanetaryCost, Content.Rules.PowerCost),
        _ => Cost.None,
    };

    // Energy grid ---------------------------------------------------------------------------------

    /// <summary>
    /// MW balance of one building of this type, with its upgrades (negative = consumption): those on its MW, and for a
    /// power plant those on its output (the Captive Star's). Fuel and the nation's source bonuses come on top.
    /// </summary>
    public int BuildingEnergy(int player, BuildingDef d)
    {
        var p = _players[player];
        int delta = d.EnergyDelta + p.BuildingModifier(d.Index, Stat.BuildingEnergy);
        // An upgrade cuts a consumer's bill, it never turns it into a power plant.
        if (d.EnergyDelta < 0) return System.Math.Min(0, delta);
        return System.Math.Max(0, delta) * BuildingPercent(p, d, Stat.BuildingOutput) / 100;
    }

    public int BuildingPop(int player, BuildingDef d) =>
        d.PopProvided == 0 ? 0 : System.Math.Max(0, d.PopProvided + _players[player].BuildingModifier(d.Index, Stat.BuildingPop));

    private void AddBuildingEnergy(PlayerState p, Entity b, BuildingDef d)
    {
        var grid = p.Economies[b.Theatre];
        int delta = BuildingEnergy(p.Index, d);
        if (delta < 0) { grid.EnergyConsumed -= delta; return; }
        if (b.IsOnStrike(Tick)) return;
        delta = FuelledEnergy(p, d, delta);
        switch (d.Source)
        {
            case EnergySource.Fossil: grid.EnergyFossil += delta; break;
            case EnergySource.Renewable: grid.EnergyRenewable += delta; break;
            case EnergySource.Fusion: grid.EnergyFusion += delta; break;
            default: grid.EnergyProduced += delta; break;
        }
    }

    private static int UnitUpkeep(PlayerState p, UnitDef d) =>
        d.Armor == ArmorClass.Vehicle ? p.Scale(Stat.VehicleUpkeep, d.EnergyUpkeep * 100) : d.EnergyUpkeep * 100;

    /// <summary>Applies the source modifiers and sums one map's grid. Unit upkeep is accumulated in hundredths of MW.</summary>
    private static void FinishEnergy(PlayerState p, MapEconomy grid, int unitUpkeepCenti)
    {
        grid.EnergyFossil = p.Scale(Stat.FossilOutput, grid.EnergyFossil);
        grid.EnergyRenewable = p.Scale(Stat.RenewableOutput, grid.EnergyRenewable);
        grid.EnergyFusion = p.Scale(Stat.FusionOutput, grid.EnergyFusion);
        grid.EnergyProduced += grid.EnergyFossil + grid.EnergyRenewable + grid.EnergyFusion;
        grid.EnergyConsumed += (unitUpkeepCenti + 99) / 100;
    }
}
