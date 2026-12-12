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
        // Biomes v2 (11/12/2026) changed every match with a climate: the reference matches were recorded again then.
        HashDisasters(ref h);
        // An age 1 match (one theatre) keeps the exact hash it had before theatres existed, an age 2 match the one it had
        // before age 3, and an age 3 match the one it had before age 4: the reference matches (ReferenceReplayTests) prove
        // that later work changed nothing there.
        bool theatres = _theatres.Count > 1;
        int topAge = TopAge;
        bool age3 = topAge >= 3, age4 = topAge >= 4;
        foreach (var p in _players)
        {
            HashPlayer(ref h, p, Content, ageCap: topAge);
            if (theatres)
            {
                h.Add(p.EnteredTheatres); h.Add(p.PlanetaryDone);
                h.Add(p.Compute); h.Add(p.AdvancedMaterials); h.Add(p.OrbitalMass); h.Add(p.Helium3);
                h.Add(p.PetalId); h.Add(p.PetalTicksDone);
                h.Add(p.ArrivalTicks.Count);
                foreach (int tick in p.ArrivalTicks) h.Add(tick);
            }
            if (age3) { h.Add(p.PetalDone); h.Add(p.Flux); h.Add(p.GreatBeamId); h.Add(p.GreatBeamTicksDone); h.Add(p.GreatBeamWaitTicks); }
            if (age4)
            {
                h.Add(p.GreatBeamDone); h.Add(p.ExoticMatter);
                // Lot 6c of plan-technique-age4.md: the countdowns of the galaxy's victories.
                h.Add(p.TypeIIIActive); h.Add(p.TypeIIITicksDone); h.Add(p.TypeIIIWaitTicks);
                h.Add(p.LayeredBrainId); h.Add(p.LayeredBrainTicksDone); h.Add(p.LayeredBrainWaitTicks);
            }
            if (age4) HashWormholeExits(ref h, p.Index);
        }
        h.Add(_entities.Count);
        foreach (var e in _entities)
        {
            HashEntity(ref h, e);
            HashProductionPaid(ref h, e, age4);
            HashLoop(ref h, e);
            // Only a building with units sheltered inside (Simulation.Garrison.cs): every other entity keeps its hash.
            if (e.Occupants.Count > 0) HashOccupants(ref h, e);
            if (!theatres) continue;
            h.Add(e.Theatre); h.Add(e.ShieldUntilTick);
            foreach (var c in e.ResearchPaid) { h.Add(c.Compute); h.Add(c.AdvancedMaterials); h.Add(c.OrbitalMass); h.Add(c.Helium3); }
            if (age3) foreach (var c in e.ResearchPaid) h.Add(c.Flux);
            if (age4) foreach (var c in e.ResearchPaid) h.Add(c.ExoticMatter);
        }
        // Lot 6d of plan-technique-age4.md: the units inside a Portal, out of the entity list (none outside the galaxy).
        HashTransits(ref h);
        // Only the galaxy has ruins (lot 6a of plan-technique-age4.md): a match without it keeps its hash.
        if (_ruins.Count > 0)
        {
            h.Add(_ruins.Count);
            foreach (var r in _ruins)
            {
                h.Add(r.Pillaged); h.Add(r.PillagedBy); h.Add(r.PillagedTick);
                for (int p = 0; p < r.StudyEnds.Length; p++) { h.Add(r.StudyEnds[p]); h.Add(r.Workers[p]); h.Add(r.Plunders[p]); h.Add(r.WorkTicks[p]); }
            }
        }
        // Only a match where a star was siphoned (lot 6e of plan-technique-age4.md): every other keeps its hash.
        if (_siphons.Count > 0)
        {
            h.Add(_siphons.Count);
            foreach (var s in _siphons) { h.Add(s.Theatre); h.Add(s.Star); h.Add(s.Player); h.Add(s.TicksLeft); h.Add(s.Draining); }
        }
        // Every match on a generated Earth has its objectives (M18); a sandbox has none and keeps its hash.
        if (_objectives.Count > 0)
        {
            h.Add(_objectives.Count);
            foreach (var o in _objectives) { h.Add(o.Holder); h.Add(o.CapturingTeam); h.Add(o.Progress); h.Add(o.Contested); h.Add(o.Emptied); }
        }
        // Only orbital losses leave debris: an age 1 match never has any, and keeps its hash.
        if (_debris.Count > 0)
        {
            h.Add(_debris.Count);
            foreach (var d in _debris) { h.Add(d.Id); h.Add(d.Theatre); h.Add(d.Position); h.Add(d.Mass); h.Add(d.BornTick); h.Add(d.ExpiresTick); }
        }
        // Shells in flight (Simulation.Shells.cs): only while an artillery shot is in the air.
        if (_shells.Count > 0)
        {
            h.Add(_shells.Count);
            foreach (var s in _shells)
            {
                h.Add(s.Id); h.Add(s.GunId); h.Add(s.Owner); h.Add(s.UnitDef); h.Add(s.Theatre); h.Add(s.From); h.Add(s.To);
                h.Add(s.TargetId); h.Add(s.FireTick); h.Add(s.ImpactTick);
            }
        }
        return h.Value;
    }

    /// <summary>
    /// Only the prices that differ from the unit's list price go in (a discount, lot 6p of plan-technique-age3.md): a match
    /// without a unit cost modifier keeps the hash it had before the prices paid were kept. The Exotic matter only from age 4,
    /// so that an age 3 match keeps its hash.
    /// </summary>
    private void HashProductionPaid(ref StateHasher h, Entity e, bool age4)
    {
        var paid = e.ProductionPaid;
        for (int i = 0; i < paid.Count; i++)
        {
            var list = i < e.ProductionQueue.Count ? Content.Units[e.ProductionQueue[i]].Cost : Kardashev.Sim.Content.Cost.None;
            if (paid[i] == list) continue;
            var c = paid[i];
            h.Add(i); h.Add(c.Food); h.Add(c.Materials); h.Add(c.Credits); h.Add(c.Compute);
            h.Add(c.AdvancedMaterials); h.Add(c.OrbitalMass); h.Add(c.Helium3); h.Add(c.Flux);
            if (age4) h.Add(c.ExoticMatter);
        }
    }

    /// <summary>
    /// M14: the production loop, only for a building that has one, so that a match without keeps its hash. The price paid
    /// for a site is left out (StateHashCoverageTests says why).
    /// </summary>
    private static void HashLoop(ref StateHasher h, Entity e)
    {
        if (!e.LoopsProduction && e.LoopWaiting.Count == 0) return;
        h.Add(e.LoopsProduction); h.Add(e.LoopWaiting.Count);
        foreach (int u in e.LoopWaiting) h.Add(u);
    }

    /// <param name="ageCap">
    /// Technologies of a later age than the match's maps stay out: an age 1 match never researches the age 2 ones, and
    /// leaving them out keeps the hash the reference replays recorded, wherever a new technology is added in the content.
    /// </param>
    private static void HashPlayer(ref StateHasher h, PlayerState p, Content.GameContent content, int ageCap)
    {
        h.Add(p.Food); h.Add(p.Materials); h.Add(p.Credits);
        h.Add(p.Cohesion); h.Add(p.CohesionTarget); h.Add(p.Rioting); h.Add(p.Defeated);
        h.Add(p.TotalGathered); h.Add(p.UnitsLost); h.Add(p.UnitsKilled);
        h.Add(p.GeniusGauge); h.Add(p.GeniusHosted); h.Add(p.GeniusHostedTick); h.Add(p.GeniusReadyAnnounced);
        h.Add(p.Launches); h.Add(p.EmittedNanoDeg);
        // Only counted for a genius whose signature asks for workers: every other player keeps its hash.
        if (p.PeakWorkers != 0) h.Add(p.PeakWorkers);
        // Likewise for a genius whose condition counts the trees left standing.
        if (p.StartForestCounted || p.StartForest != 0) { h.Add(p.StartForest); h.Add(p.StartForestCounted); }
        h.Add((int)p.PlanetaryPath); h.Add(p.PlanetarySpaceportId); h.Add(p.PlanetaryTicksDone);
        var techs = content.Techs.All;
        for (int t = 0; t < techs.Count; t++)
            if (techs[t].Age <= ageCap) h.Add(p.TechTicks[techs[t].Index]);
        foreach (int o in p.DecreeOptions) h.Add(o);
        foreach (int t in p.DecreeTicks) h.Add(t);
        foreach (int price in p.MarketPrices) h.Add(price);
        // Only once the AI programme ran: a match without it keeps the hash its reference replay recorded.
        if (p.AiPace != 0 || p.AiSpent.Raw != 0 || p.AiCapacity.Raw != 0 || p.AiAlignmentInvested.Raw != 0 || p.AiLevel != 0
            || p.AiCapacityStep != content.Ai.DefaultCapacityStep) { h.Add(p.AiPace); h.Add(p.AiCapacityStep); h.Add(p.AiCapacity); h.Add(p.AiAlignmentInvested); h.Add(p.AiSpent); h.Add(p.AiLevel); }
        if (p.AiDriftRisk != 0 || p.AiDrifts != 0) { h.Add(p.AiDriftRisk); h.Add(p.AiDrifts); }
    }

    private static void HashOccupants(ref StateHasher h, Entity e)
    {
        h.Add(e.Occupants.Count);
        foreach (var o in e.Occupants)
        {
            h.Add(o.UnitDef); h.Add(o.Hp); h.Add((int)o.Stance); h.Add((int)o.CarryKind); h.Add(o.CarryAmount);
            h.Add(o.GatherTargetId); h.Add(o.GatherSourceDef); h.Add(o.GatherSourceIsFarm); h.Add(o.GatherSourcePos);
        }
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
        h.Add((int)e.Stance); h.Add(e.Post); h.Add(e.AutoEngaged); h.Add(e.MarchSpeed);
        // Only a unit that regenerates keeps it (Simulation.Recovery.cs): every other entity keeps its hash.
        if (e.LastHurtTick != 0) h.Add(e.LastHurtTick);
        // Only an open gate (Simulation.Fortifications.cs): every other entity keeps its hash.
        if (e.GateOpenTicks != 0) h.Add(e.GateOpenTicks);
        HashPortalState(ref h, e);
    }
}
