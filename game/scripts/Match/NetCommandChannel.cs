using System.Collections.Generic;
using System.Linq;
using Kardashev.Net.Lockstep;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Match;

/// <summary>
/// Network play: the lockstep session decides which commands run on which tick. Local orders leave a few ticks
/// ahead, a tick runs once every machine's orders for it arrived, and state hashes are compared every second.
/// </summary>
public sealed class NetCommandChannel(LockstepSession session, Simulation sim) : ICommandChannel
{
    private List<Command> _taken = [];

    public LockstepSession Session => session;

    /// <summary>Orders for a player of another machine are dropped: only that machine may give them.</summary>
    public void Submit(Command command)
    {
        if (session.LocalPlayers.Contains(command.Player)) session.SubmitLocal(command);
    }

    public bool TryTakeTick(int tick, List<Command> into)
    {
        if (!session.TryTakeNext(sim, out _taken)) return false;
        into.AddRange(_taken);
        return true;
    }

    public void TickDone(Simulation stepped) => session.CompleteTick(stepped, _taken);

    public int CatchUpTicks => session.CatchUpTicks;
}
