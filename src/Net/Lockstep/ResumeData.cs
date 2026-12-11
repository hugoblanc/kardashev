using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Kardashev.Net.Protocol;
using Kardashev.Bots;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

/// <summary>One seat's commands for a tick that has not run yet, as the wire carries them.</summary>
public sealed record PendingInput(int Seat, int Tick, byte[] Commands);

/// <summary>
/// Everything a machine needs to join a match at <see cref="Tick"/> instead of 0: a snapshot of the state when the sender
/// has one, the canonical commands of every tick already run (replayed without rendering after the snapshot, or from tick 0
/// without it), the inputs already known for the next ticks, and the seats that left. Sent by the host to a reconnecting
/// player, or to every guest when a saved match is resumed.
/// </summary>
public sealed record ResumeData
{
    /// <summary>A day of play compresses to a few megabytes: anything bigger is a damaged or hostile payload.</summary>
    public const int MaxBytes = 64 * 1024 * 1024;

    /// <summary>First tick the receiving machine runs live.</summary>
    public required int Tick { get; init; }
    /// <summary>First tick for which the receiving seat must send its commands: the host already holds the earlier ones.</summary>
    public required int NextSendTick { get; init; }
    /// <summary>Commands of the ticks before <see cref="Tick"/> that had any, in tick order.</summary>
    public required IReadOnlyList<ReplayFrame> Frames { get; init; }
    public IReadOnlyList<PendingInput> Pending { get; init; } = [];
    /// <summary>Seats gone for good, with the tick from which they send nothing.</summary>
    public IReadOnlyList<(int Seat, int FromTick)> Left { get; init; } = [];
    /// <summary>A state hash of the sender at or before <see cref="Tick"/>, checked while rebuilding. Tick -1 when none.</summary>
    public (int Tick, ulong Hash) Checkpoint { get; init; } = (-1, 0);
    /// <summary>The state at or before <see cref="Tick"/>, to start from instead of tick 0; null when the sender has none.</summary>
    public StateSnapshot? State { get; init; }

    /// <summary>
    /// The simulation to rebuild: at <see cref="State"/> when it can be used, else new at tick 0 (<paramref name="why"/> says
    /// why, for the logs), and every command is replayed by <see cref="Rebuild"/>.
    /// </summary>
    public Simulation Begin(MatchSetup setup, Kardashev.Sim.Content.GameContent content, out string? why)
    {
        why = null;
        return State?.TryRestore(setup, content, out why) ?? Simulation.Create(setup, content);
    }

    /// <summary>
    /// Advances <paramref name="sim"/>, from <see cref="Begin"/>, to <see cref="Tick"/> with the history, checking the
    /// sender's hash on the way. <paramref name="bots"/> of this machine think through the ticks replayed. Throws
    /// <see cref="InvalidDataException"/> when the rebuilt state differs.
    /// </summary>
    public void Rebuild(Simulation sim, IReadOnlyList<IBot>? bots = null, Action<Simulation, IReadOnlyList<Command>>? afterStep = null)
    {
        var replay = new Replay { ContentFingerprint = "", Setup = sim.Setup, Frames = Frames.ToList(), FinalTick = Tick };
        ReplayPlayer.CatchUp(sim, replay, bots, (s, commands) =>
        {
            if (s.Tick == Checkpoint.Tick && s.ComputeHash() != Checkpoint.Hash)
                throw new InvalidDataException($"État reconstruit différent de celui de l'hôte au tick {s.Tick}.");
            afterStep?.Invoke(s, commands);
        });
    }

    public byte[] Encode()
    {
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
        using (var w = new BinaryWriter(gz))
        {
            w.Write(Tick);
            w.Write(NextSendTick);
            w.Write(Checkpoint.Tick);
            w.Write(Checkpoint.Hash);
            w.Write(Frames.Count);
            foreach (var f in Frames) { w.Write(f.Tick); w.Write(f.Commands.Length); w.Write(f.Commands); }
            w.Write(Pending.Count);
            foreach (var p in Pending) { w.Write((byte)p.Seat); w.Write(p.Tick); w.Write(p.Commands.Length); w.Write(p.Commands); }
            w.Write(Left.Count);
            foreach (var (seat, from) in Left) { w.Write((byte)seat); w.Write(from); }
            w.Write(State != null);
            State?.Write(w);
        }
        return ms.ToArray();
    }

    /// <summary>Reads what <see cref="Encode"/> wrote. Throws <see cref="InvalidDataException"/> on anything malformed or out of bounds.</summary>
    public static ResumeData Decode(byte[] compressed, int seatCount)
    {
        try
        {
            var raw = Inflate(compressed);
            using var r = new BinaryReader(new MemoryStream(raw));
            int tick = r.ReadInt32(), nextSend = r.ReadInt32();
            var checkpoint = (r.ReadInt32(), r.ReadUInt64());
            if (tick < 0 || tick > MaxTick || nextSend < tick || nextSend > tick + InputBuffer.MaxTicksAhead || checkpoint.Item1 > tick)
                throw new InvalidDataException("Bad resume ticks.");
            var frames = new List<ReplayFrame>();
            int count = Count(r, 8);
            for (int i = 0; i < count; i++)
            {
                int t = r.ReadInt32();
                if (t < 0 || t >= tick || (frames.Count > 0 && t <= frames[^1].Tick)) throw new InvalidDataException("Bad frame tick.");
                frames.Add(new ReplayFrame(t, CheckedCommands(MessageCodec.ReadBlob(r))));
            }
            var pending = new List<PendingInput>();
            count = Count(r, 9);
            for (int i = 0; i < count; i++)
            {
                int seat = r.ReadByte(), t = r.ReadInt32();
                if (seat >= seatCount || t < tick || t > tick + InputBuffer.MaxTicksAhead) throw new InvalidDataException("Bad pending input.");
                pending.Add(new PendingInput(seat, t, CheckedCommands(MessageCodec.ReadBlob(r))));
            }
            var left = new List<(int, int)>();
            count = Count(r, 5);
            for (int i = 0; i < count; i++)
            {
                int seat = r.ReadByte(), from = r.ReadInt32();
                if (seat >= seatCount || from < 0) throw new InvalidDataException("Bad left seat.");
                left.Add((seat, from));
            }
            var state = r.ReadBoolean() ? StateSnapshot.Read(r, tick) : null;
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing resume data.");
            return new ResumeData { Tick = tick, NextSendTick = nextSend, Checkpoint = checkpoint, Frames = frames, Pending = pending, Left = left, State = state };
        }
        catch (Exception e) when (e is EndOfStreamException or InvalidDataException or IOException or FormatException)
        {
            throw new InvalidDataException("Historique de la partie illisible.", e);
        }
    }

    /// <summary>
    /// 24 hours of play: a history claiming more would make the client replay for ever on its main thread.
    /// </summary>
    public const int MaxTick = 24 * 3600 * Kardashev.Sim.Simulation.TicksPerSecond;

    /// <summary>Commands are decoded once here, so that a malformed blob fails now and not in the middle of the rebuild.</summary>
    private static byte[] CheckedCommands(byte[] blob)
    {
        try { Command.Deserialize(blob); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException("Bad commands in history.", e); }
        return blob;
    }

    private static int Count(BinaryReader r, int minBytesEach)
    {
        int n = r.ReadInt32();
        if (n < 0 || n > (r.BaseStream.Length - r.BaseStream.Position) / minBytesEach) throw new InvalidDataException("Bad count.");
        return n;
    }

    /// <summary>Decompresses at most <see cref="MaxBytes"/>: a small hostile payload must not expand into gigabytes.</summary>
    private static byte[] Inflate(byte[] compressed)
    {
        using var gz = new GZipStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = gz.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (output.Length + read > MaxBytes) throw new InvalidDataException("Resume data too large.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
}
