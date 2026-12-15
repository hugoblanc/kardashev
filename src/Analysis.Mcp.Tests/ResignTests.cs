using Kardashev.Analysis.Mcp;
using Kardashev.Net;
using Kardashev.Net.Replays;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Analysis.Tests;

/// <summary>
/// A scripted match like the one that misled the analysis (replay partie-2026-12-14_18-17-08): J1 builds a lone Base
/// militaire ahead of its base, both armies meet between the bases, then the player (J0) resigns with workers and
/// buildings left. The abandon must be told as such, and the fight placed out of every base.
/// </summary>
public sealed class ResignedMatch : IDisposable
{
    public const string Id = "partie-2026-01-03_10-00-00";
    public string Folder { get; } = Directory.CreateTempSubdirectory("kardashev-analyse-").FullName;
    public Simulation Final { get; }
    /// <summary>J0's units lost in fights, just before it resigned.</summary>
    public int LossesBeforeResign { get; }
    public int ResignTick { get; }
    /// <summary>J0's workers and buildings just before it resigned.</summary>
    public int WorkersLeft { get; }
    public int BuildingsLeft { get; }
    /// <summary>The lone Base militaire of J1, ahead of its base: where it stood, and how far its headquarters is.</summary>
    public (int X, int Y) Outpost { get; }
    public int OutpostToHeadquarters { get; }
    /// <summary>Where the units that died in the fight last stood.</summary>
    public List<(int X, int Y)> Deaths { get; } = new();

    public ResignedMatch()
    {
        var content = GameContent.CreateDefault();
        var setup = new MatchSetup { Seed = 7, Scenario = "militaire" };
        var sim = Simulation.Create(setup, content);
        var recorder = new ReplayRecorder(setup, content);
        void Step(List<Command> commands)
        {
            recorder.Record(sim.Tick, commands);
            sim.Step(commands);
        }

        int hq = content.Buildings.IndexOf("hq"), barracks = content.Buildings.IndexOf("barracks");
        (int X, int Y) Home(int p) => sim.Entities.Where(e => e.Owner == p && e.DefIndex == hq && e.Kind == EntityKind.Building)
            .Select(e => (e.Position.X.ToIntFloor(), e.Position.Y.ToIntFloor())).First();
        var h0 = Home(0);
        var h1 = Home(1);
        var centre = ((h0.X + h1.X) / 2, (h0.Y + h1.Y) / 2);
        int[] Units(int p, Func<UnitDef, bool> which) =>
            sim.Entities.Where(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Unit && which(sim.UnitDef(e))).Select(e => e.Id).ToArray();
        var startBarracks = sim.Entities.Where(e => e.DefIndex == barracks && e.Kind == EntityKind.Building).Select(e => e.Id).ToHashSet();
        Entity? Outposted() => sim.Entities.FirstOrDefault(e => e.Owner == 1 && e.DefIndex == barracks && e.Kind == EntityKind.Building && !startBarracks.Contains(e.Id));

        // J1 sends four workers to raise a Base militaire a third of the way from the centre to its headquarters.
        var builders = Units(1, u => u.CanGather).Take(4).ToArray();
        for (int attempt = 0; attempt < 12 && Outposted() == null; attempt++)
        {
            int tx = centre.Item1 + (h1.X - centre.Item1) / 3 + attempt % 4 - 2, ty = centre.Item2 + (h1.Y - centre.Item2) / 3 + attempt / 4 * 2 - 2;
            Step([Command.Build(1, builders, barracks, tx, ty)]);
            for (int i = 0; i < 5; i++) Step([]);
        }
        var site = Outposted() ?? throw new InvalidOperationException("the Base militaire ahead could not be placed");
        Outpost = (site.Position.X.ToIntFloor(), site.Position.Y.ToIntFloor());
        OutpostToHeadquarters = System.Math.Max(System.Math.Abs(Outpost.X - h1.X), System.Math.Abs(Outpost.Y - h1.Y));
        for (int i = 0; i < 90 * Simulation.TicksPerSecond && !site.IsComplete; i++) Step([]);

        // Both armies march on the centre and fight there, until enough of them died to make a battle.
        var centrePos = FixVec2.TileCenter(centre.Item1, centre.Item2);
        Step([Command.AttackMove(0, Units(0, u => !u.CanGather && u.Damage > 0), centrePos), Command.AttackMove(1, Units(1, u => !u.CanGather && u.Damage > 0), centrePos)]);
        int lost = 0;
        var seen = new Dictionary<int, (int X, int Y)>();
        void Fight()
        {
            Step([]);
            foreach (var e in sim.Entities.Where(e => e.Kind == EntityKind.Unit)) seen[e.Id] = (e.Position.X.ToIntFloor(), e.Position.Y.ToIntFloor());
            foreach (var ev in sim.Events)
                if (ev.Type == SimEventType.EntityDied && seen.TryGetValue(ev.A, out var at)) Deaths.Add(at);
        }
        for (int i = 0; i < 4 * 60 * Simulation.TicksPerSecond && lost < 10; i++)
        {
            Fight();
            lost = sim.Players[0].UnitsLost + sim.Players[1].UnitsLost;
        }
        for (int i = 0; i < 5 * Simulation.TicksPerSecond; i++) Fight();

        LossesBeforeResign = sim.Players[0].UnitsLost;
        WorkersLeft = Units(0, u => u.CanGather).Length;
        BuildingsLeft = sim.Entities.Count(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building);
        ResignTick = sim.Tick;
        Step([Command.Resign(0)]);
        Final = sim;
        new SaveGame
        {
            Replay = recorder.Snapshot(sim),
            Options = { ["levels"] = "human,Normal", ["version"] = SimBuild.Current, ["speed"] = "1" },
        }.Save(Path.Combine(Folder, Id + GameLibrary.Extension));
    }

    public void Dispose() => Directory.Delete(Folder, recursive: true);
}

public sealed class ResignTests(ResignedMatch match) : IClassFixture<ResignedMatch>
{
    private AnalysisTools Tools() => new(new AnalysisCache(new GameLibrary(match.Folder)));

    [Fact]
    public void The_scripted_match_is_what_the_test_says()
    {
        Assert.True(match.Final.IsOver);
        Assert.Equal(1, match.Final.WinningTeam);
        Assert.True(match.WorkersLeft > 0 && match.BuildingsLeft > 0);
        // A lone barracks well ahead of its base: the old reading (any building within 12 tiles) took the fight for J1's base.
        Assert.True(match.OutpostToHeadquarters > 12, $"Base militaire à {match.OutpostToHeadquarters} cases du Centre");
        int near = match.Deaths.Count(d => System.Math.Max(System.Math.Abs(d.X - match.Outpost.X), System.Math.Abs(d.Y - match.Outpost.Y)) <= 12);
        Assert.True(match.Deaths.Count >= 8 && near * 3 >= match.Deaths.Count, $"{near} morts sur {match.Deaths.Count} à 12 cases ou moins de la Base militaire avancée");
    }

    [Fact]
    public void A_resign_is_told_as_an_abandon_and_not_as_a_defeat_in_a_fight()
    {
        var tools = Tools();
        string summary = tools.GameSummary(ResignedMatch.Id);
        string clock = Report.Clock(match.ResignTick);
        Assert.Contains($"Issue : défaite par abandon à {clock}, victoire de J1", summary);
        Assert.Contains($"| Issue | abandon à {clock} |", summary);

        string events = tools.GameEvents(ResignedMatch.Id, ["defaite", "fin"]);
        Assert.Contains($"J0 abandonne la partie : ce qui lui restait disparaît d'un coup ({match.WorkersLeft} ouvriers", events);
        Assert.DoesNotContain("J0 est vaincu", events);
        Assert.Contains("victoire de l'équipe 1 (J1) par abandon de J0", events);

        string timeline = tools.GameTimeline(ResignedMatch.Id);
        Assert.Contains(" ABANDON |", timeline);
        Assert.DoesNotContain("VAINCU", timeline);
    }

    /// <summary>
    /// Non-regression guard: the simulation's defeat emits no death and counts no loss (Simulation.Defeat), so a resign never
    /// changed the figures; only the story told about them was wrong.
    /// </summary>
    [Fact]
    public void What_vanishes_with_a_resign_is_not_counted_as_lost()
    {
        var a = new AnalysisCache(new GameLibrary(match.Folder)).Get(ResignedMatch.Id);
        var last = a.Minutes[^1].Players[0];
        Assert.True(last.Defeated);
        Assert.Equal(0, last.Workers);
        Assert.Equal(match.LossesBeforeResign, last.Losses);
        Assert.Equal(match.ResignTick, a.Totals[0].ResignedTick);
        Assert.Equal(0, last.BuildingsLost);
        Assert.DoesNotContain(a.Events, e => e.Kind == "batiment_perdu");
    }

    [Fact]
    public void A_fight_between_the_bases_is_placed_out_of_them()
    {
        var battles = new AnalysisCache(new GameLibrary(match.Folder)).Get(ResignedMatch.Id).Events.Where(e => e.Kind == "bataille").ToList();
        Assert.NotEmpty(battles);
        foreach (var b in battles)
        {
            Assert.Contains("hors des bases", b.Text);
            Assert.DoesNotContain("dans la base", b.Text);
        }
    }
}

/// <summary>Who resigns, and when: the outcome of the winner's side, and of a team that plays on without its player.</summary>
public sealed class ResignOutcomeTests : IDisposable
{
    private const string Id = "partie-2026-01-04_10-00-00";
    private readonly string _folder = Directory.CreateTempSubdirectory("kardashev-analyse-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A match where nobody plays but the given seats resign at the given seconds, in that order; seat 0 is the player.</summary>
    private GameAnalysis Play(MatchSetup setup, params (int Second, int Seat)[] resigns)
    {
        var content = GameContent.CreateDefault();
        var sim = Simulation.Create(setup, content);
        var recorder = new ReplayRecorder(setup, content);
        foreach (var (second, seat) in resigns)
        {
            while (sim.Tick < second * Simulation.TicksPerSecond) { recorder.Record(sim.Tick, []); sim.Step([]); }
            List<Command> resign = [Command.Resign(seat)];
            recorder.Record(sim.Tick, resign);
            sim.Step(resign);
        }
        Assert.True(sim.IsOver);
        new SaveGame
        {
            Replay = recorder.Snapshot(sim),
            Options = { ["levels"] = string.Join(",", setup.Players.Select((_, i) => i == 0 ? "human" : "Normal")), ["version"] = SimBuild.Current, ["speed"] = "1" },
        }.Save(Path.Combine(_folder, Id + GameLibrary.Extension));
        return new AnalysisCache(new GameLibrary(_folder)).Get(Id);
    }

    [Fact]
    public void The_winner_is_told_its_opponent_resigned()
    {
        var a = Play(new MatchSetup { Seed = 3 }, (20, 1));
        Assert.Equal("par abandon de J1", a.HowWon);
        Assert.Equal("victoire (J0 (États-Unis, vous)) par abandon de J1", Report.Outcome(a));
        Assert.Contains(a.Events, e => e.Kind == "fin" && e.Text.EndsWith("victoire de l'équipe 0 (J0) par abandon de J1"));
    }

    [Fact]
    public void A_player_who_resigns_while_its_ally_plays_on_loses_with_its_team()
    {
        var setup = new MatchSetup { Seed = 3, Players = [new("usa", 0), new("china", 0), new("france", 1), new("japan", 1)] };
        var a = Play(setup, (20, 0), (40, 1));
        // The match ended when the ally resigned: the player's own abandon, earlier, did not end it.
        Assert.Equal("par abandon de J1", a.HowWon);
        Assert.Equal(20 * Simulation.TicksPerSecond, a.Totals[0].ResignedTick);
        Assert.StartsWith("défaite, victoire de J2 ", Report.Outcome(a));
        Assert.EndsWith("par abandon de J1 (abandon de J0 à 0:20)", Report.Outcome(a));
        Assert.Single(a.Events, e => e.Kind == "defaite" && e.Text.StartsWith("J0 abandonne"));
        Assert.DoesNotContain(a.Events, e => e.Text.Contains("est vaincu"));
    }
}
