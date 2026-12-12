using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>The shared climate: emissions, tiers that hit every player, and each player's share of the blame.</summary>
public sealed partial class Simulation
{
    /// <summary>Number of climate tiers crossed so far (0 to Content.ClimateTiers.Count).</summary>
    public int ClimateTier { get; private set; }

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
    }

    private void CrossClimateTiers()
    {
        while (ClimateTier < Content.ClimateTiers.Count && ClimateNanoDeg >= Content.ClimateTiers[ClimateTier].ThresholdNanoDeg)
        {
            _events.Add(new SimEvent(SimEventType.ClimateTierCrossed, 0, -1, Tick, ClimateTier));
            ClimateTier++;
        }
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

    /// <summary>
    /// Percent of the disasters' harm this player takes for its own emissions (the polluter pays, decision of 12/12/2026):
    /// 100 for the biggest emitter of the match so far, <see cref="DisasterRules.CleanDamagePercent"/> for a player who
    /// emitted nothing, linear between the two on its emissions over the biggest emitter's. A defeated player's emissions
    /// still count, it warmed the planet all the same. While nobody has emitted, every player is a clean one.
    /// </summary>
    public int DisasterLiabilityPercent(int player)
    {
        if (player < 0) return 100; // a neutral unit takes the disaster as it comes
        long most = 0;
        foreach (var p in _players) most = System.Math.Max(most, p.EmittedNanoDeg);
        int clean = Content.DisasterRules.CleanDamagePercent;
        if (most == 0) return clean;
        return clean + (int)((100 - clean) * _players[player].EmittedNanoDeg / most);
    }

    /// <summary>Resource units a worker gathers this tick, with decrees, techs and climate applied.</summary>
    private Fix GatherAmount(Entity worker, UnitDef def, Entity source)
    {
        var p = _players[worker.Owner];
        // The upgrades scoped to the unit (age 3's Fonderie) add to the national ones: zero before age 3.
        var amount = def.GatherRate * System.Math.Max(0, 100 + p.Modifier(Stat.GatherRate) + p.UnitModifier(def.Index, Stat.GatherRate)) / 100;
        if (def.Theatre == GameContent.OrbitTheatre) amount = p.Scale(Stat.OrbitalGather, amount);
        amount = Helium3GatherAmount(p, source, amount);
        amount = DisasterGather(worker, amount);
        if (source.Kind != EntityKind.Building)
            return NodeDef(source).Gives == ResourceKind.Materials ? p.Scale(Stat.MaterialsGather, amount) : amount;
        if (source.IsOnStrike(Tick)) return Fix.Zero;
        int farmPercent = System.Math.Max(0, 100 + p.Modifier(Stat.FarmYield) - ClimateFarmPenalty(worker.Owner));
        return amount * farmPercent / 100;
    }
}
