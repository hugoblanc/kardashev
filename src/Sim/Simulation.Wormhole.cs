using System.Collections.Generic;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// The wormhole of the galaxy (decision 84): a player comes out of the Grand Faisceau's wormhole at one of the galaxy's
/// exits (<see cref="Theatre.Exits"/>, twice as many as players, each with the same kit), drawn the first time it lands
/// there, with the match's random generator. Nobody can tell from its seat where it came out, and the others only learn
/// it by finding it under the fog. The exits are on a ring around the black hole, so a distance between two of them is
/// an angle: never closer than <see cref="ExitMinAngle"/> to a player already out, nor farther than
/// <see cref="ExitMaxAngle"/> from the nearest one. A player whose ally is already out comes out beside it instead
/// (Hugo, 11/12): at the free exit nearest to an ally, the next exit at the closest (45 degrees in a 2v2, 30 in a 3v3,
/// 22.5 in a 4v4), whose zone never overlaps the ally's, and still no closer than <see cref="ExitMinAngle"/> to an enemy,
/// so that a team comes out grouped and two teams never mix. The stars of the exits nobody came out of are free to conquer; only their
/// Citadel's spot stays clear (<see cref="Theatre.InOtherStartZone"/>), so that a later arrival always has room.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Never closer than 60 degrees to a player already out (thousandths of a degree), nor than even spacing allows past six players.</summary>
    public static long ExitMinAngle(int players) => System.Math.Min(60_000, SeatRotation.FullTurn / players);

    /// <summary>Never farther than 135 degrees from the nearest player already out: not at the other end of the galaxy.</summary>
    public const long ExitMaxAngle = 135_000;

    /// <summary>
    /// The player's start zone on this map: its seat's everywhere but in the galaxy, where the wormhole draws an exit for it
    /// the first time it lands (the Grand Faisceau, a Graine galactique, the sandbox) and keeps it for the rest of the match.
    /// </summary>
    private StartZone LandingZone(int player, Theatre theatre)
    {
        if (theatre.DrawsExits && theatre.ExitOf(player) < 0) theatre.AssignExit(player, DrawExit(player, theatre));
        return theatre.StartZones[player];
    }

    /// <summary>
    /// The exit the wormhole opens for this player, among those nobody came out of: beside an ally already out
    /// (<see cref="BesideAlly"/>), else within the angles of every player already out, with room for the Citadel and no one
    /// else's building in its zone; then the same with buildings in the zone; last, the exit with room that stands farthest
    /// from the nearest player out. Within the angles, it keeps to the exits that leave room for the players still to come:
    /// a place beside its team for each player whose team is out, and a place within the angles for each team not out yet;
    /// otherwise a last player would often have to come out beside an enemy or away from its team. Drawn at random among the
    /// exits of the first choice that has any.
    /// </summary>
    private int DrawExit(int player, Theatre theatre)
    {
        if (BesideAlly(player, theatre) is { } beside) return beside;
        int exits = theatre.Exits.Count;
        var held = new List<int>();
        for (int e = 0; e < exits; e++)
            if (theatre.HolderOfExit(e) >= 0) held.Add(e);
        var clean = new List<int>();
        var near = new List<int>();
        var farthest = new List<int>();
        long farthestAngle = -1;
        foreach (int e in FreeWithRoom(player, theatre))
        {
            long nearest = held.Count == 0 ? SeatRotation.FullTurn : long.MaxValue;
            foreach (int h in held) nearest = System.Math.Min(nearest, ExitAngle(e, h, exits));
            if (nearest > farthestAngle) { farthestAngle = nearest; farthest.Clear(); }
            if (nearest == farthestAngle) farthest.Add(e);
            if (held.Count > 0 && (nearest < ExitMinAngle(_players.Count) || nearest > ExitMaxAngle)) continue;
            (OthersBuildIn(player, theatre.Index, theatre.Exits[e]) ? near : clean).Add(e);
        }
        var teams = ExitTeams(theatre);
        int taken = 0, still = TeamsStillOut(player, theatre, teams);
        foreach (int h in held) taken |= 1 << h;
        var dead = new bool[1 << exits];
        bool Keeps(int e) => KeepsTeamsTogether(player, theatre, teams, e) && Room(taken | 1 << e, still, exits, dead);
        clean = Prefer(clean, Keeps);
        near = Prefer(near, Keeps);
        var pick = clean.Count > 0 ? clean : near.Count > 0 ? near : farthest;
        if (pick.Count == 0) throw new System.InvalidOperationException($"No wormhole exit has room for player {player}.");
        return pick[_rng.Next(pick.Count)];
    }

    /// <summary>
    /// When an ally is already out (Hugo, 11/12): the free exit with room nearest to an ally, the next exit at the closest,
    /// no closer than <see cref="ExitMinAngle"/> to an enemy; among the nearest, one that leaves room for the players still
    /// to come and where no one else has built, if any. Drawn at random; null when no ally is out or no exit fits.
    /// </summary>
    private int? BesideAlly(int player, Theatre theatre)
    {
        int exits = theatre.Exits.Count;
        var teams = ExitTeams(theatre);
        int team = _players[player].Team;
        if (System.Array.IndexOf(teams, team) < 0) return null;
        var fits = new List<int>();
        foreach (int e in FreeWithRoom(player, theatre))
            if (FarFromOtherTeams(e, team, teams)) fits.Add(e);
        fits = Prefer(fits, e => KeepsTeamsTogether(player, theatre, teams, e));
        var nearest = new List<int>();
        long best = long.MaxValue;
        foreach (int e in fits)
        {
            long angle = long.MaxValue;
            for (int h = 0; h < exits; h++)
                if (teams[h] == team) angle = System.Math.Min(angle, ExitAngle(e, h, exits));
            if (angle < best) { best = angle; nearest.Clear(); }
            if (angle == best) nearest.Add(e);
        }
        nearest = Prefer(nearest, e => !OthersBuildIn(player, theatre.Index, theatre.Exits[e]));
        return nearest.Count == 0 ? null : nearest[_rng.Next(nearest.Count)];
    }

    /// <summary>The exits nobody came out of where the player's Citadel finds room.</summary>
    private List<int> FreeWithRoom(int player, Theatre theatre)
    {
        var free = new List<int>();
        for (int e = 0; e < theatre.Exits.Count; e++)
        {
            var zone = theatre.Exits[e];
            if (theatre.HolderOfExit(e) < 0 && FindSite(player, theatre.Index, theatre.AnchorDef, zone.AnchorX, zone.AnchorY) != null) free.Add(e);
        }
        return free;
    }

    /// <summary>The team of the player out at each exit, -1 where nobody is.</summary>
    private int[] ExitTeams(Theatre theatre)
    {
        var teams = new int[theatre.Exits.Count];
        for (int e = 0; e < teams.Length; e++)
            teams[e] = theatre.HolderOfExit(e) is var holder and >= 0 ? _players[holder].Team : -1;
        return teams;
    }

    /// <summary>The teams, other than the player's, with nobody out yet and someone still to come.</summary>
    private int TeamsStillOut(int player, Theatre theatre, int[] teams)
    {
        var counted = new List<int> { _players[player].Team };
        foreach (var p in _players)
            if (!p.Defeated && theatre.ExitOf(p.Index) < 0 && !counted.Contains(p.Team) && System.Array.IndexOf(teams, p.Team) < 0)
                counted.Add(p.Team);
        return counted.Count - 1;
    }

    /// <summary>
    /// Whether, once the player comes out at this exit, every player still to come whose team is out can come out at the
    /// next exit to its team, no closer than <see cref="ExitMinAngle"/> to another team: one after the other, in the order
    /// of the players, each at the first such exit. Greedy, so it may say no where an other order would fit.
    /// </summary>
    private bool KeepsTeamsTogether(int player, Theatre theatre, int[] exitTeams, int exit)
    {
        var teams = (int[])exitTeams.Clone();
        teams[exit] = _players[player].Team;
        long step = SeatRotation.FullTurn / teams.Length;
        foreach (var p in _players)
        {
            if (p.Defeated || p.Index == player || theatre.ExitOf(p.Index) >= 0 || System.Array.IndexOf(teams, p.Team) < 0) continue;
            int next = -1;
            for (int e = 0; e < teams.Length && next < 0; e++)
                if (teams[e] < 0 && FarFromOtherTeams(e, p.Team, teams))
                    for (int h = 0; h < teams.Length; h++)
                        if (teams[h] == p.Team && ExitAngle(e, h, teams.Length) == step) { next = e; break; }
            if (next < 0) return false;
            teams[next] = p.Team;
        }
        return true;
    }

    private bool FarFromOtherTeams(int exit, int team, int[] teams)
    {
        for (int h = 0; h < teams.Length; h++)
            if (teams[h] >= 0 && teams[h] != team && ExitAngle(exit, h, teams.Length) < ExitMinAngle(_players.Count)) return false;
        return true;
    }

    /// <summary>The exits that pass, or all of them when none does: a preference, never a dead end.</summary>
    private static List<int> Prefer(List<int> exits, System.Predicate<int> wanted)
    {
        var kept = exits.FindAll(wanted);
        return kept.Count > 0 ? kept : exits;
    }

    /// <summary>Whether <paramref name="still"/> more players can come out one after the other within the angles, once these exits are taken.</summary>
    private bool Room(int taken, int still, int count, bool[] dead)
    {
        if (still <= 0) return true;
        if (dead[taken]) return false;
        for (int e = 0; e < count; e++)
            if ((taken & 1 << e) == 0 && WithinAngles(e, taken, count) && Room(taken | 1 << e, still - 1, count, dead)) return true;
        dead[taken] = true;
        return false;
    }

    private bool WithinAngles(int exit, int taken, int count)
    {
        long nearest = long.MaxValue;
        for (int h = 0; h < count; h++)
            if ((taken & 1 << h) != 0) nearest = System.Math.Min(nearest, ExitAngle(exit, h, count));
        return nearest == long.MaxValue || (nearest >= ExitMinAngle(_players.Count) && nearest <= ExitMaxAngle);
    }

    /// <summary>The angle between two exits around the black hole, in thousandths of a degree: they stand evenly on one ring.</summary>
    public static long ExitAngle(int a, int b, int exits)
    {
        int steps = System.Math.Abs(a - b) % exits;
        return System.Math.Min(steps, exits - steps) * SeatRotation.FullTurn / exits;
    }

    /// <summary>The exit the player came out of on every map that draws them: state of the match, unlike the rest of a theatre.</summary>
    private void HashWormholeExits(ref Core.StateHasher h, int player)
    {
        foreach (var t in _theatres)
            if (t.DrawsExits) h.Add(t.ExitOf(player));
    }

    /// <summary>Whether another player has a building standing in this zone.</summary>
    private bool OthersBuildIn(int player, int theatre, StartZone zone)
    {
        foreach (var e in _entities)
            if (e.Alive && e.Kind == EntityKind.Building && e.Theatre == theatre && e.Owner >= 0 && e.Owner != player
                && zone.Overlaps(e.TileX, e.TileY, BuildingDef(e).Size)) return true;
        return false;
    }
}
