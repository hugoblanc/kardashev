using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim;

/// <summary>
/// The state fingerprint compared between machines. Every field of the state goes in, except what is
/// recomputed from the rest at each step: StateHashCoverageTests fails on a field added and forgotten.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Fingerprint of the whole state. Two machines in sync always have the same hash at the same tick.</summary>
    public ulong ComputeHash()
    {
        var h = StateHasher.Create();
        h.Add(Tick); h.Add(_rng.State); h.Add(_nextId);
        h.Add(IsOver); h.Add(WinningTeam); h.Add((int)Victory);
        h.Add(ClimateNanoDeg); h.Add(ClimateTier);
        foreach (int tick in _tierReachedTick) h.Add(tick);
        // An age 1 match (one theatre) keeps the exact hash it had before theatres existed: the age 1
        // reference matches (ReferenceReplayTests) prove that the multi-map work changed nothing there.
        bool theatres = _theatres.Count > 1;
        foreach (var p in _players)
        {
            HashPlayer(ref h, p, theatres ? Content.Techs.Count : Age1Techs());
            if (theatres)
            {
                h.Add(p.EnteredTheatres); h.Add(p.PlanetaryDone);
                h.Add(p.Compute); h.Add(p.AdvancedMaterials); h.Add(p.OrbitalMass); h.Add(p.Helium3);
                h.Add(p.PetalId); h.Add(p.PetalTicksDone);
            }
        }
        h.Add(_entities.Count);
        foreach (var e in _entities)
        {
            HashEntity(ref h, e);
            if (!theatres) continue;
            h.Add(e.Theatre); h.Add(e.ShieldUntilTick);
            foreach (var c in e.ResearchPaid) { h.Add(c.Compute); h.Add(c.AdvancedMaterials); h.Add(c.OrbitalMass); h.Add(c.Helium3); }
        }
        // Only orbital losses leave debris: an age 1 match never has any, and keeps its hash.
        if (_debris.Count > 0)
        {
            h.Add(_debris.Count);
            foreach (var d in _debris) { h.Add(d.Id); h.Add(d.Theatre); h.Add(d.Position); h.Add(d.Mass); h.Add(d.BornTick); h.Add(d.ExpiresTick); }
        }
        return h.Value;
    }

    /// <summary>
    /// Technologies of age 1, the only ones in the hash of an age 1 match: the age 2 ones (appended after them in the
    /// content) stay unresearched there, and leaving them out keeps the hash the reference replays recorded.
    /// </summary>
    private int Age1Techs()
    {
        int n = 0;
        while (n < Content.Techs.Count && Content.Techs[n].Age == 1) n++;
        return n;
    }

    /// <param name="techs">How many technologies, from the first, go in the hash.</param>
    private static void HashPlayer(ref StateHasher h, PlayerState p, int techs)
    {
        h.Add(p.Food); h.Add(p.Materials); h.Add(p.Credits);
        h.Add(p.Cohesion); h.Add(p.CohesionTarget); h.Add(p.Rioting); h.Add(p.Defeated);
        h.Add(p.TotalGathered); h.Add(p.UnitsLost); h.Add(p.UnitsKilled);
        h.Add(p.GeniusGauge); h.Add(p.GeniusHosted); h.Add(p.GeniusHostedTick); h.Add(p.GeniusReadyAnnounced);
        h.Add(p.Launches); h.Add(p.EmittedNanoDeg);
        h.Add((int)p.PlanetaryPath); h.Add(p.PlanetarySpaceportId); h.Add(p.PlanetaryTicksDone);
        for (int t = 0; t < techs; t++) h.Add(p.TechTicks[t]);
        foreach (int o in p.DecreeOptions) h.Add(o);
        foreach (int t in p.DecreeTicks) h.Add(t);
    }

    private static void HashEntity(ref StateHasher h, Entity e)
    {
        h.Add(e.Id); h.Add((int)e.Kind); h.Add(e.DefIndex); h.Add(e.Owner);
        h.Add(e.Position); h.Add(e.Hp); h.Add(e.Facing);
        h.Add((int)e.Order); h.Add(e.TargetId); h.Add(e.TargetPos); h.Add(e.PatrolFrom);
        h.Add(e.Path.Count); h.Add(e.PathIndex); h.Add(e.RepathCooldown);
        foreach (var (x, y) in e.Path) { h.Add(x); h.Add(y); }
        h.Add(e.OrderQueue.Count);
        foreach (var q in e.OrderQueue) { h.Add((int)q.Type); h.Add(q.TargetId); h.Add(q.TargetPos); }
        h.Add((int)e.CarryKind); h.Add(e.CarryAmount); h.Add(e.WorkSpot); h.Add(e.DropSpot);
        h.Add(e.GatherTargetId); h.Add(e.GatherSourceDef); h.Add(e.GatherSourceIsFarm); h.Add(e.GatherSourcePos);
        h.Add(e.AttackCooldown); h.Add(e.LastAttackTick); h.Add(e.LastAttackTargetId);
        h.Add(e.TileX); h.Add(e.TileY); h.Add(e.IsComplete); h.Add(e.BuildProgress);
        h.Add(e.ProductionQueue.Count);
        foreach (int u in e.ProductionQueue) h.Add(u);
        h.Add(e.ProductionProgress);
        h.Add(e.RallyPoint.HasValue); h.Add(e.RallyPoint.GetValueOrDefault());
        h.Add(e.ResearchQueue.Count);
        foreach (int t in e.ResearchQueue) h.Add(t);
        foreach (var c in e.ResearchPaid) { h.Add(c.Food); h.Add(c.Materials); h.Add(c.Credits); }
        h.Add(e.ResearchProgress); h.Add(e.StrikeUntilTick); h.Add(e.Amount);
    }
}
