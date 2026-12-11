using Kardashev.Analysis.Mcp;
using Kardashev.Sim;
using Kardashev.Sim.Entities;
using ModelContextProtocol;

namespace Kardashev.Analysis.Tests;

/// <summary>The report of a recorded bot match: exact (the figures of the match itself) and stable (the same every time).</summary>
[Collection(RecordedMatch.Collection)]
public sealed class AnalysisTests(RecordedMatch match)
{
    private AnalysisTools Tools() => new(new AnalysisCache(new GameLibrary(match.Folder)));

    [Fact]
    public void Every_report_is_the_same_on_a_second_replay()
    {
        string All(AnalysisTools t) => string.Join("\n",
            t.GameSummary(RecordedMatch.Id), t.GameTimeline(RecordedMatch.Id), t.GameEvents(RecordedMatch.Id), t.ComparePlayers(RecordedMatch.Id));
        // Two caches: the match is replayed twice, from the file.
        Assert.Equal(All(Tools()), All(Tools()));
    }

    [Fact]
    public void The_replayed_figures_are_those_of_the_match()
    {
        var a = new AnalysisCache(new GameLibrary(match.Folder)).Get(RecordedMatch.Id);
        var final = match.Final;
        Assert.True(a.Finished);
        Assert.Equal(final.WinningTeam, a.WinningTeam);
        Assert.Equal(final.Tick, a.FinalTick);
        Assert.Equal(final.Players.Select(p => p.Defeated), a.Minutes[^1].Players.Select(p => p.Defeated));
        Assert.Equal(0, a.PlayerSeat);
        Assert.Equal("IA Difficile", a.Seats[1].Control);
        // One row a minute from 0, plus the last tick.
        Assert.Equal(final.Tick / (60 * Simulation.TicksPerSecond) + 1 + (final.Tick % (60 * Simulation.TicksPerSecond) == 0 ? 0 : 1), a.Minutes.Count);
        var last = a.Minutes[^1];
        Assert.Equal(final.Tick, last.Tick);
        for (int p = 0; p < 2; p++)
        {
            var state = final.Players[p];
            var row = last.Players[p];
            Assert.Equal(state.TotalGathered.ToIntFloor(), row.Gathered);
            Assert.Equal((state.UnitsKilled, state.UnitsLost), (row.Kills, row.Losses));
            Assert.Equal(state.Credits.ToIntFloor(), row.Credits);
            int workers = final.Entities.Count(e => e.Alive && e.Owner == p && e.Kind == EntityKind.Unit && final.UnitDef(e).CanGather)
                + final.Entities.Where(e => e.Alive && e.Owner == p).Sum(e => e.Occupants.Count(o => final.Content.Units[o.UnitDef].CanGather));
            Assert.Equal(workers, row.Workers);
        }
        // The "militaire" start has armies from the first minute: the bots fight within nine minutes.
        Assert.Contains(a.Events, e => e.Kind == "attaque");
        Assert.Contains(a.Events, e => e.Kind == "fin");
        Assert.True(a.Totals[1].FirstAttackTick >= 0 || a.Totals[0].FirstAttackTick >= 0);
    }

    [Fact]
    public void The_summary_names_the_winner_and_the_gaps()
    {
        string summary = Tools().GameSummary(RecordedMatch.Id);
        // Whoever wins this match of bots, the player (seat 0) is told a victory or a defeat, with the winner named.
        Assert.Contains(match.Final.WinningTeam == 0 ? "Issue : victoire (J0 (États-Unis, vous))" : "Issue : défaite, victoire de J1 (Chine, IA Difficile)", summary);
        Assert.Contains("## Ce qui a fait la différence (J0 contre J1)", summary);
        Assert.DoesNotContain("—", summary);
        string compare = Tools().ComparePlayers(RecordedMatch.Id, 1, 0);
        Assert.StartsWith("# J1 (Chine, IA Difficile) contre J0 (États-Unis, vous)", compare);
    }

    [Fact]
    public void The_latest_match_is_its_dated_copy()
    {
        var folder = Directory.CreateTempSubdirectory("kardashev-analyse-").FullName;
        try
        {
            File.Copy(match.Path, Path.Combine(folder, RecordedMatch.Id + GameLibrary.Extension));
            File.Copy(match.Path, Path.Combine(folder, GameLibrary.LatestId + GameLibrary.Extension));
            var library = new GameLibrary(folder);
            Assert.Equal(RecordedMatch.Id, library.Resolve("").Id);
            Assert.Equal(RecordedMatch.Id, library.Resolve("derniere-partie").Id);
            Assert.Single(library.List());
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void Wrong_arguments_get_a_sentence()
    {
        var tools = Tools();
        Assert.Contains("Type de moment inconnu", Assert.Throws<McpException>(() => tools.GameEvents(RecordedMatch.Id, ["inconnu"])).Message);
        Assert.Contains("Pas de joueur 5", Assert.Throws<McpException>(() => tools.ComparePlayers(RecordedMatch.Id, 0, 5)).Message);
        Assert.Contains("Aucun de ces joueurs", Assert.Throws<McpException>(() => tools.GameTimeline(RecordedMatch.Id, players: [7])).Message);
        Assert.Contains("Aucune minute dans cette fenêtre", tools.GameTimeline(RecordedMatch.Id, from_minute: 500));
    }

    [Fact]
    public void Each_side_of_a_comparison_defaults_on_its_own()
    {
        var tools = Tools();
        Assert.StartsWith("# J1 ", tools.ComparePlayers(RecordedMatch.Id, 1, -1));
        Assert.Contains(" contre J1 ", tools.ComparePlayers(RecordedMatch.Id, -1, 1).Split('\n')[0] + " ");
    }

    [Fact]
    public void Space_anchors_are_army_producers_and_not_defences()
    {
        var content = Kardashev.Sim.Content.GameContent.CreateDefault();
        var (workers, army, defence) = MatchWatcher.Roles(content);
        int dock = content.Buildings.IndexOf(Kardashev.Sim.Content.GameContent.OrbitalDockKey);
        int hq = content.Buildings.IndexOf("hq");
        int tower = content.Buildings.IndexOf(Kardashev.Sim.Content.GameContent.TowerKey);
        Assert.True(army[dock]);
        Assert.False(workers[dock]);
        Assert.False(defence[dock]);
        Assert.True(workers[hq]);
        Assert.False(defence[hq]);
        Assert.True(defence[tower]);
        // Every anchor of the space maps trains units and shoots: none is a defence.
        foreach (var b in content.Buildings.All.Where(b => b.Damage > 0 && b.Trains.Any()))
            Assert.False(defence[content.Buildings.IndexOf(b.Key)], b.Key);
    }
}
