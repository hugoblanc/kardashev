using System.Collections.Generic;
using System.IO;
using System.Text;
using Kardashev.Net.Protocol;
using Kardashev.Sim;

namespace Kardashev.Net.Replays;

/// <summary>Commands of one tick that had any. Ticks without commands are not stored.</summary>
public sealed record ReplayFrame(int Tick, byte[] Commands);

/// <summary>
/// Setup + every command + hash checkpoints: enough to replay a match exactly and to find the
/// first tick where a replay stops matching the original.
/// </summary>
public sealed class Replay
{
    private const uint Magic = 0x5052444B; // "KDRP"
    // 5: the state hash covers every field, so older checkpoints cannot match.
    // 6: the setup carries MaxAge.
    // 7: each seat carries its gathering bonus (Extreme AI). 6 is still read, with no bonus.
    private const int FormatVersion = 7;
    private const int MaxTicks = 24 * 3600 * Simulation.TicksPerSecond;

    public required string ContentFingerprint { get; init; }
    public required MatchSetup Setup { get; init; }
    public List<ReplayFrame> Frames { get; init; } = new();
    public List<(int Tick, ulong Hash)> Checkpoints { get; init; } = new();
    public int FinalTick { get; set; }
    public ulong FinalHash { get; set; }

    public void Save(string path)
    {
        using var file = File.Create(path);
        Write(file);
    }

    public static Replay Load(string path)
    {
        using var file = File.OpenRead(path);
        return Read(file);
    }

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(FormatVersion);
        w.Write(ContentFingerprint);
        MessageCodec.WriteSetup(w, Setup);
        w.Write(FinalTick);
        w.Write(FinalHash);
        w.Write(Checkpoints.Count);
        foreach (var (tick, hash) in Checkpoints) { w.Write(tick); w.Write(hash); }
        w.Write(Frames.Count);
        foreach (var f in Frames) { w.Write(f.Tick); w.Write(f.Commands.Length); w.Write(f.Commands); }
    }

    public static Replay Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("Not a Kardashev replay.");
        int version = r.ReadInt32();
        if (version != FormatVersion && version != 6) throw new InvalidDataException($"Replay format {version} is not supported (expected {FormatVersion}).");
        var replay = new Replay { ContentFingerprint = MessageCodec.ReadText(r), Setup = MessageCodec.ReadSetup(r, gatherBonus: version >= 7) };
        replay.FinalTick = r.ReadInt32();
        // No match lasts a day: a bigger tick is a damaged file, and replaying it would freeze the game.
        if (replay.FinalTick < 0 || replay.FinalTick > MaxTicks) throw new InvalidDataException($"Bad final tick {replay.FinalTick}.");
        replay.FinalHash = r.ReadUInt64();
        int checkpoints = r.ReadInt32();
        if (checkpoints < 0 || checkpoints > r.BaseStream.Length / 12) throw new InvalidDataException("Bad checkpoint count.");
        for (int i = 0; i < checkpoints; i++) replay.Checkpoints.Add((r.ReadInt32(), r.ReadUInt64()));
        int frames = r.ReadInt32();
        if (frames < 0 || frames > r.BaseStream.Length / 8) throw new InvalidDataException("Bad frame count.");
        for (int i = 0; i < frames; i++) replay.Frames.Add(new ReplayFrame(r.ReadInt32(), MessageCodec.ReadBlob(r)));
        return replay;
    }
}
