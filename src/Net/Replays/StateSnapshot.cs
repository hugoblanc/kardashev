using System;
using System.IO;
using System.IO.Compression;
using Kardashev.Net.Protocol;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Replays;

/// <summary>
/// The whole state of a match at <see cref="Tick"/> (<see cref="Simulation.SaveState"/>), compressed, with its hash and the
/// build that wrote it. A save or a resumed network match starts from it instead of replaying every order since tick 0;
/// the orders stay alongside, for replays and desync diagnostics, and as the way back when a snapshot cannot be used.
/// </summary>
public sealed record StateSnapshot(int Tick, ulong Hash, string Build, byte[] Compressed)
{
    /// <summary>A snapshot is a few megabytes; more is a damaged or hostile one.</summary>
    public const int MaxBytes = 64 * 1024 * 1024;

    public static StateSnapshot Take(Simulation sim)
    {
        using var ms = new MemoryStream();
        // GZip rather than raw Deflate for its CRC: a damaged byte in a save is refused instead of loading a wrong state.
        using (var gzip = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true)) gzip.Write(sim.SaveState());
        return new StateSnapshot(sim.Tick, sim.ComputeHash(), SimBuild.Current, ms.ToArray());
    }

    /// <summary>
    /// The match of <paramref name="setup"/> at <see cref="Tick"/>, its hash checked; null with the reason when this snapshot
    /// cannot be used (another build, damaged, another state), and the caller replays the orders instead.
    /// </summary>
    public Simulation? TryRestore(MatchSetup setup, GameContent content, out string? why)
    {
        why = null;
        if (Build != SimBuild.Current) { why = $"instantané d'une autre version du jeu ({MessageLimits.TrimText(Build, 64)})"; return null; }
        try
        {
            var sim = Simulation.Create(setup, content);
            sim.LoadState(Inflate(Compressed));
            if (sim.Tick != Tick || sim.ComputeHash() != Hash) { why = $"instantané du tick {Tick} différent de l'état enregistré"; return null; }
            return sim;
        }
        catch (InvalidDataException e) { why = $"instantané illisible ({e.Message})"; return null; }
    }

    public void Write(BinaryWriter w)
    {
        w.Write(Tick);
        w.Write(Hash);
        w.Write(Build);
        w.Write(Compressed.Length);
        w.Write(Compressed);
    }

    /// <param name="maxTick">The last tick of the history it goes with: a snapshot from later than that is refused.</param>
    public static StateSnapshot Read(BinaryReader r, int maxTick)
    {
        int tick = r.ReadInt32();
        ulong hash = r.ReadUInt64();
        string build = MessageCodec.ReadText(r);
        int length = r.ReadInt32();
        if (tick < 0 || tick > maxTick || length < 0 || length > MaxBytes || length > r.BaseStream.Length - r.BaseStream.Position)
            throw new InvalidDataException("Bad state snapshot header.");
        return new StateSnapshot(tick, hash, build, r.ReadBytes(length));
    }

    /// <summary>Decompresses at most <see cref="MaxBytes"/>: a small hostile snapshot must not expand into gigabytes.</summary>
    private static byte[] Inflate(byte[] compressed)
    {
        using var gzip = new GZipStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (output.Length + read > MaxBytes) throw new InvalidDataException("snapshot too large");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
}
