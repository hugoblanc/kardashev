using Kardashev.Net.Lockstep;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Replays;

/// <summary>Builds a replay from the ticks a session executes. Works the same offline and online.</summary>
public sealed class ReplayRecorder
{
    private readonly Replay _replay;

    public ReplayRecorder(MatchSetup setup, GameContent content)
    {
        _replay = new Replay { ContentFingerprint = ContentFingerprint.Compute(content), Setup = setup };
    }

    public static ReplayRecorder Attach(LockstepSession session, GameContent content)
    {
        var recorder = new ReplayRecorder(session.Match.Setup, content);
        session.TickExecuted += recorder.Record;
        return recorder;
    }

    public void Record(ExecutedTick tick)
    {
        if (tick.Commands.Count > 0) _replay.Frames.Add(new ReplayFrame(tick.Tick, Command.Serialize(tick.Commands)));
        if (tick.HashAfter is ulong hash) _replay.Checkpoints.Add((tick.Tick + 1, hash));
    }

    /// <summary>Seals the replay with the final state of <paramref name="sim"/>.</summary>
    public Replay Finish(Simulation sim)
    {
        _replay.FinalTick = sim.Tick;
        _replay.FinalHash = sim.ComputeHash();
        return _replay;
    }
}
