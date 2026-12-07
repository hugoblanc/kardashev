using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

public class DebugTrace(ITestOutputHelper output)
{
    [Fact(Skip = "manual debugging")]
    public void Trace_bot_workers()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 1 });
        var bots = new IBot[] { new BasicBot(0), new BasicBot(1) };
        var cmds = new List<Command>();
        for (int t = 0; t < 20 * 150; t++)
        {
            cmds.Clear();
            foreach (var b in bots) cmds.AddRange(b.Think(sim));
            foreach (var c in cmds.Where(c => c.Player == 0 && t > 20 * 100)) output.WriteLine($"t={t} CMD {c}");
            sim.Step(cmds);
            if (t > 20 * 100 && t % 10 == 0)
                foreach (var w in sim.UnitsOf(0, "worker").Take(3))
                    output.WriteLine($"t={t} #{w.Id} {w.Order} pos={w.Position} carry={w.CarryAmount} target={w.TargetId} path={w.Path.Count}/{w.PathIndex} rp={w.RepathCooldown}");
        }
    }
}
