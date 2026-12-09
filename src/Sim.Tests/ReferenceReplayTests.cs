using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Reference matches of ages 1 and 2: bot games recorded once (their commands and a state hash every
/// <see cref="HashInterval"/> ticks), then replayed from the commands alone. A refactor of the
/// simulation that changes nothing must reproduce every hash; the replay does not run the bots, so
/// a change to the bots never breaks it, a change to the rules always does.
/// To record again after a deliberate rule change: KARDASHEV_RECORD_REFERENCE=1 dotnet test --filter ReferenceReplayTests
/// </summary>
public class ReferenceReplayTests
{
    private const int HashInterval = 20;
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;

    /// <param name="Victory">How the match must end, when it was chosen for that ending (checked at replay).</param>
    /// <param name="EarthReturn">The match was chosen for a return to the Earth (a Capsule) during play (checked at replay).</param>
    public sealed record ReferenceMatch(string Name, MatchSetup Setup, (BotLevel Level, BotProfile Profile)[] Bots, int Minutes,
        VictoryKind? Victory = null, bool EarthReturn = false);

    public static readonly ReferenceMatch[] Matches =
    [
        new("1v1-normal-seed1", new MatchSetup { Seed = 1 },
            [(BotLevel.Normal, BotProfile.Balanced), (BotLevel.Normal, BotProfile.Balanced)], 20),
        new("1v1-hard-easy-highlands-seed7", new MatchSetup { Seed = 7, MapType = MapType.Highlands, Players = [new("china", 0), new("usa", 1)] },
            [(BotLevel.Hard, BotProfile.Predator), (BotLevel.Easy, BotProfile.Virtuous)], 18),
        new("2v2-lakes-seed3", new MatchSetup
            {
                Seed = 3, MapType = MapType.Lakes,
                Players = [new("usa", 0), new("china", 1), new("china", 0), new("usa", 1)],
            },
            [(BotLevel.Hard, BotProfile.Balanced), (BotLevel.Hard, BotProfile.Predator), (BotLevel.Normal, BotProfile.Virtuous), (BotLevel.Basic, BotProfile.Balanced)], 16),
        new("1v1-militaire-seed5", new MatchSetup { Seed = 5, Scenario = "militaire", MapSize = MapSizes.Medium },
            [(BotLevel.Hard, BotProfile.Virtuous), (BotLevel.Normal, BotProfile.Predator)], 10),
        // Age 2 guards. Since the ceiling of 500 (lot E3) no seed gives both in one match: a Petal victory at 23m58,
        // and a match where p0 loses the Earth (16m40), lands a Capsule (23m09) and loses it again, without a winner.
        new("1v1-orbite-seed1", new MatchSetup { Seed = 1, Scenario = "orbite", MaxAge = 2 },
            [(BotLevel.Normal, BotProfile.Balanced), (BotLevel.Normal, BotProfile.Balanced)], 30, VictoryKind.Petal),
        new("1v1-orbite-retour-seed4", new MatchSetup { Seed = 4, Scenario = "orbite", MaxAge = 2 },
            [(BotLevel.Normal, BotProfile.Balanced), (BotLevel.Normal, BotProfile.Balanced)], 30, EarthReturn: true),
        // Age 3 guard (lot 10): from the open system, the Grand Faisceau ends the match.
        new("1v1-systeme-seed5", new MatchSetup { Seed = 5, Scenario = "systeme", MaxAge = 3 },
            [(BotLevel.Normal, BotProfile.Balanced), (BotLevel.Normal, BotProfile.Balanced)], 45, VictoryKind.GreatBeam),
    ];

    // One nested class per group of matches: xUnit runs the tests of a class one after the other, and different
    // classes in parallel, so the replays no longer add up to one long class.

    public class Age1Duels
    {
        [Theory]
        [InlineData("1v1-normal-seed1")]
        [InlineData("1v1-hard-easy-highlands-seed7")]
        public void Reference_match_replays_with_identical_hashes(string name) => Replay(name);
    }

    public class Age1TeamsAndScenario
    {
        [Theory]
        [InlineData("2v2-lakes-seed3")]
        [InlineData("1v1-militaire-seed5")]
        public void Reference_match_replays_with_identical_hashes(string name) => Replay(name);
    }

    public class Age2
    {
        [Theory]
        [InlineData("1v1-orbite-seed1")]
        [InlineData("1v1-orbite-retour-seed4")]
        public void Reference_match_replays_with_identical_hashes(string name) => Replay(name);
    }

    public class Age3
    {
        [Theory]
        [InlineData("1v1-systeme-seed5")]
        public void Reference_match_replays_with_identical_hashes(string name) => Replay(name);
    }

    /// <summary>Every match of <see cref="Matches"/> is replayed by one of the nested classes, exactly once.</summary>
    [Fact]
    public void Every_reference_match_is_replayed_once()
    {
        var replayed = typeof(ReferenceReplayTests).GetNestedTypes()
            .SelectMany(t => t.GetMethods())
            .SelectMany(m => m.GetCustomAttributes(typeof(InlineDataAttribute), false).Cast<InlineDataAttribute>())
            .Select(a => (string)a.GetData(null!).Single()[0])
            .OrderBy(n => n, System.StringComparer.Ordinal);
        Assert.Equal(Matches.Select(m => m.Name).OrderBy(n => n, System.StringComparer.Ordinal), replayed);
    }

    private static void Replay(string name)
    {
        var match = Matches.Single(m => m.Name == name);
        var path = DataPath(match);
        if (Environment.GetEnvironmentVariable("KARDASHEV_RECORD_REFERENCE") == "1") Record(match, path);
        Assert.True(File.Exists(path), $"missing reference {path}: record it with KARDASHEV_RECORD_REFERENCE=1");

        var reference = Load(path);
        var sim = Simulation.Create(match.Setup);
        int checkpoints = 0;
        bool earthReturn = false;
        for (int t = 0; t < reference.Ticks; t++)
        {
            sim.Step(reference.Commands.TryGetValue(t, out var cmds) ? cmds : []);
            foreach (var ev in sim.Events)
                if (ev.Type == SimEventType.TheatreOpened && ev.C == Simulation.Ground) earthReturn = true;
            if (reference.Hashes.TryGetValue(sim.Tick, out var expected))
            {
                Assert.True(expected == sim.ComputeHash(), $"{name}: state differs from the reference at tick {sim.Tick} (first divergence)");
                checkpoints++;
            }
        }
        Assert.Equal(reference.Hashes.Count, checkpoints);
        Assert.Equal(reference.IsOver, sim.IsOver);
        Assert.Equal(reference.WinningTeam, sim.WinningTeam);
        if (match.Victory is { } victory) Assert.Equal(victory, sim.Victory);
        if (match.EarthReturn) Assert.True(earthReturn, $"{name}: no return to the Earth during the match");
    }

    // Recording -----------------------------------------------------------------------------------

    private static void Record(ReferenceMatch match, string path)
    {
        var sim = Simulation.Create(match.Setup);
        var bots = new IBot[match.Bots.Length];
        for (int p = 0; p < bots.Length; p++) bots[p] = BotFactory.CreateBot(match.Bots[p].Level, p, match.Bots[p].Profile, match.Setup.Seed);
        var sb = new StringBuilder();
        sb.Append("# ").Append(match.Name).Append('\n');
        var commands = new List<Command>();
        while (!sim.IsOver && sim.Tick < match.Minutes * TicksPerMinute)
        {
            commands.Clear();
            foreach (var bot in bots) commands.AddRange(bot.Think(sim));
            foreach (var c in commands) WriteCommand(sb, sim.Tick, c);
            sim.Step(commands);
            if (sim.Tick % HashInterval == 0) sb.Append("h ").Append(sim.Tick).Append(' ').Append(sim.ComputeHash().ToString("x16")).Append('\n');
        }
        sb.Append("end ").Append(sim.Tick).Append(' ').Append(sim.IsOver ? 1 : 0).Append(' ').Append(sim.WinningTeam)
          .Append(' ').Append(sim.ComputeHash().ToString("x16")).Append('\n');
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Create(path);
        using var gz = new GZipStream(file, CompressionLevel.SmallestSize);
        gz.Write(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private static void WriteCommand(StringBuilder sb, int tick, Command c)
    {
        var inv = CultureInfo.InvariantCulture;
        sb.Append("c ").Append(tick).Append(' ').Append((int)c.Type).Append(' ').Append(c.Player)
          .Append(' ').Append(c.TargetId).Append(' ').Append(c.TargetPos.X.Raw.ToString(inv)).Append(' ').Append(c.TargetPos.Y.Raw.ToString(inv))
          .Append(' ').Append(c.DefIndex).Append(' ').Append(c.TileX).Append(' ').Append(c.TileY).Append(' ').Append(c.Queued ? 1 : 0)
          .Append(' ').Append(c.Units.Length == 0 ? "-" : string.Join(",", c.Units)).Append('\n');
    }

    // Loading -------------------------------------------------------------------------------------

    private sealed record Reference(int Ticks, Dictionary<int, List<Command>> Commands, Dictionary<int, ulong> Hashes, bool IsOver, int WinningTeam);

    private static Reference Load(string path)
    {
        using var file = File.OpenRead(path);
        using var gz = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gz, Encoding.UTF8);
        var commands = new Dictionary<int, List<Command>>();
        var hashes = new Dictionary<int, ulong>();
        int ticks = 0; bool over = false; int winner = -1;
        while (reader.ReadLine() is { } line)
        {
            var f = line.Split(' ');
            switch (f[0])
            {
                case "c":
                    int tick = Int(f[1]);
                    if (!commands.TryGetValue(tick, out var list)) commands[tick] = list = new List<Command>();
                    list.Add(new Command
                    {
                        Type = (CommandType)Int(f[2]), Player = Int(f[3]), TargetId = Int(f[4]),
                        TargetPos = new FixVec2(Fix.FromRaw(long.Parse(f[5], CultureInfo.InvariantCulture)), Fix.FromRaw(long.Parse(f[6], CultureInfo.InvariantCulture))),
                        DefIndex = Int(f[7]), TileX = Int(f[8]), TileY = Int(f[9]), Queued = f[10] == "1",
                        Units = f[11] == "-" ? [] : f[11].Split(',').Select(Int).ToArray(),
                    });
                    break;
                case "h":
                    hashes[Int(f[1])] = ulong.Parse(f[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    break;
                case "end":
                    ticks = Int(f[1]); over = f[2] == "1"; winner = Int(f[3]);
                    hashes[ticks] = ulong.Parse(f[4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    break;
            }
        }
        return new Reference(ticks, commands, hashes, over, winner);
    }

    private static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    private static string DataPath(ReferenceMatch match, [CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "Data", $"reference-age{match.Setup.MaxAge}-{match.Name}.txt.gz");
}
