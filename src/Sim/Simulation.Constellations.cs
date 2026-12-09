using System.Collections.Generic;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim;

/// <summary>A rectangle of tiles on the Earth map.</summary>
public readonly record struct EarthSector(int X, int Y, int Width, int Height)
{
    public bool Contains(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
}

public enum LaunchOutcome
{
    /// <summary>The launch counts toward the Planetary project's requirement.</summary>
    TowardProject,
    /// <summary>The requirement is met and the orbit is not open: the launch brings nothing.</summary>
    ProjectLaunchesDone,
    /// <summary>A Constellation near the Dock shows one more Earth sector.</summary>
    RevealsSector,
    /// <summary>Every Earth sector is already shown: the launch brings nothing.</summary>
    EarthAllShown,
    /// <summary>The orbit was opened but no Dock stands there now: the satellite has nowhere to be placed.</summary>
    NoDock,
}

/// <param name="Done">Launches counted toward the project, or living Constellations once the orbit is open.</param>
/// <param name="Total">Launches the project requires, or Earth sectors.</param>
public readonly record struct NextLaunch(LaunchOutcome Outcome, int Done, int Total);

/// <summary>
/// Vision from orbit (design-age2-planetaire.md, section 1, "Ce qui passe d'une carte à l'autre"): each Constellation of
/// a player shows it one sector of the Earth map, the nearest to its own start first, then outward toward the enemy.
/// Only a query: the simulation has no fog, the client draws it (FogOfWar), so it changes no state and no hash.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>The Earth sectors that <paramref name="player"/>'s living Constellations show it: one each, up to all of them.</summary>
    public IReadOnlyList<EarthSector> ConstellationSectors(int player)
    {
        int count = LivingConstellations(player);
        if (count == 0 || player < 0 || player >= _groundStarts.Count) return [];
        var sectors = EarthSectors();
        var (sx, sy) = _groundStarts[player];
        // Stable sort by distance from the start to the sector's centre: ties keep the grid order on every machine.
        var order = new List<(long Distance, int Index)>(sectors.Count);
        for (int i = 0; i < sectors.Count; i++)
        {
            var s = sectors[i];
            long dx = 2L * sx - (2L * s.X + s.Width), dy = 2L * sy - (2L * s.Y + s.Height);
            order.Add((dx * dx + dy * dy, i));
        }
        order.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Index.CompareTo(b.Index));
        var shown = new List<EarthSector>(System.Math.Min(count, sectors.Count));
        for (int i = 0; i < order.Count && i < count; i++) shown.Add(sectors[order[i].Index]);
        return shown;
    }

    /// <summary>The Earth map cut into <see cref="GameContent.ConstellationSectorColumns"/> by <see cref="GameContent.ConstellationSectorRows"/> sectors, row by row.</summary>
    public IReadOnlyList<EarthSector> EarthSectors()
    {
        var map = _theatres[Ground].Map;
        int cols = Content.ConstellationSectorColumns, rows = Content.ConstellationSectorRows;
        var sectors = new List<EarthSector>(cols * rows);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int x0 = map.Width * c / cols, x1 = map.Width * (c + 1) / cols;
                int y0 = map.Height * r / rows, y1 = map.Height * (r + 1) / rows;
                sectors.Add(new EarthSector(x0, y0, x1 - x0, y1 - y0));
            }
        return sectors;
    }

    /// <summary>
    /// What one more satellite launch brings <paramref name="player"/> now (the launch button says it): a step toward the
    /// Planetary project, then, once its orbit is open, a Constellation that shows one more Earth sector, until all
    /// are shown. Only a query, like <see cref="ConstellationSectors"/>.
    /// </summary>
    public NextLaunch NextLaunchOutcome(int player)
    {
        var p = _players[player];
        int orbit = TheatreIndex(GameContent.OrbitTheatre);
        // Opened once, the orbit stays the launch's goal: lost, its satellite has nowhere to go.
        if (orbit >= 0 && (p.InTheatre(orbit) || p.PlanetaryDone))
        {
            int sectors = Content.ConstellationSectorColumns * Content.ConstellationSectorRows;
            int living = LivingConstellations(player);
            var outcome = !p.InTheatre(orbit) || FirstAnchor(player, orbit) == null ? LaunchOutcome.NoDock
                : living < sectors ? LaunchOutcome.RevealsSector : LaunchOutcome.EarthAllShown;
            return new NextLaunch(outcome, living, sectors);
        }
        int required = Content.Rules.RequiredLaunches;
        return p.Launches < required
            ? new NextLaunch(LaunchOutcome.TowardProject, p.Launches, required)
            : new NextLaunch(LaunchOutcome.ProjectLaunchesDone, required, required);
    }

    private int LivingConstellations(int player)
    {
        int def = Content.Units.IndexOf(GameContent.ConstellationKey);
        int n = 0;
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Unit && e.Owner == player && e.DefIndex == def) n++;
        return n;
    }
}
