using System;
using System.Collections.Generic;
using Kardashev.Bots;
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
        CatchUp(sim, replay, afterStep: onTick == null ? null : (s, _) => onTick(s));
        return sim;
    }

    /// <summary>
    /// Advances <paramref name="sim"/> (built from the replay's setup) to <see cref="Replay.FinalTick"/>
    /// with the recorded commands. <paramref name="bots"/> think every tick as they did live, but their
    /// orders are dropped (the log already holds them): they resume with the memory they had.
    /// </summary>
    public static void CatchUp(Simulation sim, Replay replay, IReadOnlyList<IBot>? bots = null,
                               Action<Simulation, IReadOnlyList<Command>>? afterStep = null)
    {
        var empty = new List<Command>();
        int frame = 0;
        while (frame < replay.Frames.Count && replay.Frames[frame].Tick < sim.Tick) frame++;
        while (sim.Tick < replay.FinalTick)
        {
            if (bots != null) foreach (var bot in bots) bot.Think(sim);
            var commands = empty;
            if (frame < replay.Frames.Count && replay.Frames[frame].Tick == sim.Tick)
                commands = Command.Deserialize(replay.Frames[frame++].Commands);
            sim.Step(commands);
            afterStep?.Invoke(sim, commands);
        }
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
