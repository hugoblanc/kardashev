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
    public static string Write(Simulation sim)
    {
        var sb = new StringBuilder();
        Line(sb, $"tick={sim.Tick} hash={sim.ComputeHash():x16} climate={sim.ClimateNanoDeg} tier={sim.ClimateTier} over={sim.IsOver} winner={sim.WinningTeam} victory={sim.Victory}");
        foreach (var p in sim.Players)
            Line(sb, $"player {p.Index} {p.Nation} team={p.Team} food={p.Food.Raw} materials={p.Materials.Raw} credits={p.Credits.Raw} " +
                     $"cohesion={p.Cohesion.Raw}/{p.CohesionTarget.Raw} riots={p.Rioting} pop={p.PopUsed}/{p.PopCap} energy={p.EnergyProduced}/{p.EnergyConsumed} defeated={p.Defeated} " +
                     $"genius={p.GeniusGauge.Raw}:{p.GeniusHosted}@{p.GeniusHostedTick} launches={p.Launches} emitted={p.EmittedNanoDeg} " +
                     $"planetary={p.PlanetaryPath}:{p.PlanetarySpaceportId}:{p.PlanetaryTicksDone} gathered={p.TotalGathered.Raw} lost={p.UnitsLost} killed={p.UnitsKilled}");
        foreach (var e in sim.Entities)
            Line(sb, $"entity #{e.Id} {e.Kind}[{e.DefIndex}] p{e.Owner} pos=({e.Position.X.Raw},{e.Position.Y.Raw}) hp={e.Hp} " +
                     $"order={e.Order} target={e.TargetId} targetPos=({e.TargetPos.X.Raw},{e.TargetPos.Y.Raw}) queued={e.OrderQueue.Count} " +
                     $"carry={e.CarryKind}:{e.CarryAmount.Raw} gather={e.GatherTargetId} amount={e.Amount} " +
                     $"complete={e.IsComplete} build={e.BuildProgress.Raw} prod={e.ProductionProgress.Raw} queue=[{string.Join(",", e.ProductionQueue)}] " +
                     $"research=[{string.Join(",", e.ResearchQueue)}]:{e.ResearchProgress.Raw} rally=({e.RallyPoint?.X.Raw},{e.RallyPoint?.Y.Raw}) strike={e.StrikeUntilTick}");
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

    public static string? FirstDifference(string a, string b) => Diff(a, b, 1).FirstOrDefault();

    private static void Line(StringBuilder sb, string text) => sb.Append(text).Append('\n');
}
