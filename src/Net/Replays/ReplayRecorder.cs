using System.Collections.Generic;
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

    /// <summary>Goes on recording after the end of <paramref name="earlier"/> (a reloaded save keeps its whole history).</summary>
    public ReplayRecorder(Replay earlier)
    {
        _replay = new Replay
        {
            ContentFingerprint = earlier.ContentFingerprint, Setup = earlier.Setup,
            Frames = earlier.Frames.FindAll(f => f.Tick < earlier.FinalTick),
            Checkpoints = earlier.Checkpoints.FindAll(c => c.Tick <= earlier.FinalTick),
        };
    }

    public void Record(ExecutedTick tick)
    {
        Record(tick.Tick, tick.Commands);
        if (tick.HashAfter is ulong hash) _replay.Checkpoints.Add((tick.Tick + 1, hash));
    }

    /// <summary>Commands that ran at <paramref name="tick"/> (solo play records here, without a lockstep session).</summary>
    public void Record(int tick, IReadOnlyList<Command> commands)
    {
        if (commands.Count > 0) _replay.Frames.Add(new ReplayFrame(tick, Command.Serialize(commands)));
    }

    /// <summary>A sealed copy at the current state of <paramref name="sim"/>; recording goes on.</summary>
    public Replay Snapshot(Simulation sim) => new()
    {
        ContentFingerprint = _replay.ContentFingerprint, Setup = _replay.Setup,
        Frames = new List<ReplayFrame>(_replay.Frames),
        Checkpoints = new List<(int, ulong)>(_replay.Checkpoints),
        FinalTick = sim.Tick, FinalHash = sim.ComputeHash(),
    };

    /// <summary>Seals the replay with the final state of <paramref name="sim"/>.</summary>
    public Replay Finish(Simulation sim)
    {
        _replay.FinalTick = sim.Tick;
        _replay.FinalHash = sim.ComputeHash();
        return _replay;
    }
}
