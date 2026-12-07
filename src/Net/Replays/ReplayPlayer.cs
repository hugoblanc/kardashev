using System;
using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Replays;

/// <param name="FirstBadCheckpoint">First checkpoint tick whose hash differs, or null.</param>
public sealed record ReplayCheck(bool Ok, string Message, int FinalTick, ulong FinalHash, int? FirstBadCheckpoint);

public static class ReplayPlayer
{
    /// <summary>Replays from scratch, calling <paramref name="onTick"/> after each step (for a viewer).</summary>
    public static Simulation Play(Replay replay, GameContent content, Action<Simulation>? onTick = null)
    {
        var sim = Simulation.Create(replay.Setup, content);
        var empty = new List<Command>();
        int frame = 0;
        while (sim.Tick < replay.FinalTick)
        {
            var commands = empty;
            if (frame < replay.Frames.Count && replay.Frames[frame].Tick == sim.Tick)
                commands = Command.Deserialize(replay.Frames[frame++].Commands);
            sim.Step(commands);
            onTick?.Invoke(sim);
        }
        return sim;
    }

    /// <summary>Replays and compares every checkpoint and the final hash with the recorded ones.</summary>
    public static ReplayCheck Verify(Replay replay, GameContent content)
    {
        string fingerprint = ContentFingerprint.Compute(content);
        if (fingerprint != replay.ContentFingerprint)
            return new ReplayCheck(false, "Le replay a été enregistré avec un autre contenu de jeu.", 0, 0, null);

        var expected = new Dictionary<int, ulong>();
        foreach (var (tick, hash) in replay.Checkpoints) expected[tick] = hash;
        int? firstBad = null;
        var sim = Play(replay, content, s =>
        {
            if (firstBad == null && expected.TryGetValue(s.Tick, out ulong h) && h != s.ComputeHash()) firstBad = s.Tick;
        });
        ulong final = sim.ComputeHash();
        bool ok = final == replay.FinalHash && firstBad == null;
        string message = ok
            ? $"Replay conforme : tick {sim.Tick}, hash {final:x16}."
            : $"Replay divergent : hash final {final:x16} au lieu de {replay.FinalHash:x16}" +
              (firstBad != null ? $", premier écart au point de contrôle du tick {firstBad}." : ".");
        return new ReplayCheck(ok, message, sim.Tick, final, firstBad);
    }
}
