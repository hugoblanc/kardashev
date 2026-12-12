using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The stars, the territory of the galaxy (design-age4-galactique.md, sections 1.1, 3.4, 4.2, 4.3 and 10): Collectors on the
/// home stars, then on the nearest free stars beyond the start zone (the blue giant of the gap, the stars of the exits no one
/// came out of) up to the bot's share of the Type III threshold; a Collector in an enemy's star when that enemy nears its
/// Type III (Normal and above); the ruins studied, or plundered by a predator; the Siphon of a predator's weakest star.
/// </summary>
internal sealed partial class GalaxyModule
{
    /// <summary>Who holds each star (<see cref="Simulation.StarHolders"/>), and the bot's and its enemies' Collectors in each disk, sites included.</summary>
    private int[] _holders = [];
    private int[] _mine = [];
    private int[] _theirs = [];
    /// <summary>Tick until which a star is left alone: no room for a Collector there, or a disputing site just razed.</summary>
    private int[] _leftUntil = [];
    private const int LeaveStarTicks = 60 * Simulation.TicksPerSecond;
    /// <summary>Cohesion points above the strike line a predator keeps when it siphons.</summary>
    private const int SiphonCohesionMargin = 5;

    private void RefreshStars(BotContext c)
    {
        _holders = c.Sim.StarHolders(_galaxy);
        int n = _holders.Length;
        if (_mine.Length != n) { _mine = new int[n]; _theirs = new int[n]; _leftUntil = new int[n]; }
        System.Array.Clear(_mine);
        System.Array.Clear(_theirs);
        foreach (var b in _buildings) if (HoldsStar(c, b) && c.Sim.StarOf(b) is var s and >= 0) _mine[s]++;
        foreach (var b in _enemyBuildings) if (HoldsStar(c, b) && c.Sim.StarOf(b) is var s and >= 0) _theirs[s]++;
    }

    private static bool HoldsStar(BotContext c, Entity b) => c.Sim.BuildingDef(b).Key is GameContent.StellarCollectorKey or GameContent.LayeredBrainKey;

    private StarDisk Star(BotContext c, int s) => c.Sim.Theatres[_galaxy].Stars[s];

    private bool Left(BotContext c, int s) => c.Sim.Tick < _leftUntil[s];

    /// <summary>Stars the bot's team holds out of every start zone, the nearest to <paramref name="from"/> first: where a Cerveau may stand.</summary>
    internal void BrainStars(BotContext c, FixVec2 from, List<int> into)
    {
        into.Clear();
        for (int s = 0; s < _holders.Length; s++) if (_holders[s] == c.Me.Team && Star(c, s).Seat < 0) into.Add(s);
        into.Sort((a, b) => BotContext.Dist2(Star(c, a).Centre, from).CompareTo(BotContext.Dist2(Star(c, b).Centre, from)));
    }

    /// <summary>Stars the bot's team holds now.</summary>
    internal int Held(BotContext c)
    {
        int n = 0;
        foreach (int h in _holders) if (h == c.Me.Team) n++;
        return n;
    }

    /// <summary>
    /// Stars the bot wants a Collector in: its share of the Type III threshold (the team's threshold split between its members
    /// in the galaxy), and a few more; only its own start zone before <see cref="GalaxyProfile.ExpandFromMinute"/>.
    /// </summary>
    private int StarTarget(BotContext c, GalaxyProfile p)
    {
        int members = 0;
        foreach (var o in c.Sim.Players) if (!o.Defeated && o.Team == c.Me.Team && o.InTheatre(_galaxy)) members++;
        int share = (c.Sim.TypeIIIThreshold + members - 1) / System.Math.Max(1, members);
        return share + p.SpareStars;
    }

    /// <summary>
    /// One Collector site a think: the first one in a star the bot has none in yet (the nearest, its own start zone first,
    /// then out of it once the level allows), otherwise one more in the star furthest below its wanted count.
    /// </summary>
    private void ClaimStars(BotContext c, GalaxyProfile p)
    {
        if (Home() is not { } home) return;
        var def = c.Sim.Content.Buildings[GameContent.StellarCollectorKey];
        int rising = 0, taken = 0;
        foreach (var b in _buildings) if (!b.IsComplete && c.Sim.BuildingDef(b).Key == def.Key) rising++;
        if (rising >= p.CollectorSites) return;
        // A star the enemy disputes counts for no one: the bot looks for another while its fleet clears that one.
        for (int s = 0; s < _mine.Length; s++) if (_mine[s] > 0 && _theirs[s] == 0) taken++;
        bool beyond = MinutesIn(c) >= p.ExpandFromMinute;
        int star = -1;
        if (taken < StarTarget(c, p)) star = NewStar(c, home.Position, beyond);
        if (star < 0) star = ThinStar(c, p);
        if (star < 0) return;
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!c.CanPay(cost)) { SaveFor(c, cost); return; }
        Raise(c, def, star, home.Position, avoidDanger: true);
    }

    /// <summary>The nearest star open to the bot where it has no Collector yet, out of danger; its own start zone first.</summary>
    private int NewStar(BotContext c, FixVec2 home, bool beyond)
    {
        int best = -1;
        long bestD = long.MaxValue;
        for (int s = 0; s < _holders.Length; s++)
        {
            var star = Star(c, s);
            bool own = star.Seat == c.Player;
            if (_mine[s] > 0 || star.Seat >= 0 && !own || !own && !beyond || c.Sim.StarExtinct(_galaxy, s)) continue;
            if (_theirs[s] > 0 || Left(c, s) || Dangerous(c, star.Centre)) continue;
            long d = BotContext.Dist2(star.Centre, home) / (own ? 4 : 1);
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }

    /// <summary>A star the bot holds alone with fewer Collectors than it wants there (more at home), the emptiest first.</summary>
    private int ThinStar(BotContext c, GalaxyProfile p)
    {
        int best = -1, bestGap = 0;
        for (int s = 0; s < _holders.Length; s++)
        {
            if (_mine[s] == 0 || _holders[s] != c.Me.Team || Left(c, s) || c.Sim.StarExtinct(_galaxy, s)) continue;
            int wanted = Star(c, s).Seat == c.Player ? p.HomeCollectors : p.OutpostCollectors;
            if (wanted - _mine[s] > bestGap) { bestGap = wanted - _mine[s]; best = s; }
        }
        return best;
    }

    /// <summary>
    /// Lays a Collector in that star's disk at the best free spot, with the nearest free Replicator; false when none could go.
    /// A disk without room is left a while, so that the next think looks at the next star.
    /// </summary>
    private bool Raise(BotContext c, BuildingDef def, int star, FixVec2 facing, bool avoidDanger)
    {
        if (StarSpot(c, def, star, facing, avoidDanger) is not { } spot) { _leftUntil[star] = c.Sim.Tick + LeaveStarTicks; return false; }
        if (FreeReplicator(c, FixVec2.TileCenter(spot.X, spot.Y)) is not { } builder) return false;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.X, spot.Y));
        c.Reserve(c.Sim.BuildingCost(c.Player, def));
        _mine[star]++;
        return true;
    }

    /// <summary>
    /// The free spot of a star's disk for this building that yields the most (the nearest the star), on the side facing
    /// <paramref name="facing"/> first; null when none. It reads the disk from the map like any spot, as the system's Segments do.
    /// </summary>
    internal (int X, int Y)? StarSpot(BotContext c, BuildingDef def, int star, FixVec2 facing, bool avoidDanger)
    {
        var s = Star(c, star);
        double cx = s.Centre.X.ToDoubleForDisplay(), cy = s.Centre.Y.ToDoubleForDisplay(), half = def.Size / 2.0;
        double face = System.Math.Atan2(facing.Y.ToDoubleForDisplay() - cy, facing.X.ToDoubleForDisplay() - cx);
        for (int r = s.Inner + 1; r < s.Outer; r++)
        {
            int steps = System.Math.Max(8, (int)(2 * System.Math.PI * r));
            for (int i = 0; i < steps; i++)
            {
                double turn = 2 * System.Math.PI * ((i + 1) / 2) / steps * (i % 2 == 0 ? 1 : -1), a = face + turn;
                int x = (int)System.Math.Round(cx + r * System.Math.Cos(a) - half), y = (int)System.Math.Round(cy + r * System.Math.Sin(a) - half);
                if (!c.Sim.CanBuildAt(c.Player, _galaxy, def.Index, x, y)) continue;
                if (avoidDanger && Dangerous(c, FixVec2.TileCenter(x, y))) continue;
                return (x, y);
            }
        }
        return null;
    }

    /// <summary>
    /// A Collector in an enemy's star, so that the star is disputed (design, section 6.1, decision 70): the star of an enemy
    /// Cerveau, which then stops, otherwise the nearest star out of its start zone of a team near its Type III (one star short,
    /// or counting down), which then no longer counts. One site at a time, and a star whose site was razed is left a minute.
    /// </summary>
    private void Dispute(BotContext c, GalaxyProfile p)
    {
        if (!p.Dispute || Home() is not { } home) return;
        int best = _enemyBrain != null ? c.Sim.StarOf(_enemyBrain) : -1;
        if (best < 0 && DisputeTeam(c) is { } team)
        {
            long bestD = long.MaxValue;
            for (int s = 0; s < _holders.Length; s++)
            {
                if (_holders[s] != team || Star(c, s).Seat >= 0) continue;
                long d = BotContext.Dist2(Star(c, s).Centre, home.Position);
                if (d < bestD) { bestD = d; best = s; }
            }
        }
        var def = c.Sim.Content.Buildings[GameContent.StellarCollectorKey];
        if (best < 0 || _mine[best] > 0 || Left(c, best) || !c.CanPay(c.Sim.BuildingCost(c.Player, def))) return;
        if (Raise(c, def, best, home.Position, avoidDanger: false)) _leftUntil[best] = c.Sim.Tick + LeaveStarTicks;
    }

    /// <summary>The enemy team one star short of its Type III or counting down, or null.</summary>
    private int? DisputeTeam(BotContext c)
    {
        int threshold = c.Sim.TypeIIIThreshold;
        foreach (var o in c.Sim.Players)
        {
            if (o.Defeated || !c.Sim.AreEnemies(c.Player, o.Index)) continue;
            int held = 0;
            foreach (int h in _holders) if (h == o.Team) held++;
            if (o.TypeIIIActive || held >= threshold - 1) return o.Team;
        }
        return null;
    }

    /// <summary>
    /// One Replicator at a time on a ruin: the nearest one open to the bot, studied (Cohesion up, the Choir path of the
    /// Cerveau kept) or plundered by a predator; the hard levels also plunder one an enemy studies, unless virtuous.
    /// </summary>
    private void WorkRuins(BotContext c, GalaxyProfile p)
    {
        if (Home() is not { } home) return;
        var ruins = c.Sim.Ruins;
        foreach (var r in ruins) if (r.WorkerOf(c.Player) != 0) return;
        int best = -1;
        bool bestPillage = false;
        long bestD = long.MaxValue;
        foreach (var r in ruins)
        {
            if (r.Theatre != _galaxy || r.Pillaged || Dangerous(c, r.Centre)) continue;
            bool pillage = (c.Stance == BotProfile.Predator || p.RaidRuins && c.Stance != BotProfile.Virtuous && EnemyStudies(c, r))
                           && !MapUpgrades.BringsStrikes(c, c.Sim.Content.RuinPillageCohesion);
            if (c.Sim.RuinBlocker(c.Player, r.Index, pillage) != null) continue;
            long d = BotContext.Dist2(r.Centre, home.Position);
            if (d < bestD) { bestD = d; best = r.Index; bestPillage = pillage; }
        }
        if (best < 0 || FreeReplicator(c, ruins[best].Centre) is not { } worker) return;
        c.Issue(Command.RuinWork(c.Player, [worker.Id], best, bestPillage));
    }

    private static bool EnemyStudies(BotContext c, Ruin r)
    {
        foreach (var o in c.Sim.Players)
            if (!o.Defeated && c.Sim.AreEnemies(c.Player, o.Index) && r.StudyEndsTick(o.Index) > c.Sim.Tick) return true;
        return false;
    }

    /// <summary>
    /// A predator of the hard levels siphons its weakest star (design, section 4.2: its red dwarf rather than its home), one
    /// at a time, up to its level's count, while it holds three and the Cohesion point it costs brings no strike.
    /// </summary>
    private void Siphon(BotContext c, GalaxyProfile p)
    {
        if (p.Siphons <= 0 || c.Stance != BotProfile.Predator || c.Sim.StarsSiphonedBy(c.Player) >= p.Siphons || Held(c) < 3) return;
        foreach (var s in c.Sim.Siphons) if (s.Player == c.Player && !s.Extinct) return;
        // Judged on today's Cohesion, not on the planning target: a predator plans itself onto the strike line from age 1
        // on, and the design wants the Siphon cheap enough for it to take (section 4.2). A point a star, five at most.
        if (c.Me.Cohesion < Fix.FromInt(c.Sim.Content.Rules.StrikesBelow + SiphonCohesionMargin)) return;
        Entity? best = null;
        int bestYield = int.MaxValue;
        foreach (var b in _buildings)
        {
            // The simulation's own test reads every entity: asked once, of the chosen Collector only.
            if (!b.IsComplete || c.Sim.BuildingDef(b).Key != GameContent.StellarCollectorKey || c.Sim.StarOf(b) is not (var s and >= 0)) continue;
            if (_holders[s] != c.Me.Team || c.Sim.SiphonOf(_galaxy, s) != null || Star(c, s).YieldPercent >= bestYield) continue;
            bestYield = Star(c, s).YieldPercent;
            best = b;
        }
        if (best != null && c.Sim.SiphonBlocker(c.Player, best) == null) c.Issue(Command.SiphonStar(c.Player, best.Id));
    }
}
