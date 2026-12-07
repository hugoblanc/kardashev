using System.Collections.Generic;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Match;

/// <summary>Solo play: every submitted command runs on the next tick, sorted by player then issue order.</summary>
public sealed class LocalCommandChannel : ICommandChannel
{
    private readonly List<Command> _pending = new();

    public void Submit(Command command) => _pending.Add(command);

    public bool TryTakeTick(int tick, List<Command> into)
    {
        // Stable sort by player keeps each player's issue order, like the lockstep layer.
        var sorted = new List<Command>(_pending);
        for (int i = 1; i < sorted.Count; i++)
        {
            var c = sorted[i];
            int j = i - 1;
            while (j >= 0 && sorted[j].Player > c.Player) { sorted[j + 1] = sorted[j]; j--; }
            sorted[j + 1] = c;
        }
        into.AddRange(sorted);
        _pending.Clear();
        return true;
    }
}
