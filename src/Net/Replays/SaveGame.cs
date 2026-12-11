using System.Collections.Generic;
using System.IO;
using System.Text;
using Kardashev.Bots;
using Kardashev.Net.Protocol;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Net.Replays;

/// <summary>
/// A match in progress, saved as its replay (setup and every command so far), a snapshot of its state, and the options
/// the client needs to rebuild it (bots, test switches). Loading starts from the latest usable snapshot and replays only the
/// commands after it; without one (another build, an older save) it replays every command from tick 0. Either way the
/// reloaded state is checked against the saved hash.
/// </summary>
public sealed class SaveGame
{
    private const uint Magic = 0x5653444B; // "KDSV"
    // 2: the replay inside is format 6 (setup with MaxAge); the header refuses older saves with a French message.
    // 3: state snapshots and the client's state after the replay. A format 2 save still loads, by replaying all its commands.
    private const int FormatVersion = 3;
    private const int NoSnapshotsVersion = 2;
    private const int MaxSnapshots = 16;
    private const int MaxOptions = 256;
    private const int MaxClientStateBytes = 32 * 1024 * 1024;

    public required Replay Replay { get; init; }
    /// <summary>Client options (bot level, profiles, test switches), written in key order.</summary>
    public SortedDictionary<string, string> Options { get; init; } = new(System.StringComparer.Ordinal);
    /// <summary>States of the match at some ticks up to the saved one, oldest first: loading starts from the latest usable.</summary>
    public IReadOnlyList<StateSnapshot> Snapshots { get; init; } = [];
    /// <summary>
    /// What the client kept of the match at the saved tick and cannot rebuild without replaying it (the end screen's
    /// history); opaque here. Only of use when loading starts from a snapshot at the saved tick.
    /// </summary>
    public byte[]? ClientState { get; init; }

    /// <summary>Tick <see cref="Begin"/> started from: the snapshot's, or 0 when every command is replayed.</summary>
    public int ResumedFromTick { get; private set; }
    /// <summary>Why <see cref="Begin"/> did not use the latest snapshot (French, for the logs); null when it did or there was none.</summary>
    public string? SnapshotRefused { get; private set; }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        // Written aside then moved, so a crash mid-write never replaces the last good save with half a file.
        string temp = path + ".tmp";
        using (var file = File.Create(temp)) Write(file);
        File.Move(temp, path, overwrite: true);
    }

    public static SaveGame Load(string path)
    {
        using var file = File.OpenRead(path);
        return Read(file);
    }

    public void Write(Stream stream)
    {
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(Magic);
            w.Write(FormatVersion);
            w.Write(Options.Count);
            foreach (var (key, value) in Options) { w.Write(key); w.Write(value); }
        }
        Replay.Write(stream);
        using var tail = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        tail.Write(Snapshots.Count);
        foreach (var snapshot in Snapshots) snapshot.Write(tail);
        tail.Write(ClientState != null);
        if (ClientState != null) { tail.Write(ClientState.Length); tail.Write(ClientState); }
    }

    public static SaveGame Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (stream.Length - stream.Position < 8 || r.ReadUInt32() != Magic) throw new InvalidDataException("Ce fichier n'est pas une sauvegarde Kardashev.");
        int version = r.ReadInt32();
        if (version != FormatVersion && version != NoSnapshotsVersion) throw new InvalidDataException($"Format de sauvegarde {version} non pris en charge (attendu : {FormatVersion}).");
        // Past the header, any read failure means a damaged file: one French message for the player.
        try
        {
            var options = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int count = r.ReadInt32();
            if (count < 0 || count > MaxOptions) throw new InvalidDataException("Bad option count.");
            for (int i = 0; i < count; i++) options[MessageCodec.ReadText(r)] = MessageCodec.ReadText(r);
            var replay = Replay.Read(stream);
            var snapshots = new List<StateSnapshot>();
            byte[]? client = null;
            if (version != NoSnapshotsVersion)
            {
                int n = r.ReadInt32();
                if (n < 0 || n > MaxSnapshots) throw new InvalidDataException("Bad snapshot count.");
                for (int i = 0; i < n; i++) snapshots.Add(StateSnapshot.Read(r, replay.FinalTick));
                if (r.ReadBoolean())
                {
                    int length = r.ReadInt32();
                    if (length < 0 || length > MaxClientStateBytes || length > stream.Length - stream.Position) throw new InvalidDataException("Bad client state.");
                    client = r.ReadBytes(length);
                }
                if (stream.Position != stream.Length) throw new InvalidDataException("Trailing data.");
            }
            return new SaveGame { Replay = replay, Options = options, Snapshots = snapshots, ClientState = client };
        }
        catch (System.Exception ex) when (ex is InvalidDataException or EndOfStreamException or System.ArgumentException or System.FormatException)
        {
            throw new InvalidDataException("Sauvegarde abîmée ou d'un format inconnu.", ex);
        }
    }

    /// <summary>
    /// Rebuilds the saved match up to its last tick and checks its hash. Throws
    /// <see cref="InvalidDataException"/> when the game content changed since the save or the state differs.
    /// </summary>
    /// <param name="bots">
    /// Bots of the match, freshly created: they think through the commands replayed after the snapshot (none when it is at
    /// the saved tick), and otherwise start with an empty memory, as when an AI takes over a seat in a network match.
    /// </param>
    /// <param name="afterStep">Called after each replayed tick (client statistics).</param>
    public Simulation Restore(GameContent content, IReadOnlyList<IBot>? bots = null,
                              System.Action<Simulation, IReadOnlyList<Command>>? afterStep = null)
    {
        var sim = Begin(content);
        CatchUp(sim, bots, afterStep);
        return sim;
    }

    /// <summary>
    /// First half of <see cref="Restore"/>: the match at its latest usable snapshot (<see cref="ResumedFromTick"/>), or at
    /// tick 0, for a client that attaches its bots and views before <see cref="CatchUp"/>.
    /// </summary>
    public Simulation Begin(GameContent content)
    {
        if (ContentFingerprint.Compute(content) != Replay.ContentFingerprint)
            throw new InvalidDataException("La sauvegarde vient d'une autre version du contenu du jeu.");
        SnapshotRefused = null;
        for (int i = Snapshots.Count - 1; i >= 0; i--)
        {
            if (Snapshots[i].TryRestore(Replay.Setup, content, out string? why) is { } sim)
            {
                ResumedFromTick = sim.Tick;
                return sim;
            }
            SnapshotRefused ??= why;
        }
        ResumedFromTick = 0;
        return Simulation.Create(Replay.Setup, content);
    }

    /// <summary>Second half of <see cref="Restore"/>: replays from where <see cref="Begin"/> left up to the saved tick, then checks the hash.</summary>
    public void CatchUp(Simulation sim, IReadOnlyList<IBot>? bots = null, System.Action<Simulation, IReadOnlyList<Command>>? afterStep = null)
    {
        ReplayPlayer.CatchUp(sim, Replay, bots, afterStep);
        ulong hash = sim.ComputeHash();
        if (hash != Replay.FinalHash)
            throw new InvalidDataException($"État rechargé différent de l'état sauvegardé au tick {sim.Tick} (empreinte {hash:x16} au lieu de {Replay.FinalHash:x16}).");
    }
}
