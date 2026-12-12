using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>Decrees and national cohesion: the social half of the ethics axis.</summary>
public sealed partial class Simulation
{
    /// <summary>Ticks before the decree can change again (0 = now).</summary>
    public int DecreeCooldownRemaining(int player, int decree) =>
        System.Math.Max(0, _players[player].DecreeTicks[decree] + Content.Decrees[decree].CooldownTicks - Tick);

    private void ApplySetDecree(Command cmd)
    {
        if (cmd.DefIndex < 0 || cmd.DefIndex >= Content.Decrees.Count) return;
        var decree = Content.Decrees[cmd.DefIndex];
        var p = _players[cmd.Player];
        int option = cmd.TargetId;
        if (option < 0 || option >= decree.Options.Length || option == p.DecreeOptions[decree.Index]) return;
        if (DecreeCooldownRemaining(cmd.Player, decree.Index) > 0) return;
        p.DecreeOptions[decree.Index] = option;
        p.DecreeTicks[decree.Index] = Tick;
        _events.Add(new SimEvent(SimEventType.DecreeChanged, 0, cmd.Player, Tick, decree.Index));
    }

    private void UpdateCohesion()
    {
        var rules = Content.Rules;
        var step = Fix.Ratio(rules.CohesionPointsPerMinute, 60 * TicksPerSecond);
        foreach (var p in _players)
        {
            if (p.Defeated) continue;
            p.CohesionTarget = Fix.Clamp(Fix.FromInt(rules.CohesionBase + p.Modifier(Stat.CohesionTarget)), Fix.Zero, Fix.FromInt(100));
            if (p.Cohesion < p.CohesionTarget) p.Cohesion = Fix.Min(p.CohesionTarget, p.Cohesion + step);
            else p.Cohesion = Fix.Max(p.CohesionTarget, p.Cohesion - step);
            UpdateRiots(p);
            if (Tick % rules.StrikeCheckTicks == 0) TryStrike(p);
        }
    }

    /// <summary>A united country defends itself better: bonus damage near the own headquarters, on the Earth only.</summary>
    private int HomeDefenseBonus(Entity unit)
    {
        // An autonomous machine has no morale to lift (GameContent.ArtificialIntelligence.cs).
        if (unit.Owner < 0 || unit.Kind != EntityKind.Unit || unit.Theatre != Ground || UnitDef(unit).Autonomous) return 0;
        var p = _players[unit.Owner];
        int bonus = p.Modifier(Stat.HomeDefense);
        if (bonus == 0 || p.Home is not { } home) return 0;
        var radius = Fix.FromInt(Content.Rules.HomeRadiusTiles);
        return FixVec2.DistanceSquared(unit.Position, home) <= radius * radius ? bonus : 0;
    }

    private void UpdateRiots(PlayerState p)
    {
        bool rioting = p.Cohesion < Fix.FromInt(Content.Rules.RiotsBelow);
        if (rioting == p.Rioting) return;
        p.Rioting = rioting;
        _events.Add(new SimEvent(rioting ? SimEventType.RiotsStarted : SimEventType.RiotsEnded, 0, p.Index, Tick));
    }

    /// <summary>Under the strike threshold, a random building may stop for a while. Odds grow as cohesion falls.</summary>
    private void TryStrike(PlayerState p)
    {
        var rules = Content.Rules;
        int missing = rules.StrikesBelow - p.Cohesion.ToIntFloor();
        if (missing <= 0 || !_rng.Chance(missing * rules.StrikeChancePerPoint)) return;
        var target = RandomBuilding(p.Index, b => !b.IsOnStrike(Tick));
        if (target == null) return;
        target.StrikeUntilTick = Tick + rules.StrikeTicks;
        Emit(SimEventType.Strike, target, p.Index);
    }

    /// <summary>A uniformly random completed building of the player matching the filter, drawn from the simulation RNG.</summary>
    private Entity? RandomBuilding(int player, System.Func<Entity, bool> filter)
    {
        int count = 0;
        foreach (var e in _entities) if (IsCandidate(e, player, filter)) count++;
        if (count == 0) return null;
        int pick = _rng.Next(count);
        foreach (var e in _entities)
            if (IsCandidate(e, player, filter) && pick-- == 0) return e;
        return null;
    }

    private static bool IsCandidate(Entity e, int player, System.Func<Entity, bool> filter) =>
        e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.IsComplete && filter(e);
}
