using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Net.Replays;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Game;

/// <summary>
/// Saving and resuming a solo match. A save is the match's command log (src/Net replays) with a snapshot of its state:
/// loading starts from the snapshot and replays the commands after it without rendering (all of them when the snapshot
/// cannot be used), so the state is exact, and the hash check proves it.
/// </summary>
public sealed partial class MatchScene
{
    /// <summary>F9: the player asks to reload the quick save (Main swaps the match).</summary>
    public event Action? LoadRequested;
    public MatchOptions Options => _options;
    /// <summary>Wall time of the snapshot's load and the replay when this match was loaded from a save, else zero.</summary>
    public TimeSpan RestoreTime { get; private set; }
    /// <summary>Wall time of <see cref="SaveGame.Begin"/>, measured by <see cref="Setup"/> (the snapshot's load).</summary>
    private TimeSpan _beginTime;

    private ReplayRecorder _recorder = null!;

    private void StartRecording(GameContent content, SaveGame? save)
    {
        if (save != null)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            NoteResignsBefore(save.Replay.Frames, save.ResumedFromTick);
            ResumeStats(save);
            save.CatchUp(_sim, Driver.Bots, (sim, commands) =>
            {
                Driver.NoteResigns(commands);
                _stats.Observe(sim.Events);
            });
            RestoreTime = _beginTime + clock.Elapsed;
            GD.Print($"sauvegarde reprise en {RestoreTime.TotalMilliseconds:0} ms : " + (save.ResumedFromTick > 0
                ? $"instantané du tick {save.ResumedFromTick}, {save.Replay.FinalTick - save.ResumedFromTick} ticks rejoués"
                : $"{save.Replay.FinalTick} ticks rejoués depuis le début") + (save.SnapshotRefused is { } why ? $" ({why})" : ""));
        }
        _recorder = save != null ? new ReplayRecorder(save.Replay) : new ReplayRecorder(_sim.Setup, content);
        Driver.TickExecuted += _recorder.Record;
    }

    /// <summary>
    /// The end screen's history up to the saved tick, when loading started there (no event is replayed); otherwise the
    /// replay rebuilds it, tick by tick.
    /// </summary>
    private void ResumeStats(SaveGame save)
    {
        if (save.ResumedFromTick == 0 || save.ResumedFromTick != save.Replay.FinalTick) return;
        if (save.ClientState is not { } history || !_stats.Load(history))
            GD.PushWarning("historique de la partie absent de la sauvegarde : les courbes de fin commencent à la reprise");
    }

    /// <summary>The resigns of the ticks a snapshot skipped: the end screen tells a resign from a defeat.</summary>
    private void NoteResignsBefore(IEnumerable<ReplayFrame> frames, int tick)
    {
        foreach (var frame in frames)
        {
            if (frame.Tick >= tick) break;
            Driver.NoteResigns(Kardashev.Sim.Commands.Command.Deserialize(frame.Commands));
        }
    }

    public void RequestLoad() => LoadRequested?.Invoke();

    private readonly DateTime _startedAt = DateTime.Now;
    private int _archivedTick = -1;
    /// <summary>The replay written last by <see cref="ArchiveReplay"/>, for the self-test.</summary>
    public string? ArchivedReplay { get; private set; }

    /// <summary>
    /// The whole solo match into user://replays (<see cref="MatchArchive"/>): at its end, and when the player leaves it.
    /// A network match is the host's to save; a map sandbox is not a match.
    /// </summary>
    public void ArchiveReplay()
    {
        if (_sim == null || Driver == null || !Driver.IsSolo || TheatreSandbox || _sim.Tick == 0 || _sim.Tick == _archivedTick) return;
        try
        {
            // A replay is watched from its start: no snapshot of the state, which would only make it bigger.
            var save = CreateSave(withState: false);
            // The analysis server (src/Analysis.Mcp) names the version of a match it cannot replay.
            save.Options["version"] = Kardashev.Net.SimBuild.Current;
            ArchivedReplay = MatchArchive.Write(save, _startedAt, _options.Watch != null) ?? ArchivedReplay;
            _archivedTick = _sim.Tick;
            if (ArchivedReplay != null) GD.Print($"replay : {ArchivedReplay} (tick {_sim.Tick}, empreinte {_sim.ComputeHash():x16})");
        }
        catch (Exception ex) // also runs on leaving the match: a failed replay must never break the way out
        {
            GD.PushWarning($"replay non enregistré : {ex.Message}");
        }
    }

    public override void _ExitTree() => ArchiveReplay();

    /// <summary>The match as it stands, with what the client needs to rebuild it, and a snapshot of its state to resume fast.</summary>
    public SaveGame CreateSave(bool withState = true) => new()
    {
        Replay = _recorder.Snapshot(_sim),
        Options = _net == null ? SaveOptions.From(_options) : Network.NetSaves.Options(_options, _net.Session, _net.Launch),
        Snapshots = withState && !_sim.IsSandbox ? [StateSnapshot.Take(_sim)] : [],
        ClientState = withState ? _stats.Save() : null,
    };
}

/// <summary>
/// The client options a save carries. The map (size, type), nations, teams, starting resources,
/// planetary victory, max age and scenario come from the replay's setup; the save adds who plays each seat.
/// </summary>
public static class SaveOptions
{
    public static SortedDictionary<string, string> From(MatchOptions o)
    {
        var options = Common(o);
        // A watched match comes back watched, seat 0 played by its AI (its level is the first of "levels").
        if (o.Watch != null) options["watch"] = bool.TrueString;
        return options;
    }

    private static SortedDictionary<string, string> Common(MatchOptions o) => new(StringComparer.Ordinal)
    {
        // One level per seat, "human" for the local player: "human,Easy,Hard,Normal".
        ["levels"] = string.Join(",", o.Seats.Select(s => s.Bot?.ToString() ?? "human")),
        ["speed"] = o.Speed.ToString(CultureInfo.InvariantCulture),
        ["foe-profile"] = o.FoeProfile.ToString(),
        ["human-profile"] = o.HumanBotProfile.ToString(),
        ["autoplay"] = o.Autoplay.ToString(),
        ["passive-foe"] = o.PassiveFoe.ToString(),
        ["rich"] = o.Rich.ToString(),
        ["reveal"] = o.RevealMap.ToString(),
    };

    public static MatchOptions ToOptions(SaveGame save)
    {
        var setup = save.Replay.Setup;
        var o = save.Options;
        var levels = o.GetValueOrDefault("levels", "").Split(',');
        bool watched = o.GetValueOrDefault("watch") == bool.TrueString;
        var seats = setup.Players.Select((p, i) => new SeatOptions(p.Nation, p.Team,
            i == MatchScene.LocalPlayer && !watched ? null
            : i < levels.Length && Enum.GetNames<BotLevel>().Contains(levels[i]) ? Enum.Parse<BotLevel>(levels[i]) : BotLevel.Easy)).ToList();
        return new MatchOptions
        {
            Seed = setup.Seed,
            Seats = seats,
            MapSize = setup.MapSize,
            MapType = setup.MapType,
            StartingResources = setup.StartingResources,
            PlanetaryVictory = setup.PlanetaryVictory,
            MaxAge = setup.MaxAge,
            Scenario = setup.Scenario,
            Speed = double.TryParse(o.GetValueOrDefault("speed"), NumberStyles.Float, CultureInfo.InvariantCulture, out var speed) && speed > 0 ? speed : 1.0,
            FoeProfile = Enum.TryParse<BotProfile>(o.GetValueOrDefault("foe-profile"), out var foe) ? foe : BotProfile.Balanced,
            HumanBotProfile = Enum.TryParse<BotProfile>(o.GetValueOrDefault("human-profile"), out var human) ? human : BotProfile.Balanced,
            Autoplay = o.GetValueOrDefault("autoplay") == bool.TrueString,
            Director = o.GetValueOrDefault("autoplay") == bool.TrueString && !watched,
            PassiveFoe = o.GetValueOrDefault("passive-foe") == bool.TrueString,
            Rich = o.GetValueOrDefault("rich") == bool.TrueString,
            RevealMap = o.GetValueOrDefault("reveal") == bool.TrueString,
            Watch = watched ? new Watch.WatchSettings() : null,
        };
    }
}
