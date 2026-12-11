using Kardashev.Bots;
using Kardashev.Net;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;

namespace Kardashev.Analysis.Tests;

/// <summary>
/// A match of two bots played once for the whole class, recorded as the game archives it (game/scripts/Game/MatchArchive.cs):
/// the replay without state snapshot, the seats' levels with "human" at seat 0, and the version. Seat 1 resigns at the end.
/// </summary>
public sealed class RecordedMatch : IDisposable
{
    /// <summary>The test classes that share the match (played once: it takes the bots a few seconds).</summary>
    public const string Collection = "partie de bots enregistrée";
    public const string Id = "partie-2026-01-02_10-00-00";
    public const int Minutes = 9;

    public string Folder { get; } = Directory.CreateTempSubdirectory("kardashev-analyse-").FullName;
    public string Path => System.IO.Path.Combine(Folder, Id + GameLibrary.Extension);
    /// <summary>The match as it stood at its end, to check the figures the analysis finds by replaying it.</summary>
    public Simulation Final { get; }
    public SaveGame Save { get; }

    public RecordedMatch()
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 7, Scenario = "militaire" };
        var sim = Simulation.Create(setup, content);
        IBot[] bots = [BotFactory.CreateBot(BotLevel.Normal, 0, BotProfile.Balanced, 7), BotFactory.CreateBot(BotLevel.Hard, 1, BotProfile.Predator, 7)];
        var recorder = new ReplayRecorder(setup, content);
        var commands = new List<Command>();
        for (int i = 0; i < Minutes * 60 * Simulation.TicksPerSecond && !sim.IsOver; i++)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            recorder.Record(sim.Tick, commands);
            sim.Step(commands);
        }
        if (!sim.IsOver)
        {
            var resign = new List<Command> { Command.Resign(1) };
            recorder.Record(sim.Tick, resign);
            sim.Step(resign);
        }
        Final = sim;
        Save = new SaveGame
        {
            Replay = recorder.Snapshot(sim),
            Options = { ["levels"] = "human,Hard", ["version"] = SimBuild.Current, ["speed"] = "1" },
        };
        Save.Save(Path);
    }

    /// <summary>The same save, changed, written under <paramref name="id"/> in <paramref name="folder"/>.</summary>
    public void WriteVariant(string folder, string id, Func<Replay, Replay> change, string? version = null)
    {
        var save = new SaveGame { Replay = change(Save.Replay), Options = new(Save.Options, StringComparer.Ordinal) };
        if (version != null) save.Options["version"] = version;
        save.Save(System.IO.Path.Combine(folder, id + GameLibrary.Extension));
    }

    public static Replay Copy(Replay r, string? fingerprint = null, ulong? hash = null, string? nation = null) => new()
    {
        ContentFingerprint = fingerprint ?? r.ContentFingerprint,
        Setup = nation == null ? r.Setup : WithNation(r.Setup, nation),
        Frames = r.Frames,
        Checkpoints = r.Checkpoints,
        FinalTick = r.FinalTick,
        FinalHash = hash ?? r.FinalHash,
    };

    private static MatchSetup WithNation(MatchSetup setup, string nation) =>
        setup with { Players = [setup.Players[0] with { Nation = nation }, .. setup.Players.Skip(1)] };

    public void Dispose() => Directory.Delete(Folder, recursive: true);
}

[CollectionDefinition(RecordedMatch.Collection)]
public sealed class RecordedMatchCollection : ICollectionFixture<RecordedMatch>;
