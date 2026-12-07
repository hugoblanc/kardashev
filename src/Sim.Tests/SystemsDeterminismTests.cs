using System.Collections.Generic;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;

namespace Kardashev.Sim.Tests;

public class SystemsDeterminismTests
{
    /// <summary>
    /// Virtuous against predator uses every new command (decrees, research, launches, genius) and the
    /// RNG-driven strikes: a replay of the serialized commands must land on the same hash.
    /// </summary>
    [Fact]
    public void Virtuous_against_predator_replays_to_the_same_hash()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3 });
        var bots = new IBot[] { new BasicBot(0, BotProfile.Virtuous), new BasicBot(1, BotProfile.Predator) };
        var frames = new List<byte[]>();
        var types = new HashSet<CommandType>();
        for (int t = 0; t < 20 * 60 * 16 && !sim.IsOver; t++)
        {
            var cmds = bots.SelectMany(b => b.Think(sim)).ToList();
            foreach (var c in cmds) types.Add(c.Type);
            frames.Add(Command.Serialize(cmds));
            sim.Step(cmds);
        }

        var replay = Simulation.Create(new MatchSetup { Seed = 3 });
        foreach (var frame in frames) replay.Step(Command.Deserialize(frame));

        Assert.Equal(sim.ComputeHash(), replay.ComputeHash());
        Assert.Contains(CommandType.SetDecree, types);
        Assert.Contains(CommandType.Research, types);
    }
}
