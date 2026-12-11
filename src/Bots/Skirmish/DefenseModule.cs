using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// The base's own defence (Simulation.Garrison.cs, GameContent.Defenses.cs): a few Tourelles by level, raised around the
/// headquarters on the enemy's side; workers sent to shelter when a raid reaches them and the army cannot answer, and back
/// to work once the base is quiet; artillery wanted against an enemy who built Tourelles, and the Tourelles as its first
/// targets (TacticsModule). Kept apart from the other modules, which only call it.
/// </summary>
internal sealed class DefenseModule
{
    /// <summary>Tiles around a worker within which an enemy fighter is a raid on it.</summary>
    private const int RaidTiles = 6;
    /// <summary>Tiles around a raider within which workers run for shelter.</summary>
    private const int FleeTiles = 10;
    /// <summary>Seconds without an enemy fighter near the base before the all clear.</summary>
    private const int QuietSeconds = 10;
    private const int QuietTiles = 14;

    private int _quietSince = -1, _shelteredSince = -1, _alertAfter;
    private const int MaxShelterSeconds = 60;
    /// <summary>After an all clear, the workers get this long at work before the next alert.</summary>
    private const int RealertSeconds = 30;

    /// <summary>Tourelles a level keeps: none for the very easy bot, one for Facile, two for Normal, three above, four in Extrême.</summary>
    public static int TowersWanted(BotContext c) => c.Profile.Level switch
    {
        BotDifficulty.VeryEasy => 0,
        BotDifficulty.Easy => 1,
        BotDifficulty.Normal => 2,
        BotDifficulty.Hard => 3,
        _ => 4,
    };

    private static int FirstTowerMinute(BotContext c) => c.Profile.Level switch
    {
        BotDifficulty.Easy => 12,
        BotDifficulty.Normal => 9,
        BotDifficulty.Hard => 8,
        _ => 7,
    };

    /// <summary>The Tourelle when the base wants one more (ConstructionModule's wishes), else null.</summary>
    public static string? Wish(BotContext c)
    {
        if (!c.Sim.Content.Buildings.Contains(GameContent.TowerKey) || c.Minute < FirstTowerMinute(c) || c.Workers.Count < 14) return null;
        if (c.CountBuildings("barracks", completeOnly: true) == 0) return null;
        return c.CountBuildings(GameContent.TowerKey) < TowersWanted(c) ? GameContent.TowerKey : null;
    }

    /// <summary>
    /// Where the next Tourelle goes: in front of the headquarters toward the enemy, then on either flank, so that the base's
    /// approach is covered and two Tourelles cover each other.
    /// </summary>
    public static FixVec2 TowerSpot(BotContext c)
    {
        var home = c.Hq!.Position;
        var front = c.EnemyHq == null ? home : BotContext.Toward(home, c.EnemyHq.Position, 7);
        int n = c.CountBuildings(GameContent.TowerKey);
        if (n == 0 || c.EnemyHq == null) return front;
        // Perpendicular to the enemy's direction, 6 tiles to one side then the other.
        var dir = (c.EnemyHq.Position - home).Normalized();
        var side = new FixVec2(-dir.Y, dir.X) * Fix.FromInt(n % 2 == 1 ? 6 : -6);
        return front + side;
    }

    /// <summary>Share of artillery the army wants against the enemy's Tourelles: one gun's worth for each, up to a fifth.</summary>
    public static double SiegeShare(BotContext c)
    {
        int towers = 0;
        // Only the Tourelles the bot saw or remembers (Intel): it cannot plan against what its units never saw.
        foreach (var b in c.EnemyBuildings) if (IsTower(c, b)) towers++;
        return System.Math.Min(0.2, 0.05 * towers);
    }

    /// <summary>Workers sheltered in our buildings: out of the world, still ours (EconomyModule counts them).</summary>
    public static int ShelteredWorkers(BotContext c)
    {
        int n = 0;
        foreach (var b in c.Buildings)
            foreach (var o in b.Occupants)
                if (c.Sim.Content.Units[o.UnitDef].CanGather) n++;
        return n;
    }

    /// <summary>
    /// A raid on the workers that the army near them cannot answer sends them to the nearest shelter; ten quiet seconds
    /// bring everyone back to work. The two beginner levels never do: their workers keep working under fire.
    /// </summary>
    public void Think(BotContext c)
    {
        if (c.Hq == null) return;
        // The beginner level never sounds the alert, but a worker that walked into a building (a site finished under its
        // feet becomes a shelter on a right click) must still come out.
        if (c.Profile.Level <= BotDifficulty.Easy) { AllClearWhenQuiet(c); return; }
        // Workers on their way in stay out of the other modules' hands (no builder, no new gathering order).
        foreach (var w in c.Workers) if (w.Order == OrderKind.Garrison) c.Busy.Add(w.Id);

        var raiders = new List<Entity>();
        foreach (var e in c.EnemyArmy)
            foreach (var w in c.Workers)
                if (w.Order != OrderKind.Garrison && BotContext.Within(e.Position, w.Position, RaidTiles)) { raiders.Add(e); break; }
        if (raiders.Count > 0 && c.Second >= _alertAfter && !ArmyAnswers(c, raiders))
        {
            var flee = new List<int>();
            foreach (var w in c.Workers)
            {
                if (w.Order == OrderKind.Garrison || c.Busy.Contains(w.Id)) continue;
                foreach (var e in raiders) if (BotContext.Within(e.Position, w.Position, FleeTiles)) { flee.Add(w.Id); break; }
            }
            if (flee.Count > 0) c.Issue(Command.Garrison(c.Player, flee.ToArray()));
            _quietSince = -1;
            return;
        }
        AllClearWhenQuiet(c);
    }

    /// <summary>Our fighters within reach of the raid are at least as strong as it.</summary>
    private static bool ArmyAnswers(BotContext c, List<Entity> raiders)
    {
        var center = BotContext.Centroid(raiders);
        var mine = new List<Entity>();
        foreach (var u in c.Army) if (BotContext.Within(u.Position, center, 12)) mine.Add(u);
        if (mine.Count == 0) return false;
        var ours = CombatModel.Composition(c.Sim, mine);
        var theirs = CombatModel.Composition(c.Sim, raiders);
        return CombatModel.Strength(ours, theirs) >= CombatModel.Strength(theirs, ours);
    }

    /// <summary>
    /// Ten quiet seconds around the shelters that hold workers end the alert; a minute inside ends it anyway: a harasser
    /// parked by a forward Tourelle must not keep the whole economy indoors (seen in a Hard mirror, 245 shelterings).
    /// </summary>
    private void AllClearWhenQuiet(BotContext c)
    {
        bool sheltered = false;
        foreach (var b in c.Buildings) if (b.Occupants.Count > 0) { sheltered = true; break; }
        if (!sheltered) { _quietSince = -1; _shelteredSince = -1; return; }
        if (_shelteredSince < 0) _shelteredSince = c.Second;
        bool tooLong = c.Second - _shelteredSince >= MaxShelterSeconds;
        if (!tooLong)
        {
            foreach (var e in c.EnemyArmy)
                foreach (var b in c.Buildings)
                    if (b.Occupants.Count > 0 && BotContext.Within(e.Position, b.Position, QuietTiles)) { _quietSince = -1; return; }
            if (_quietSince < 0) _quietSince = c.Second;
            if (c.Second - _quietSince < QuietSeconds) return;
        }
        c.Issue(Command.AllClearAlert(c.Player));
        _quietSince = -1;
        _shelteredSince = -1;
        _alertAfter = c.Second + RealertSeconds;
    }

    /// <summary>The enemy Tourelle nearest to the gun within <paramref name="tiles"/>, its first siege target; null when none.</summary>
    public static KnownBuilding? NearestTower(BotContext c, FixVec2 from, int tiles)
    {
        KnownBuilding? best = null;
        long bestD = BotContext.Tiles2(tiles);
        foreach (var b in c.EnemyBuildings)
        {
            if (!IsTower(c, b)) continue;
            long d = BotContext.Dist2(b.Position, from);
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    private static bool IsTower(BotContext c, KnownBuilding b) => c.Sim.Content.Buildings[b.DefIndex].Key == GameContent.TowerKey;
}
