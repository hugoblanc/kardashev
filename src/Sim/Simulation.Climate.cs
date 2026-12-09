using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>The shared climate: emissions, tiers that hit every player, and each player's share of the blame.</summary>
public sealed partial class Simulation
{
    /// <summary>Number of climate tiers crossed so far (0 to Content.ClimateTiers.Count).</summary>
    public int ClimateTier { get; private set; }
    private readonly System.Collections.Generic.List<int> _tierReachedTick = new();

    private void UpdateClimate()
    {
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Building || !e.IsComplete || e.IsOnStrike(Tick)) continue;
            var def = BuildingDef(e);
            int milli = def.EmissionsMilliDegPerMinute;
            if (milli <= 0) continue;
            var p = _players[e.Owner];
            // National emission modifiers, plus those of this building type (age 2 upgrades; zero at age 1).
            int percent = System.Math.Max(0, 100 + p.Modifier(Stat.Emissions) + p.BuildingModifier(def.Index, Stat.Emissions));
            // milli-degrees per minute -> nano-degrees per tick.
            long nano = (long)milli * 1_000_000 * percent / 100 / (60 * TicksPerSecond);
            ClimateNanoDeg += nano;
            p.EmittedNanoDeg += nano;
        }
        AddThermalLoad();
        CrossClimateTiers();
        UpdateFloods();
    }

    private void CrossClimateTiers()
    {
        while (ClimateTier < Content.ClimateTiers.Count && ClimateNanoDeg >= Content.ClimateTiers[ClimateTier].ThresholdNanoDeg)
        {
            _tierReachedTick.Add(Tick);
            _events.Add(new SimEvent(SimEventType.ClimateTierCrossed, 0, -1, Tick, ClimateTier));
            ClimateTier++;
        }
    }

    private void UpdateFloods()
    {
        for (int t = 0; t < ClimateTier; t++)
        {
            int interval = Content.ClimateTiers[t].FloodIntervalTicks;
            int elapsed = Tick - _tierReachedTick[t];
            if (interval <= 0 || elapsed <= 0 || elapsed % interval != 0) continue;
            foreach (var p in _players)
                if (!p.Defeated) Flood(p.Index);
        }
    }

    /// <summary>Headquarters and spaceports are spared: a flood must hurt, not decide the match. Floods hit the Earth only.</summary>
    private void Flood(int player)
    {
        var victim = RandomBuilding(player, b => b.Theatre == Ground && !BuildingDef(b).IsHeadquarters && BuildingDef(b).Key != Content.Rules.SpaceportKey);
        if (victim == null) return;
        victim.Hp = 0;
        Emit(SimEventType.Flood, victim, player);
        Emit(SimEventType.EntityDied, victim, player);
    }

    /// <summary>Farm yield penalty of the current climate for this player, in percent.</summary>
    public int ClimateFarmPenalty(int player)
    {
        int penalty = 0;
        for (int t = 0; t < ClimateTier; t++) penalty = System.Math.Max(penalty, Content.ClimateTiers[t].FarmPenalty);
        int resilience = System.Math.Min(100, System.Math.Max(0, _players[player].Modifier(Stat.ClimateFarmResilience)));
        return penalty * (100 - resilience) / 100;
    }

    /// <summary>Share of the warming since the start caused by this player, in percent.</summary>
    public int ClimateResponsibilityPercent(int player)
    {
        long total = 0;
        foreach (var p in _players) total += p.EmittedNanoDeg;
        return total == 0 ? 0 : (int)(_players[player].EmittedNanoDeg * 100 / total);
    }

    /// <summary>Resource units a worker gathers this tick, with decrees, techs and climate applied.</summary>
    private Fix GatherAmount(Entity worker, UnitDef def, Entity source)
    {
        var p = _players[worker.Owner];
        // The upgrades scoped to the unit (age 3's Fonderie) add to the national ones: zero before age 3.
        var amount = def.GatherRate * System.Math.Max(0, 100 + p.Modifier(Stat.GatherRate) + p.UnitModifier(def.Index, Stat.GatherRate)) / 100;
        if (def.Theatre == GameContent.OrbitTheatre) amount = p.Scale(Stat.OrbitalGather, amount);
        amount = Helium3GatherAmount(p, source, amount);
        if (source.Kind != EntityKind.Building)
            return NodeDef(source).Gives == ResourceKind.Materials ? p.Scale(Stat.MaterialsGather, amount) : amount;
        if (source.IsOnStrike(Tick)) return Fix.Zero;
        int farmPercent = System.Math.Max(0, 100 + p.Modifier(Stat.FarmYield) - ClimateFarmPenalty(worker.Owner));
        return amount * farmPercent / 100;
    }
}
