using System.Collections.Generic;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>
/// The drift of an unbridled AI (phase 2 of the AI race, rules in <see cref="AiRules"/>). Only the unbridled AI is exposed:
/// while its alignment gauge stays under <see cref="AiRules.DriftSafeAlignment"/> and a Centre de données runs it, a risk
/// grows each second, without any draw; the player is warned halfway. Full, the AI breaks free: every other autonomous
/// unit of its creator turns, and Essaims (Robots for a superintelligence) break out of its Centres de données. They
/// form a rogue faction, hostile to every player, that goes for its creator first.
/// Counters: alignment back above the line (the risk then falls), no Centre de données left (deleted, or destroyed),
/// and the anti-air batteries' jamming, which downs rogue Essaims like any enemy's.
/// A rogue unit belongs to no player: its owner is <see cref="RogueOwnerOf"/> its creator, below the nature's -1, so
/// every rule that skips a negative owner (population, upkeep, objectives, morale, upgrades) skips it too, and
/// <see cref="AreEnemies"/> makes it everyone's enemy.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Owner of resource nodes: nobody.</summary>
    public const int NatureOwner = -1;

    /// <summary>The owner of the units of the rogue AI born of this player.</summary>
    public static int RogueOwnerOf(int creator) => -2 - creator;

    /// <summary>Whether this owner is a rogue AI rather than a player or the nature.</summary>
    public static bool IsRogue(int owner) => owner <= -2;

    /// <summary>The player whose AI became this rogue owner.</summary>
    public static int RogueCreator(int owner) => -2 - owner;

    /// <summary>
    /// What the risk does each second now, in hundredths of a percent: the growth while the AI is exposed (positive),
    /// else 0 and the risk falls back by <see cref="AiRules.DriftDecayPerSecond"/>.
    /// </summary>
    public int AiDriftGainPerSecond(int player)
    {
        var rules = Content.Ai;
        var p = _players[player];
        if (p.Defeated || AiChoiceOf(player) != AiChoice.Unbridled || !HasCompletedBuilding(player, GameContent.DataCenterKey)) return 0;
        int missing = rules.DriftSafeAlignment - AiAlignment(player);
        if (missing <= 0) return 0;
        return missing * (p.AiLevel >= rules.Levels.Length ? rules.DriftSuperMultiplier : 1);
    }

    /// <summary>Seconds before the AI breaks free at the present rate, or -1 while the risk does not grow.</summary>
    public int AiDriftSecondsLeft(int player)
    {
        int gain = AiDriftGainPerSecond(player);
        if (gain <= 0) return -1;
        int left = Content.Ai.DriftRiskFull - _players[player].AiDriftRisk;
        return System.Math.Max(0, (left + gain - 1) / gain);
    }

    /// <summary>Once a second: the risk grows or falls, the player is warned halfway, and at the top the AI breaks free.</summary>
    private void UpdateAiDrift(PlayerState p)
    {
        if (Tick % TicksPerSecond != 0) return;
        var rules = Content.Ai;
        int gain = AiDriftGainPerSecond(p.Index);
        int before = p.AiDriftRisk;
        p.AiDriftRisk = gain > 0
            ? System.Math.Min(rules.DriftRiskFull, before + gain)
            : System.Math.Max(0, before - rules.DriftDecayPerSecond);
        if (before < rules.DriftRiskWarning && p.AiDriftRisk >= rules.DriftRiskWarning)
            _events.Add(new SimEvent(SimEventType.AiDriftWarning, 0, p.Index, Tick, AiDriftSecondsLeft(p.Index), Ground));
        if (p.AiDriftRisk >= rules.DriftRiskFull) Drift(p);
    }

    /// <summary>The AI breaks free: every other autonomous unit of its creator turns, then units break out of its Centres de données.</summary>
    private void Drift(PlayerState p)
    {
        var rules = Content.Ai;
        int rogue = RogueOwnerOf(p.Index);
        int turned = 0, seen = 0;
        var centres = new List<Entity>();
        int dataCenter = Content.Buildings.IndexOf(GameContent.DataCenterKey);
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner != p.Index) continue;
            if (e.Kind == EntityKind.Building)
            {
                if (e.DefIndex == dataCenter && e.IsComplete && centres.Count < rules.DriftCentres) centres.Add(e);
                continue;
            }
            if (e.Kind != EntityKind.Unit || !UnitDef(e).Autonomous) continue;
            // Spread over the Id order and rounded up: with 50 %, the first, the third, the fifth...
            int share = rules.DriftTakenPercent;
            if ((++seen * share + 99) / 100 == ((seen - 1) * share + 99) / 100) continue;
            TurnRogue(e, rogue);
            turned++;
        }
        int swarm = Content.Units.IndexOf(GameContent.AutonomousSwarmKey), robot = Content.Units.IndexOf(GameContent.CombatRobotKey);
        bool super = p.AiLevel >= rules.Levels.Length;
        foreach (var centre in centres)
        {
            for (int i = 0; i < rules.DriftSwarmsPerCentre; i++) { SpawnUnitNear(swarm, rogue, centre); turned++; }
            if (!super) continue;
            for (int i = 0; i < rules.DriftRobotsPerSuperCentre; i++) { SpawnUnitNear(robot, rogue, centre); turned++; }
        }
        p.AiDriftRisk = 0;
        p.AiDrifts++;
        _events.Add(new SimEvent(SimEventType.AiDrifted, centres.Count > 0 ? centres[0].Id : 0, p.Index, Tick, turned, Ground));
    }

    private void TurnRogue(Entity u, int rogue)
    {
        u.Owner = rogue;
        ResetOrder(u);
        u.PendingOrders.Clear();
        u.Stance = UnitStance.Aggressive;
        u.Post = u.Position;
        u.HiddenFrom = 0;
    }

    /// <summary>A rogue unit's goal moves on when its prey is this much farther than the one it walks to, in tiles.</summary>
    private const int RogueRetargetSlackTiles = 4;

    /// <summary>
    /// Now and then, each rogue unit that is not in a fight sets off to the nearest of its creator's entities, else
    /// anyone's: an attack-move, so it fights whatever it meets on the way.
    /// </summary>
    private void UpdateRogues()
    {
        int every = Content.Ai.RogueRetargetTicks;
        var slack = Fix.FromInt(RogueRetargetSlackTiles);
        foreach (var u in _entities)
        {
            if (!u.Alive || u.Kind != EntityKind.Unit || !IsRogue(u.Owner) || (Tick + u.Id) % every != 0) continue;
            bool walking = u.Order == OrderKind.AttackMove && u.TargetId == 0;
            if (u.Order != OrderKind.Idle && !walking) continue;
            var prey = NearestPrey(u, RogueCreator(u.Owner)) ?? NearestPrey(u, -1);
            if (prey == null || walking && FixVec2.DistanceSquared(prey.Position, u.TargetPos) <= slack * slack) continue;
            StartPositional(u, CommandType.AttackMove, prey.Position);
        }
    }

    /// <summary>The nearest living unit or building of this player (of any player still in the match for -1) on the unit's map.</summary>
    private Entity? NearestPrey(Entity u, int player)
    {
        if (player >= 0 && (player >= _players.Count || _players[player].Defeated)) return null;
        Entity? best = null;
        var bestDist = Fix.MaxValue;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Theatre != u.Theatre || e.Owner < 0 || e.Kind == EntityKind.ResourceNode || IsFortification(e)) continue;
            if (player >= 0 ? e.Owner != player : _players[e.Owner].Defeated) continue;
            var d = FixVec2.DistanceSquared(u.Position, e.Position);
            if (d < bestDist) { best = e; bestDist = d; }
        }
        return best;
    }
}
