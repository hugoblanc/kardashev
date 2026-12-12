using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// A star being siphoned, or gone out (<see cref="TicksLeft"/> 0): <see cref="Star"/> is its index in the stars of map
/// <see cref="Theatre"/>, <see cref="Player"/> the one who siphoned it. <see cref="Draining"/> says whether the siphoner's
/// team held it at the last second counted: only then does the reserve run down and the Collectors there make more.
/// </summary>
public readonly record struct StarSiphon(int Theatre, int Star, int Player, int TicksLeft, bool Draining)
{
    public bool Extinct => TicksLeft == 0;
}

/// <summary>
/// The Siphon stellaire (lot 6e of plan-technique-age4.md; design-age4-galactique.md, section 4.2): an order given on a
/// Collector of a star its team holds, never a disputed one. For <see cref="GameContent.SiphonReserveSeconds"/> of hold,
/// whatever the Collectors there, they make <see cref="GameContent.SiphonFluxPercent"/> more Flux; then the star goes out
/// for everyone: no more Flux, never held again, still counted in the galaxy's stars, and a deposit of Exotic matter
/// where it shone. The order cannot be taken back; the reserve only runs down while the siphoner's team holds the star.
/// Each star a player siphoned costs it Cohesion, a predatory choice (<see cref="AddSiphonCohesion"/>).
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Every star siphoned so far, in the order of the orders; empty in a match where no one has.</summary>
    public IReadOnlyList<StarSiphon> Siphons => _siphons;
    private readonly List<StarSiphon> _siphons = new();

    /// <summary>The siphon of this star, or null when no one has siphoned it.</summary>
    public StarSiphon? SiphonOf(int theatre, int star)
    {
        foreach (var s in _siphons)
            if (s.Theatre == theatre && s.Star == star) return s;
        return null;
    }

    /// <summary>Whether this star's siphon ran dry: it makes no Flux and nobody holds it any more.</summary>
    public bool StarExtinct(int theatre, int star) => SiphonOf(theatre, star) is { Extinct: true };

    /// <summary>The star of a capturing building's disk, -1 when it stands in none.</summary>
    public int StarOf(Entity building) =>
        building.Kind == EntityKind.Building ? DiskAt(_theatres[building.Theatre], building.TileX, building.TileY, BuildingDef(building).Size) : -1;

    /// <summary>Why this player may not siphon the star of this Collector, or null: read by the screens and by the command.</summary>
    public string? SiphonBlocker(int player, Entity? collector)
    {
        if (collector is not { Alive: true, Kind: EntityKind.Building } || collector.Owner != player
            || BuildingDef(collector).Key != GameContent.StellarCollectorKey) return "Sélectionnez un de vos Collecteurs stellaires";
        if (!collector.IsComplete) return "Collecteur en construction";
        int star = StarOf(collector);
        if (star < 0) return "Ce Collecteur n'est dans le disque d'aucune étoile";
        if (SiphonOf(collector.Theatre, star) is { } s) return s.Extinct ? "Étoile éteinte" : "Étoile déjà siphonnée";
        if (BrainInDisk(collector.Theatre, star)) return "Un Cerveau en couches se tient dans ce disque : son étoile ne se siphonne pas";
        int holder = StarHolders(collector.Theatre)[star];
        if (holder == Disputed) return "Étoile disputée : rasez d'abord les Collecteurs ennemis de son disque";
        return holder == _players[player].Team ? null : "Votre camp ne tient pas cette étoile";
    }

    /// <summary>
    /// Whether a Cerveau en couches, complete or not, stands in this star's disk: a star gone out is never held again, so a
    /// siphon would put its Transcendence on hold for good, the siphoner's or an ally's.
    /// </summary>
    private bool BrainInDisk(int theatre, int star)
    {
        foreach (var e in _entities)
            if (e.Alive && e.Theatre == theatre && IsLayeredBrain(e) && StarOf(e) == star) return true;
        return false;
    }

    /// <summary>Collector <see cref="Command.TargetId"/> siphons its star; a refused order (<see cref="SiphonBlocker"/>) is ignored.</summary>
    private void ApplySiphon(Command cmd)
    {
        var collector = Get(cmd.TargetId);
        if (SiphonBlocker(cmd.Player, collector) != null) return;
        int star = StarOf(collector!);
        _siphons.Add(new StarSiphon(collector!.Theatre, star, cmd.Player, Content.SiphonReserveSeconds * TicksPerSecond, Draining: true));
        Emit(SimEventType.StarSiphoned, collector, cmd.Player, star);
    }

    /// <summary>
    /// Once a second, star by star in the order of the siphons: the reserve of a star its siphoner's team holds runs down by
    /// a second, and a reserve run dry puts the star out. Read before the Flux of the next second is paid.
    /// </summary>
    private void UpdateSiphons()
    {
        if (_siphons.Count == 0 || Tick % TicksPerSecond != 0) return;
        int[]? holders = null;
        int holdersOf = -1;
        for (int i = 0; i < _siphons.Count; i++)
        {
            var s = _siphons[i];
            if (s.Extinct) continue;
            if (holdersOf != s.Theatre) { holders = StarHolders(s.Theatre); holdersOf = s.Theatre; }
            bool held = holders![s.Star] == _players[s.Player].Team;
            int left = held ? System.Math.Max(0, s.TicksLeft - TicksPerSecond) : s.TicksLeft;
            _siphons[i] = s with { TicksLeft = left, Draining = held };
            if (left == 0) Extinguish(_siphons[i]);
        }
    }

    /// <summary>The star goes out: a deposit of Exotic matter on the nearest free tile beside its body, if the disk has one.</summary>
    private void Extinguish(StarSiphon s)
    {
        var t = _theatres[s.Theatre];
        int deposit = DepositSpot(t, t.Stars[s.Star]) is { } spot
            ? SpawnNode(Content.Nodes.IndexOf(GameContent.ExtinctStarMatterKey), spot.X, spot.Y, s.Theatre).Id : 0;
        _events.Add(new SimEvent(SimEventType.StarExtinguished, deposit, s.Player, Tick, s.Star, s.Theatre));
    }

    /// <summary>
    /// The free tile nearest to the star's body, outside it, within its disk; ties to the lowest row, then the lowest
    /// column. Null when the whole disk is taken.
    /// </summary>
    private static (int X, int Y)? DepositSpot(Theatre t, StarDisk star)
    {
        (int X, int Y)? best = null;
        var bestD = Fix.MaxValue;
        var minD = Fix.FromInt((star.Body + 1) * (star.Body + 1));
        var maxD = Fix.FromInt(star.Outer * star.Outer);
        int cx = star.Centre.TileX, cy = star.Centre.TileY;
        for (int y = cy - star.Outer; y <= cy + star.Outer; y++)
            for (int x = cx - star.Outer; x <= cx + star.Outer; x++)
            {
                if (!t.Map.InBounds(x, y) || !t.Map.CanPlace(x, y, 1)) continue;
                var d = FixVec2.DistanceSquared(FixVec2.TileCenter(x, y), star.Centre);
                if (d < minD || d > maxD || d >= bestD) continue;
                bestD = d;
                best = (x, y);
            }
        return best;
    }

    /// <summary>
    /// Flux of a Collector on a star being siphoned or gone out: more while its siphoner's team holds it, none once it is
    /// out. <paramref name="flux"/> elsewhere, and for every other building (a Citadel makes its Flux of its own).
    /// </summary>
    private Fix SiphonedFlux(Entity b, Fix flux)
    {
        if (_siphons.Count == 0 || BuildingDef(b).Key != GameContent.StellarCollectorKey) return flux;
        int star = StarOf(b);
        if (star < 0 || SiphonOf(b.Theatre, star) is not { } s) return flux;
        if (s.Extinct) return Fix.Zero;
        return s.Draining ? flux * (100 + Content.SiphonFluxPercent) / 100 : flux;
    }

    /// <summary>
    /// Cohesion of the stars this player siphoned, going or gone out (design, section 4.2), at most
    /// <see cref="GameContent.SiphonCohesionMax"/>. Returned as a predatory penalty, which some nations pay more for.
    /// </summary>
    private int AddSiphonCohesion(PlayerState p)
    {
        if (_siphons.Count == 0) return 0;
        int stars = 0;
        foreach (var s in _siphons)
            if (s.Player == p.Index) stars++;
        int penalty = System.Math.Max(Content.SiphonCohesionMax, stars * Content.SiphonCohesionPerStar);
        p.ModifierTotals[(int)Stat.CohesionTarget] += penalty;
        return penalty;
    }

    /// <summary>The stars this player siphoned, going or gone out, for the screens.</summary>
    public int StarsSiphonedBy(int player)
    {
        int n = 0;
        foreach (var s in _siphons)
            if (s.Player == player) n++;
        return n;
    }
}
