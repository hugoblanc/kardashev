using System;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The end screen of a match of four ages (lot 5b of plan-technique-age4.md; design-age4-galactique.md, section 6.4): when
/// each player first reached each map, a civilisation's record without a moral (the stars it held, the Cohesion it ended
/// with, its share of the shared climate), and the stars held over the match. Rows of the later content lots (dead stars,
/// ruins studied and plundered) join <see cref="CivilisationTable"/> with their lot.
/// </summary>
public sealed partial class EndScreen
{
    private bool HasGalaxy => _sim.TheatreIndex(GameContent.GalaxyTheatre) >= 0;

    private Control GalaxyPage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 14);
        // Side by side in a duel; one above the other beyond, a column per player being too wide for two tables in a row.
        var row = new GridContainer { Columns = _sim.Players.Count <= 2 ? 2 : 1 };
        row.AddThemeConstantOverride("h_separation", 18);
        row.AddThemeConstantOverride("v_separation", 12);
        var arrivals = Card("Arrivée sur chaque carte", ArrivalsTable());
        arrivals.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(arrivals);
        var civilisation = Card("Bilan de civilisation", CivilisationTable());
        civilisation.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(civilisation);
        col.AddChild(row);
        // Never a flat line of zeros: a match where nobody held a star says so instead.
        bool anyStar = _sim.Players.Any(p => _stats.Of(p.Index).Any(s => s.Stars > 0));
        if (anyStar)
        {
            var chart = Chart("Étoiles tenues", s => s.Stars, StatChart.Int, null, 0, 1);
            chart.SizeFlagsVertical = SizeFlags.ExpandFill;
            // Beyond a duel the two tables stand one above the other: a shorter chart keeps the page above the footer.
            if (_sim.Players.Count > 2) chart.CustomMinimumSize = new Vector2(320, 120);
            col.AddChild(chart);
        }
        else col.AddChild(UiTheme.Label("Aucune étoile du bras galactique n'a été tenue.", 14, UiTheme.TextDim));
        return col;
    }

    /// <summary>One row per map beyond the Earth: the minute of each player's first arrival, "départ" for a starting map.</summary>
    private Control ArrivalsTable()
    {
        var grid = PlayerGrid();
        foreach (var t in _sim.Theatres.Where(t => t.Index != Kardashev.Sim.Simulation.Ground))
            PlayerRow(grid, $"Arrivée {t.Def.Where}", p => Arrival(p, t.Index));
        return grid;
    }

    private string Arrival(int player, int theatre)
    {
        int tick = _sim.Players[player].ArrivedAt(theatre);
        return tick < 0 ? "-" : tick == 0 ? "départ" : StatChart.Clock(tick / Kardashev.Sim.Simulation.TicksPerSecond);
    }

    private Control CivilisationTable()
    {
        var grid = PlayerGrid();
        PlayerRow(grid, "Étoiles tenues à la fin", p => Last(p)?.Stars.ToString() ?? "-");
        PlayerRow(grid, "Étoiles tenues (maximum)", p => _stats.Of(p) is { Count: > 0 } s ? s.Max(x => x.Stars).ToString() : "-");
        PlayerRow(grid, "Cohésion finale", p => Last(p) is { } s ? StatChart.Int(s.Cohesion) : "-");
        PlayerRow(grid, "Part du réchauffement", p => Last(p) is { } s ? StatChart.Percent(s.Responsibility) : "-");
        var climate = UiTheme.Label($"Climat final, partagé : {StatChart.Degrees(_sim.ClimateNanoDeg / 1e9)}", 13, UiTheme.TextDim);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        box.AddChild(grid);
        box.AddChild(climate);
        return box;
    }

    private StatSample? Last(int player) => _stats.Of(player) is { Count: > 0 } s ? s[^1] : null;

    /// <summary>A table with a column per player, its header the players' names in their colours.</summary>
    private GridContainer PlayerGrid()
    {
        var grid = new GridContainer { Columns = 1 + _sim.Players.Count };
        grid.AddThemeConstantOverride("h_separation", 28);
        grid.AddThemeConstantOverride("v_separation", 5);
        grid.AddChild(new Control());
        foreach (var p in _sim.Players)
            grid.AddChild(Cell(SeatName(p.Index, false), TeamColor(p.Index).Lightened(0.2f), true));
        return grid;
    }

    private void PlayerRow(GridContainer grid, string label, Func<int, string> value)
    {
        var l = UiTheme.Label(label, 14, UiTheme.TextDim);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        grid.AddChild(l);
        foreach (var p in _sim.Players) grid.AddChild(Cell(value(p.Index), UiTheme.Text, false));
    }
}
