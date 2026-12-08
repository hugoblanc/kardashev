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
/// A match in progress, saved as its replay (setup and every command so far) plus the options
/// the client needs to rebuild it (bots, test switches). Loading replays the commands without
/// rendering, so the reloaded state is the saved one by construction, checked by its hash.
/// </summary>
public sealed class SaveGame
{
    private const uint Magic = 0x5653444B; // "KDSV"
    // 2: the replay inside is format 6 (setup with MaxAge); the header refuses older saves with a French message.
    private const int FormatVersion = 2;
    private const int MaxOptions = 256;

    public required Replay Replay { get; init; }
    /// <summary>Client options (bot level, profiles, test switches), written in key order.</summary>
    public SortedDictionary<string, string> Options { get; init; } = new(System.StringComparer.Ordinal);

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
    }

    public static SaveGame Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (stream.Length - stream.Position < 8 || r.ReadUInt32() != Magic) throw new InvalidDataException("Ce fichier n'est pas une sauvegarde Kardashev.");
        int version = r.ReadInt32();
        if (version != FormatVersion) throw new InvalidDataException($"Format de sauvegarde {version} non pris en charge (attendu : {FormatVersion}).");
        // Past the header, any read failure means a damaged file: one French message for the player.
        try
        {
            var options = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int count = r.ReadInt32();
            if (count < 0 || count > MaxOptions) throw new InvalidDataException("Bad option count.");
            for (int i = 0; i < count; i++) options[MessageCodec.ReadText(r)] = MessageCodec.ReadText(r);
            return new SaveGame { Replay = Replay.Read(stream), Options = options };
        }
        catch (System.Exception ex) when (ex is InvalidDataException or EndOfStreamException or System.ArgumentException)
        {
            throw new InvalidDataException("Sauvegarde abîmée ou d'un format inconnu.", ex);
        }
    }

    /// <summary>
    /// Rebuilds the saved match up to its last tick and checks its hash. Throws
    /// <see cref="InvalidDataException"/> when the game content changed since the save or the state differs.
    /// </summary>
    /// <param name="bots">Bots of the match, freshly created: they think again through the match to resume with their memory.</param>
    /// <param name="afterStep">Called after each replayed tick (client statistics).</param>
    public Simulation Restore(GameContent content, IReadOnlyList<IBot>? bots = null,
                              System.Action<Simulation, IReadOnlyList<Command>>? afterStep = null)
    {
        var sim = Begin(content);
        CatchUp(sim, bots, afterStep);
        return sim;
    }

    /// <summary>First half of <see cref="Restore"/>: the match at tick 0, for a client that attaches its bots and views before <see cref="CatchUp"/>.</summary>
    public Simulation Begin(GameContent content)
    {
        if (ContentFingerprint.Compute(content) != Replay.ContentFingerprint)
            throw new InvalidDataException("La sauvegarde vient d'une autre version du contenu du jeu.");
        return Simulation.Create(Replay.Setup, content);
    }

    /// <summary>Second half of <see cref="Restore"/>: replays up to the saved tick, then checks the hash.</summary>
    public void CatchUp(Simulation sim, IReadOnlyList<IBot>? bots = null, System.Action<Simulation, IReadOnlyList<Command>>? afterStep = null)
    {
        ReplayPlayer.CatchUp(sim, Replay, bots, afterStep);
        ulong hash = sim.ComputeHash();
        if (hash != Replay.FinalHash)
            throw new InvalidDataException($"État rechargé différent de l'état sauvegardé au tick {sim.Tick} (empreinte {hash:x16} au lieu de {Replay.FinalHash:x16}).");
    }
}
