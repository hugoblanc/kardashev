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
            p.ModifierTotals[(int)m.Stat] += m.Value + Drift(m, minutes);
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

    private static void ResetEnergy(PlayerState p)
    {
        p.EnergyProduced = 0; p.EnergyConsumed = 0;
        p.EnergyFossil = 0; p.EnergyRenewable = 0; p.EnergyFusion = 0;
    }

    private void AddBuildingEnergy(PlayerState p, Entity b, BuildingDef d)
    {
        if (d.EnergyDelta < 0) { p.EnergyConsumed -= d.EnergyDelta; return; }
        if (b.IsOnStrike(Tick)) return;
        switch (d.Source)
        {
            case EnergySource.Fossil: p.EnergyFossil += d.EnergyDelta; break;
            case EnergySource.Renewable: p.EnergyRenewable += d.EnergyDelta; break;
            case EnergySource.Fusion: p.EnergyFusion += d.EnergyDelta; break;
            default: p.EnergyProduced += d.EnergyDelta; break;
        }
    }

    private static int UnitUpkeep(PlayerState p, UnitDef d) =>
        d.Armor == ArmorClass.Vehicle ? p.Scale(Stat.VehicleUpkeep, d.EnergyUpkeep * 100) : d.EnergyUpkeep * 100;

    /// <summary>Applies the source modifiers and sums the grid. Unit upkeep is accumulated in hundredths of MW.</summary>
    private static void FinishEnergy(PlayerState p, int unitUpkeepCenti)
    {
        p.EnergyFossil = p.Scale(Stat.FossilOutput, p.EnergyFossil);
        p.EnergyRenewable = p.Scale(Stat.RenewableOutput, p.EnergyRenewable);
        p.EnergyProduced += p.EnergyFossil + p.EnergyRenewable + p.EnergyFusion;
        p.EnergyConsumed += (unitUpkeepCenti + 99) / 100;
    }
}
