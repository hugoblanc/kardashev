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
    /// The exit the wormhole opens for this player, among those nobody came out of. First choice: within the angles of
    /// every player already out, with room for the Citadel, and no one else's building in its zone. Then the same with
    /// buildings in the zone. Last, the exit with room that stands farthest from the nearest player out. Within the angles,
    /// it keeps to the exits that leave the players still to come a way out within them too, when there are such exits:
    /// otherwise the last ones would often have to come out beside someone. Drawn at random among the exits of the first
    /// choice that has any.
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
        for (int e = 0; e < exits; e++)
        {
            if (theatre.HolderOfExit(e) >= 0) continue;
            var zone = theatre.Exits[e];
            if (FindSite(player, theatre.Index, theatre.AnchorDef, zone.AnchorX, zone.AnchorY) == null) continue;
            long nearest = held.Count == 0 ? SeatRotation.FullTurn : long.MaxValue;
            foreach (int h in held) nearest = System.Math.Min(nearest, ExitAngle(e, h, exits));
            if (nearest > farthestAngle) { farthestAngle = nearest; farthest.Clear(); }
            if (nearest == farthestAngle) farthest.Add(e);
            if (held.Count > 0 && (nearest < ExitMinAngle(_players.Count) || nearest > ExitMaxAngle)) continue;
            (OthersBuildIn(player, theatre.Index, zone) ? near : clean).Add(e);
        }
        int still = -1, taken = 0;
        foreach (var p in _players)
            if (!p.Defeated && theatre.ExitOf(p.Index) < 0) still++;
        foreach (int h in held) taken |= 1 << h;
        var dead = new bool[1 << exits];
        clean = KeepRoom(clean, taken, still, exits, dead);
        near = KeepRoom(near, taken, still, exits, dead);
        var pick = clean.Count > 0 ? clean : near.Count > 0 ? near : farthest;
        if (pick.Count == 0) throw new System.InvalidOperationException($"No wormhole exit has room for player {player}.");
        return pick[_rng.Next(pick.Count)];
    }

    /// <summary>
    /// When an ally is already out: the free exit with room nearest to an ally, no closer than <see cref="ExitMinAngle"/>
    /// to an enemy, drawn at random among the nearest; null when no ally is out or no exit fits.
    /// </summary>
    private int? BesideAlly(int player, Theatre theatre)
    {
        int exits = theatre.Exits.Count;
        var allies = new List<int>();
        var enemies = new List<int>();
        for (int e = 0; e < exits; e++)
            if (theatre.HolderOfExit(e) is var holder and >= 0) (AreEnemies(player, holder) ? enemies : allies).Add(e);
        if (allies.Count == 0) return null;
        var nearest = new List<int>();
        long best = long.MaxValue;
        for (int e = 0; e < exits; e++)
        {
            if (theatre.HolderOfExit(e) >= 0 || !FarFrom(e, enemies, exits)) continue;
            var zone = theatre.Exits[e];
            if (FindSite(player, theatre.Index, theatre.AnchorDef, zone.AnchorX, zone.AnchorY) == null) continue;
            long angle = long.MaxValue;
            foreach (int a in allies) angle = System.Math.Min(angle, ExitAngle(e, a, exits));
            if (angle < best) { best = angle; nearest.Clear(); }
            if (angle == best) nearest.Add(e);
        }
        return nearest.Count == 0 ? null : nearest[_rng.Next(nearest.Count)];
    }

    private bool FarFrom(int exit, List<int> others, int exits)
    {
        foreach (int o in others)
            if (ExitAngle(exit, o, exits) < ExitMinAngle(_players.Count)) return false;
        return true;
    }

    /// <summary>The exits after which the players still to come can each come out within the angles; all of them when none can.</summary>
    private List<int> KeepRoom(List<int> exits, int taken, int still, int count, bool[] dead)
    {
        var room = exits.FindAll(e => Room(taken | 1 << e, still, count, dead));
        return room.Count > 0 ? room : exits;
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
