using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Kardashev.Sim;

namespace Kardashev.Net.Diagnostics;

/// <summary>
/// Readable, line-per-object text of a simulation state. After a desync, dump the state at the
/// faulty tick on each machine and diff the two texts: the first differing line names the culprit.
/// </summary>
public static class StateDump
{
    /// <summary>Population and power of each map, in the order of the match's maps.</summary>
    private static string Grids(Simulation sim, Kardashev.Sim.Entities.PlayerState p) =>
        string.Join(" ", Enumerable.Range(0, sim.Theatres.Count).Select(t => (t, g: p.EconomyIn(t)))
            .Select(m => $"map{m.t}:pop={m.g.PopUsed}/{m.g.PopCap} energy={m.g.EnergyProduced}/{m.g.EnergyConsumed}"));

    /// <summary>Prices paid for the queued units, only when one differs from the list price (a discount), like the hash.</summary>
    private static string ProductionPaid(Simulation sim, Kardashev.Sim.Entities.Entity e) =>
        e.ProductionPaid.Where((c, i) => i >= e.ProductionQueue.Count || c != sim.Content.Units[e.ProductionQueue[i]].Cost).Any()
            ? $" prodPaid=[{string.Join(",", e.ProductionPaid)}]" : "";

    public static string Write(Simulation sim)
    {
        var sb = new StringBuilder();
        Line(sb, $"tick={sim.Tick} hash={sim.ComputeHash():x16} climate={sim.ClimateNanoDeg} tier={sim.ClimateTier} over={sim.IsOver} winner={sim.WinningTeam} victory={sim.Victory} maxAge={sim.Setup.MaxAge}");
        foreach (var p in sim.Players)
            Line(sb, $"player {p.Index} {p.Nation} team={p.Team} food={p.Food.Raw} materials={p.Materials.Raw} credits={p.Credits.Raw} compute={p.Compute.Raw} advanced={p.AdvancedMaterials.Raw} mass={p.OrbitalMass.Raw} helium3={p.Helium3.Raw} " +
                     $"cohesion={p.Cohesion.Raw}/{p.CohesionTarget.Raw} riots={p.Rioting} {Grids(sim, p)} defeated={p.Defeated} " +
                     $"genius={p.GeniusGauge.Raw}:{p.GeniusHosted}@{p.GeniusHostedTick} launches={p.Launches} emitted={p.EmittedNanoDeg} " +
                     $"planetary={p.PlanetaryPath}:{p.PlanetarySpaceportId}:{p.PlanetaryTicksDone} planetaryDone={p.PlanetaryDone} petal={p.PetalId}:{p.PetalTicksDone} maps={p.EnteredTheatres} gathered={p.TotalGathered.Raw} lost={p.UnitsLost} killed={p.UnitsKilled}" +
                     (sim.TopAge >= 3 ? $" flux={p.Flux.Raw} petalDone={p.PetalDone} greatBeam={p.GreatBeamId}:{p.GreatBeamTicksDone}:{p.GreatBeamWaitTicks} fluxYield={p.Modifier(Kardashev.Sim.Content.Stat.FluxYield)}" : "") +
                     (sim.TopAge >= 4 ? $" exotic={p.ExoticMatter.Raw} greatBeamDone={p.GreatBeamDone} stars={sim.StarsHeld(p.Index)}/{sim.TypeIIIThreshold}" +
                        $" typeIII={p.TypeIIIActive}:{p.TypeIIITicksDone}:{p.TypeIIIWaitTicks} brain={p.LayeredBrainId}:{p.LayeredBrainTicksDone}:{p.LayeredBrainWaitTicks}" : ""));
        // The units inside a Portal (lot 6d) are off the entity list: listed after it, with their route and transit.
        foreach (var (e, kind) in sim.Entities.Select(e => (e, "entity")).Concat(sim.InTransit.Select(e => (e, "transit"))))
            Line(sb, $"{kind} #{e.Id} {e.Kind}[{e.DefIndex}] p{e.Owner} theatre={e.Theatre} pos=({e.Position.X.Raw},{e.Position.Y.Raw}) hp={e.Hp} " +
                     $"order={e.Order} target={e.TargetId} targetPos=({e.TargetPos.X.Raw},{e.TargetPos.Y.Raw}) queued={e.OrderQueue.Count} " +
                     $"carry={e.CarryKind}:{e.CarryAmount.Raw} gather={e.GatherTargetId} amount={e.Amount} " +
                     $"complete={e.IsComplete} build={e.BuildProgress.Raw} prod={e.ProductionProgress.Raw} queue=[{string.Join(",", e.ProductionQueue)}] " +
                     $"research=[{string.Join(",", e.ResearchQueue)}]:{e.ResearchProgress.Raw} paid=[{string.Join(",", e.ResearchPaid)}]{ProductionPaid(sim, e)} rally=({e.RallyPoint?.X.Raw},{e.RallyPoint?.Y.Raw}) strike={e.StrikeUntilTick} shield={e.ShieldUntilTick}" +
                     $" stance={e.Stance} post=({e.Post.X.Raw},{e.Post.Y.Raw}) auto={e.AutoEngaged} march={e.MarchSpeed.Raw}" +
                     (e.PortalEntry != 0 || e.PortalExit != 0 || e.TransitTicks != 0 ? $" portal={e.PortalEntry}>{e.PortalExit}:{e.TransitTicks}" : "") +
                     (e.Occupants.Count > 0 ? $" occupants=[{string.Join(",", e.Occupants.Select(o => $"{o.UnitDef}:{o.Hp}:{(int)o.Stance}:{(int)o.CarryKind}:{o.CarryAmount.Raw}:{o.GatherTargetId}:{o.GatherSourceDef}:{o.GatherSourceIsFarm}:{o.GatherSourcePos.X.Raw},{o.GatherSourcePos.Y.Raw}"))}]" : ""));
        foreach (var r in sim.Ruins)
        {
            var work = new System.Text.StringBuilder();
            for (int p = 0; p < sim.Players.Count; p++)
                work.Append($" p{p}=study:{r.StudyEndsTick(p)},worker:{r.WorkerOf(p)},plunder:{r.IsPlundering(p)},ticks:{r.WorkTicksDone(p)}");
            Line(sb, $"ruin {r.Index} pillaged={r.Pillaged} by={r.PillagedBy} at={r.PillagedTick}{work}");
        }
        foreach (var s in sim.Siphons)
            Line(sb, $"siphon theatre={s.Theatre} star={s.Star} p{s.Player} left={s.TicksLeft} draining={s.Draining}");
        foreach (var d in sim.Debris)
            Line(sb, $"debris #{d.Id} theatre={d.Theatre} pos=({d.Position.X.Raw},{d.Position.Y.Raw}) mass={d.Mass} born={d.BornTick} expires={d.ExpiresTick}");
        foreach (var h in sim.Shells)
            Line(sb, $"shell #{h.Id} gun={h.GunId} p{h.Owner} unit={h.UnitDef} theatre={h.Theatre} from=({h.From.X.Raw},{h.From.Y.Raw}) to=({h.To.X.Raw},{h.To.Y.Raw}) target={h.TargetId} fired={h.FireTick} lands={h.ImpactTick}");
        return sb.ToString();
    }

    /// <summary>Line by line differences, at most <paramref name="max"/>. Empty when the dumps are identical.</summary>
    public static List<string> Diff(string a, string b, int max = 20)
    {
        var la = a.Split('\n');
        var lb = b.Split('\n');
        var diffs = new List<string>();
        for (int i = 0; i < System.Math.Max(la.Length, lb.Length) && diffs.Count < max; i++)
        {
            string x = i < la.Length ? la[i] : "<absent>";
            string y = i < lb.Length ? lb[i] : "<absent>";
            if (x != y) diffs.Add(string.Create(CultureInfo.InvariantCulture, $"ligne {i + 1}:\n  A: {x}\n  B: {y}"));
        }
        return diffs;
    }

    private static void Line(StringBuilder sb, string text) => sb.Append(text).Append('\n');
}
