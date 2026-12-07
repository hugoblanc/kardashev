using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

public class PathProbe(ITestOutputHelper output)
{
    [Fact]
    public void Expensive_searches()
    {
        var players = new List<PlayerSetup> { new("usa", 0), new("china", 1), new("india", 2), new("eu", 3) };
        var sim = Simulation.Create(new MatchSetup { Seed = 1, MapSize = 96, Players = players });
        var bots = Enumerable.Range(0, 4).Select(p => BotFactory.CreateBot(BotLevel.Hard, p, BotProfile.Balanced, 1)).ToArray();
        var counts = new Dictionary<string, int>();
        int shown = 0;
        Simulation.DebugPath = s =>
        {
            var key = string.Join(" ", s.Split(' ').Where(w => !w.Contains('(') && !w.Contains(')') && !w.StartsWith("n=") && !w.StartsWith("len=") && !w.StartsWith("tgt=") && !w.StartsWith("ign=") && w != "from" && w != "to"));
            counts[key] = counts.GetValueOrDefault(key) + 1;
            if (shown++ < 15) output.WriteLine(s);
        };
        var cmds = new List<Command>();
        while (sim.Tick < 15 * 60 * 20 && !sim.IsOver)
        {
            cmds.Clear();
            foreach (var b in bots) cmds.AddRange(b.Think(sim));
            sim.Step(cmds);
        }
        Simulation.DebugPath = null;
        foreach (var kv in counts.OrderByDescending(kv => kv.Value)) output.WriteLine($"{kv.Value} x {kv.Key}");
        output.WriteLine($"searches {sim.PathStats.Searches}, avg {sim.PathStats.Expanded / sim.PathStats.Searches}");
    }
}
