using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

public class EconomyProbe(ITestOutputHelper output)
{
    [Fact]
    public void Gathered_by_normal_bots()
    {
        var at = new[] { 5, 10, 15 };
        var sums = new double[at.Length];
        int games = 10;
        for (ulong seed = 1; seed <= (ulong)games; seed++)
        {
            var sim = Simulation.Create(new MatchSetup { Seed = seed });
            var bots = new[] { BotFactory.CreateBot(BotLevel.Normal, 0, BotProfile.Balanced, seed), BotFactory.CreateBot(BotLevel.Normal, 1, BotProfile.Balanced, seed) };
            var cmds = new List<Command>();
            for (int i = 0; i < at.Length; i++)
            {
                while (sim.Tick < at[i] * 60 * 20 && !sim.IsOver)
                {
                    cmds.Clear();
                    foreach (var b in bots) cmds.AddRange(b.Think(sim));
                    sim.Step(cmds);
                }
                sums[i] += (double)(sim.Players[0].TotalGathered.Raw + sim.Players[1].TotalGathered.Raw) / 65536 / 2;
            }
        }
        for (int i = 0; i < at.Length; i++) output.WriteLine($"gathered per player at {at[i]} min: {sums[i] / games:0}");
    }
}
