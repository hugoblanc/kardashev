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
            System.Array.Clear(p.UnitTotals);
            System.Array.Clear(p.BuildingDamageTotals);
            AddNationModifiers(p);
            int predatory = AddTechModifiers(p) + AddDecreeModifiers(p) + AddSiphonCohesion(p);
            AddGeniusModifiers(p);
            for (int t = 0; t < ClimateTier; t++) AddModifiers(p, Content.ClimateTiers[t].Modifiers, 0);
            AddCohesionBonus(p);
            p.ModifierTotals[(int)Stat.GatherRate] += Setup.Players[p.Index].GatherBonusPercent;
            AddCohesionFromBuildings(p);
            AddRuinModifiers(p);
            AddAiModifiers(p);
            AddPredatoryCohesion(p, predatory);
            ApplyNewHealthUpgrades(p);
        }
        ApplyLightShade();
        ApplySharedEmissions();
    }

    /// <summary>
    /// <see cref="Stat.AllEmissions"/>: every player still in the match, its owner included, takes the strongest of these
    /// (one summit's declaration is enough, two do not count twice). Runs once the totals of every player are summed.
    /// </summary>
    private void ApplySharedEmissions()
    {
        int shared = 0;
        foreach (var p in _players)
            if (!p.Defeated) shared = System.Math.Min(shared, p.Modifier(Stat.AllEmissions));
        if (shared == 0) return;
        foreach (var p in _players) p.ModifierTotals[(int)Stat.Emissions] += shared;
    }

    /// <summary>
    /// <see cref="Stat.CohesionPerBuildings"/>: points per step of complete buildings of its type (Orbites inclinées : +1
    /// per 5 Segments), capped. Counted only for a player who has the modifier, so a match without it walks no entity.
    /// </summary>
    private void AddCohesionFromBuildings(PlayerState p)
    {
        int points = 0;
        for (int d = 0; d < Content.Buildings.Count; d++)
        {
            int perStep = p.BuildingModifier(d, Stat.CohesionPerBuildings);
            if (perStep != 0) points += perStep * (CompletedBuildings(p.Index, d) / Content.Rules.CohesionBuildingsPerStep);
        }
        int stars = p.Modifier(Stat.CohesionPerHeldStars);
        if (stars != 0) points += stars * (StarsHeld(p.Index) / Content.Rules.CohesionBuildingsPerStep);
        p.ModifierTotals[(int)Stat.CohesionTarget] += System.Math.Min(points, Content.Rules.CohesionFromBuildingsMax);
    }

    private int CompletedBuildings(int player, int defIndex)
    {
        int n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.IsComplete && e.DefIndex == defIndex) n++;
        return n;
    }

    private void AddNationModifiers(PlayerState p)
    {
        if (p.NationIndex >= 0) AddModifiers(p, Content.Nations[p.NationIndex].Modifiers, 0);
    }

    /// <returns>The cohesion penalties of the predatory technologies (negative or zero), for <see cref="AddPredatoryCohesion"/>.</returns>
    private int AddTechModifiers(PlayerState p)
    {
        int predatory = 0;
        for (int t = 0; t < Content.Techs.Count; t++)
        {
            if (!p.HasTech(t)) continue;
            var tech = Content.Techs[t];
            int penalty = AddModifiers(p, tech.Modifiers, p.TechTicks[t]);
            if (tech.Tag == EthicsTag.Predatory) predatory += penalty;
        }
        return predatory;
    }

    /// <returns>The cohesion penalties of the predatory decrees in force (negative or zero).</returns>
    private int AddDecreeModifiers(PlayerState p)
    {
        int predatory = 0;
        for (int d = 0; d < Content.Decrees.Count; d++)
        {
            var option = Content.Decrees[d].Options[p.DecreeOptions[d]];
            int penalty = AddModifiers(p, option.Modifiers, p.DecreeTicks[d]);
            if (option.Tag == EthicsTag.Predatory) predatory += penalty;
        }
        return predatory;
    }

    /// <summary>
    /// <see cref="Stat.PredatoryCohesion"/>: a nation that pays more for its predatory choices (france.md, « Passage en
    /// force ») loses that share more of the cohesion they cost, read once every source of the stat is summed.
    /// </summary>
    private static void AddPredatoryCohesion(PlayerState p, int predatoryPenalty)
    {
        int percent = p.Modifier(Stat.PredatoryCohesion);
        if (percent != 0 && predatoryPenalty != 0) p.ModifierTotals[(int)Stat.CohesionTarget] += predatoryPenalty * percent / 100;
    }

    private void AddGeniusModifiers(PlayerState p)
    {
        var genius = GeniusOf(p);
        if (genius == null || !p.GeniusHosted) return;
        AddModifiers(p, genius.Modifiers, p.GeniusHostedTick);
        if (genius.SignatureInService(p, Content))
            AddModifiers(p, genius.SignatureModifiers, p.GeniusHostedTick);
        if (p.Age >= 3) AddModifiers(p, genius.Age3Modifiers, p.GeniusHostedTick);
        if (p.Age >= 4) AddModifiers(p, genius.Age4Modifiers, p.GeniusHostedTick);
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

    /// <returns>The cohesion target points these modifiers take away (negative or zero).</returns>
    private int AddModifiers(PlayerState p, Modifier[] modifiers, int sinceTick)
    {
        int minutes = System.Math.Max(0, Tick - sinceTick) / (60 * TicksPerSecond);
        int penalty = 0;
        foreach (var m in modifiers)
        {
            int value = m.Value + Drift(m, minutes);
            if (m.Stat == Stat.CohesionTarget && value < 0 && m.Building == null && m.Unit == null) penalty += value;
            if (m.Against is { } armor) p.BuildingDamageTotals[PlayerState.DamageSlot(Content.Buildings.IndexOf(m.Building!), armor)] += value;
            else if (m.Building != null) p.BuildingTotals[Content.Buildings.IndexOf(m.Building) * PlayerState.StatCount + (int)m.Stat] += value;
            else if (m.Unit != null) AddUnitModifier(p, Content.Units.IndexOf(m.Unit), m.Stat, value);
            else p.ModifierTotals[(int)m.Stat] += value;
        }
        return penalty;
    }

    /// <summary>A modifier scoped to a unit also reaches the nations' versions of it (UnitDef.BaseUnit): a Marine takes the Fantassin's upgrades.</summary>
    private void AddUnitModifier(PlayerState p, int unit, Stat stat, int value)
    {
        p.UnitTotals[unit * PlayerState.StatCount + (int)stat] += value;
        foreach (int version in Content.VersionsOf(unit)) p.UnitTotals[version * PlayerState.StatCount + (int)stat] += value;
    }

    private static int Drift(Modifier m, int minutes)
    {
        int drift = m.PerMinute * minutes;
        return m.PerMinute < 0 ? System.Math.Max(drift, m.Cap) : System.Math.Min(drift, m.Cap);
    }

    // Effective costs (what the player really pays) ----------------------------------------------

    // Every price paid, shown or planned goes through these two (plan-technique-age3.md, lot 6p): the client and the bots
    // read the same number the simulation takes, and a cancelled unit gives back what was paid (Entity.ProductionPaid).

    /// <summary>Price of a building for this player: renewable discount, then the building cost modifiers, global and of its key.</summary>
    public Cost BuildingCost(int player, BuildingDef def)
    {
        var p = _players[player];
        var cost = def.Source == EnergySource.Renewable ? p.Scale(Stat.RenewableCost, def.Cost) : def.Cost;
        cost = cost.Percent(System.Math.Max(0, 100 + p.Modifier(Stat.BuildingCost) + p.BuildingModifier(def.Index, Stat.BuildingCost)));
        if (def.Key == GameContent.LayeredBrainKey && LayeredBrainPathFor(player) == LayeredBrainPath.Swallower) return cost.Percent(Content.LayeredBrainSwallowerPercent);
        return def.Key == GameContent.GreatBeamKey && GreatBeamPathFor(player) == GreatBeamPath.Conquest ? cost.Percent(Content.GreatBeamConquestPercent) : cost;
    }

    /// <summary>Price of a unit for this player: the unit cost modifiers, global and of its key.</summary>
    public Cost UnitCost(int player, UnitDef def)
    {
        var p = _players[player];
        return def.Cost.Percent(System.Math.Max(0, 100 + p.Modifier(Stat.UnitCost) + p.UnitModifier(def.Index, Stat.UnitCost)));
    }

    /// <summary>
    /// Hit points of a unit of this type trained now by this player (<see cref="Stat.UnitHealth"/>). The units already out
    /// follow a researched upgrade (<see cref="ApplyNewHealthUpgrades"/>); a medic heals up to this value, never down to it.
    /// </summary>
    public int UnitMaxHp(int player, UnitDef def)
    {
        if (player < 0) return def.Hp;
        var p = _players[player];
        return System.Math.Max(1, def.Hp * System.Math.Max(0, 100 + p.Modifier(Stat.UnitHealth) + p.UnitModifier(def.Index, Stat.UnitHealth)) / 100);
    }

    /// <summary>
    /// Like Age of Empires, a hit point upgrade (<see cref="Stat.UnitHealth"/>) also reaches the units already out. Applied
    /// on the step after the research ends, once the totals hold it: a unit trained on the same tick is raised with the
    /// others. Each moves by the difference between its type's full hit points with and without the technology.
    /// </summary>
    private void ApplyNewHealthUpgrades(PlayerState p)
    {
        for (int t = 0; t < Content.Techs.Count; t++)
        {
            if (!p.HasTech(t) || p.TechTicks[t] != Tick - 1) continue;
            foreach (var m in Content.Techs[t].Modifiers)
            {
                if (m.Stat == Stat.UnitHealth && m.Value != 0) RaiseHealth(p, m);
                if (m.Stat == Stat.BuildingHealth && m.Value != 0) RaiseBuildingHealth(p, m);
            }
        }
    }

    /// <summary>
    /// <see cref="Stat.BuildingHealth"/> reaches the buildings already standing, sites included, like a unit's hit points:
    /// each moves by the difference between its type's full hit points with and without the technology, never below 1.
    /// </summary>
    private void RaiseBuildingHealth(PlayerState p, Modifier m)
    {
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner != p.Index || e.Kind != EntityKind.Building || BuildingDef(e).Key != m.Building) continue;
            var def = BuildingDef(e);
            int before = System.Math.Max(1, def.Hp * System.Math.Max(0, 100 + p.BuildingModifier(def.Index, Stat.BuildingHealth) - m.Value) / 100);
            int after = BuildingMaxHp(p.Index, def);
            e.Hp = System.Math.Min(after, System.Math.Max(1, e.Hp + after - before));
        }
    }

    /// <summary>Full hit points of a building of this type for this player (<see cref="Stat.BuildingHealth"/>, lot 6e).</summary>
    public int BuildingMaxHp(int player, BuildingDef def) =>
        player < 0 ? def.Hp : System.Math.Max(1, def.Hp * BuildingPercent(_players[player], def, Stat.BuildingHealth) / 100);

    private void RaiseHealth(PlayerState p, Modifier m)
    {
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner != p.Index || e.Kind != EntityKind.Unit || m.Unit != null && UnitDef(e).Key != m.Unit && UnitDef(e).BaseUnit != m.Unit) continue;
            var def = UnitDef(e);
            int percent = 100 + p.Modifier(Stat.UnitHealth) + p.UnitModifier(def.Index, Stat.UnitHealth);
            int before = System.Math.Max(1, def.Hp * System.Math.Max(0, percent - m.Value) / 100);
            int after = UnitMaxHp(p.Index, def);
            e.Hp = System.Math.Clamp(e.Hp + after - before, 1, System.Math.Max(after, e.Hp));
        }
    }

    /// <summary>Full hit points of an entity: a unit's follow its owner's <see cref="Stat.UnitHealth"/>, a building's its <see cref="Stat.BuildingHealth"/>.</summary>
    public int MaxHp(Entity e) => e.Kind switch
    {
        EntityKind.Unit => System.Math.Max(e.Hp, UnitMaxHp(e.Owner, UnitDef(e))),
        EntityKind.Building => BuildingMaxHp(e.Owner, BuildingDef(e)),
        _ => System.Math.Max(1, e.Hp),
    };

    /// <summary>Range of a building's defense for its owner (<see cref="Stat.BuildingRange"/>).</summary>
    public Fix BuildingRange(int player, BuildingDef def) =>
        player < 0 ? def.Range : def.Range * System.Math.Max(0, 100 + _players[player].BuildingModifier(def.Index, Stat.BuildingRange)) / 100;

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
