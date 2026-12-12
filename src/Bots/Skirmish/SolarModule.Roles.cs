using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The ships of the system with a use beyond the line of battle (lot 6b), and the ring's towers: Remorqueurs that
/// follow the line to fell enemy Forges, Voiles photoniques that raid the enemy's Segments and Essaims away from its
/// fleet, weaponless repairers that follow the line (the Vaisseau-atelier, india.md), Lance-faisceaux between the home
/// Forge and the ring.
/// </summary>
internal sealed partial class SolarModule
{
    private readonly List<Entity> _raiders = new();
    private readonly List<Entity> _raidTargets = new();
    private readonly List<Entity> _tenders = new();

    /// <summary>Line ships per repairer the bot keeps beside its fleet (india.md, section 6: one for six).</summary>
    private const int LinePerTender = 6;
    /// <summary>Tiles from the nearest line ship beyond which a repairer is called back: beyond the sight it walks to the wounded within.</summary>
    private const int TenderLeash = 12;

    /// <summary>Remorqueurs held at most: a few are enough to fell a Forge once the line has cleared its guard.</summary>
    private const int MaxTugs = 3;

    /// <summary>Ship keys kept out of the line's mix (<see cref="Ships"/>), each trained and steered here.</summary>
    private static readonly string[] Roles = [GameContent.SolarSailKey, GameContent.TugKey];

    /// <summary>
    /// The role ship this yard should train now, or null: a Voile while the raid group is short (hurt ones, which wait at
    /// home, do not count) and no enemy ship is at home, a Remorqueur once the line is worth half a strike and an enemy
    /// Forge stands (one per five line ships, up to <see cref="MaxTugs"/>). Those already queued count.
    /// </summary>
    private UnitDef? RolePick(BotContext c, SolarProfile p, Entity yard)
    {
        var trains = c.Sim.Trains(yard);
        int raiders = Queued(c, c.Sim.UnitFor(c.Player, GameContent.SolarSailKey));
        foreach (var u in _raiders) if (u.Hp * 2 >= c.Sim.MaxHp(u)) raiders++;
        var sail = c.Sim.Content.Units[c.Sim.UnitFor(c.Player, GameContent.SolarSailKey)];
        var tug = c.Sim.Content.Units[c.Sim.UnitFor(c.Player, GameContent.TugKey)];
        if (raiders < p.Raiders && _threats.Count == 0 && System.Array.IndexOf(trains, sail.Key) >= 0) return sail;
        int tugs = Queued(c, tug.Key), line = 0;
        foreach (var u in _fleet) if ((c.Sim.UnitDef(u).BaseUnit ?? c.Sim.UnitDef(u).Key) == GameContent.TugKey) tugs++; else line++;
        bool siege = _enemyForges.Count > 0 && FleetMath.Value(c, _fleet) >= p.AttackValue / 2;
        if (siege && tugs < System.Math.Min(MaxTugs, 1 + line / 5) && System.Array.IndexOf(trains, tug.Key) >= 0) return tug;
        foreach (var key in trains)
        {
            var def = c.Sim.Content.Units[key];
            if (!FleetMath.IsTender(def)) continue;
            int mended = 0;
            foreach (var u in _fleet) if (Mends(def, c.Sim.UnitDef(u))) mended++;
            if (_tenders.Count + Queued(c, key) < mended / LinePerTender) return def;
        }
        return null;
    }

    private static bool Mends(UnitDef tender, UnitDef ship) => tender.HealArmor == null || System.Array.IndexOf(tender.HealArmor, ship.Armor) >= 0;

    /// <summary>
    /// Repairers keep to the nearest ship of the line, or wait at home without one; near it, the simulation walks them to
    /// the wounded by itself, so an order is given only to one that strayed beyond its sight.
    /// </summary>
    private void Tend(BotContext c)
    {
        if (_tenders.Count == 0) return;
        var home = Home();
        foreach (var u in _tenders)
        {
            var at = c.Nearest(_fleet, u.Position)?.Position ?? home?.Position;
            if (at is not { } goal || c.Busy.Contains(u.Id) || BotContext.Within(u.Position, goal, TenderLeash)) continue;
            c.Issue(Command.Move(c.Player, [u.Id], goal));
        }
    }

    /// <summary>Units of this key in the production queues of the bot's buildings of the system.</summary>
    private int Queued(BotContext c, string key)
    {
        int unit = c.Sim.Content.Units.IndexOf(key), n = 0;
        foreach (var b in _buildings) foreach (int q in b.ProductionQueue) if (q == unit) n++;
        return n;
    }

    /// <summary>
    /// Voiles go for the nearest enemy Segment or Essaim that no enemy warship or tower guards, fast near the Sun where
    /// the Segments stand; hurt or with nothing open to raid, they wait at home.
    /// </summary>
    private void Raid(BotContext c, FixVec2 home)
    {
        if (_raiders.Count == 0) return;
        _raidTargets.Clear();
        foreach (var b in _enemyBuildings)
            if (c.Sim.BuildingDef(b).Key == GameContent.SwarmSegmentKey && !Guarded(c, b.Position)) _raidTargets.Add(b);
        foreach (var e in _enemySwarms) if (!Guarded(c, e.Position)) _raidTargets.Add(e);
        foreach (var u in _raiders)
        {
            if (c.Busy.Contains(u.Id)) continue;
            var target = u.Hp * 2 < c.Sim.MaxHp(u) ? null : c.Nearest(_raidTargets, u.Position);
            if (target == null)
            {
                if (!BotContext.Within(u.Position, home, 6)) c.Issue(Command.Move(c.Player, [u.Id], home));
                continue;
            }
            if (u.TargetId != target.Id) c.Issue(Command.Interact(c.Player, [u.Id], target.Id));
        }
    }

    /// <summary>An enemy warship or Lance-faisceau within reach of this spot: a raid there would only feed it Voiles.</summary>
    private bool Guarded(BotContext c, FixVec2 at)
    {
        if (NearEnemyShip(at, 10)) return true;
        foreach (var b in _enemyBuildings)
            if (b.IsComplete && c.Sim.BuildingDef(b).Damage > 0 && BotContext.Within(at, b.Position, 16)) return true;
        return false;
    }

    /// <summary>Lance-faisceaux between the home Forge and the ring, where raids on the Segments come through.</summary>
    private void BuildLances(BotContext c, SolarProfile p)
    {
        if (!c.Sim.Content.Buildings.Contains(GameContent.BeamLanceKey) || Count(c, GameContent.BeamLanceKey) >= p.Lances
            || CompleteSegments < 2 * EconomyFirst || Home() is not { } home) return;
        var sun = Sun(c);
        PlaceNear(c, GameContent.BeamLanceKey, BotContext.Toward(home.Position, sun, 9), 0);
    }
}
