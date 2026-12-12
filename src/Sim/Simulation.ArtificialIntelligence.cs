using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

/// <summary>The choice of a player's AI at its third level: none yet, aligned (virtuous) or unbridled (predatory).</summary>
public enum AiChoice : byte { None, Aligned, Unbridled }

/// <summary>
/// The player's AI programme (GameContent.ArtificialIntelligence.cs, <see cref="AiRules"/>): each tick it takes Compute out of
/// the stock at the pace the player chose and splits it between capacity and alignment; the capacity raises the level, each
/// level adds its effects, and the second one sets idle workers back to work. Everything goes through
/// <see cref="CommandType.SetAiPolicy"/> and the two technologies of the AI's choice.
/// </summary>
public sealed partial class Simulation
{
    public AiChoice AiChoiceOf(int player)
    {
        var p = _players[player];
        if (p.HasTech(Content.Techs.IndexOf(Content.Ai.AlignedTech))) return AiChoice.Aligned;
        return p.HasTech(Content.Techs.IndexOf(Content.Ai.UnbridledTech)) ? AiChoice.Unbridled : AiChoice.None;
    }

    /// <summary>
    /// The alignment gauge, 0 to 100: the share of the programme's Compute that went to safety, an alignment Compute
    /// weighing two (four with the aligned AI); 100 before any investment, 40 at most with the unbridled AI.
    /// </summary>
    public int AiAlignment(int player)
    {
        var p = _players[player];
        var rules = Content.Ai;
        var choice = AiChoiceOf(player);
        long weight = choice == AiChoice.Aligned ? rules.AlignedAlignmentWeight : rules.AlignmentWeight;
        long a = p.AiAlignmentInvested.Raw * weight, c = p.AiCapacity.Raw;
        int gauge = a + c <= 0 ? 100 : (int)(100 * a / (a + c));
        return choice == AiChoice.Unbridled ? System.Math.Min(gauge, rules.UnbridledAlignmentCap) : gauge;
    }

    /// <summary>The aligned superintelligence acts as a benevolent advisor: its level, its choice and enough alignment.</summary>
    public bool AiBenevolent(int player) =>
        _players[player].AiLevel >= Content.Ai.Levels.Length && AiChoiceOf(player) == AiChoice.Aligned
        && AiAlignment(player) >= Content.Ai.BenevolentAlignment;

    /// <summary>Cohesion points the public's fear of a poorly aligned AI costs the player now (0 or negative).</summary>
    public int AiConcern(int player)
    {
        var rules = Content.Ai;
        if (_players[player].AiLevel < rules.ConcernFromLevel) return 0;
        int missing = rules.ConcernBelow - AiAlignment(player);
        return missing <= 0 ? 0 : -(missing / rules.ConcernPointsPerCohesion);
    }

    /// <summary>Compute the programme takes each minute now.</summary>
    public int AiPacePerMinute(int player) => Content.Ai.PacesPerMinute[_players[player].AiPace];

    /// <summary>Share of the programme's Compute that goes to capacity now, in percent.</summary>
    public int AiCapacityPercent(int player) => Content.Ai.CapacitySteps[_players[player].AiCapacityStep];

    /// <summary>Why the next level is not reached yet: the Compute still to put into capacity, or the AI's choice to make. Null at the top.</summary>
    public string? AiNextLevelBlocker(int player)
    {
        var p = _players[player];
        var rules = Content.Ai;
        if (p.AiLevel >= rules.Levels.Length) return null;
        if (p.AiLevel + 1 > rules.ChoiceLevel && AiChoiceOf(player) == AiChoice.None)
            return $"Choisissez d'abord {Content.Techs[rules.AlignedTech].Name} ou {Content.Techs[rules.UnbridledTech].Name}";
        int left = System.Math.Max(0, rules.Levels[p.AiLevel].Threshold - p.AiCapacity.ToIntFloor());
        return $"Encore {left} Calcul en capacité";
    }

    /// <summary>The blocker of a unit or technology that needs a level of the AI programme.</summary>
    public string AiLevelRequirement(int level) => $"Nécessite l'IA au niveau {Content.Ai.Levels[level - 1].Name}";

    /// <summary>DefIndex = the pace (index in <see cref="AiRules.PacesPerMinute"/>), TargetId = the capacity step.</summary>
    private void ApplySetAiPolicy(Command cmd)
    {
        var rules = Content.Ai;
        if ((uint)cmd.DefIndex >= (uint)rules.PacesPerMinute.Length || (uint)cmd.TargetId >= (uint)rules.CapacitySteps.Length) return;
        var p = _players[cmd.Player];
        p.AiPace = cmd.DefIndex;
        p.AiCapacityStep = cmd.TargetId;
    }

    private void UpdateAi()
    {
        foreach (var p in _players)
        {
            if (p.Defeated) continue;
            InvestInAi(p);
            RaiseAiLevel(p);
            if (p.AiLevel >= Content.Ai.AutomationLevel && (Tick + p.Index) % Content.Ai.AutomationIntervalTicks == 0) SetIdleWorkersToWork(p);
            UpdateAiDrift(p);
        }
        UpdateRogues();
    }

    private void InvestInAi(PlayerState p)
    {
        var rules = Content.Ai;
        int pace = rules.PacesPerMinute[p.AiPace];
        if (pace == 0 || p.Compute <= Fix.Zero) return;
        var amount = Fix.Min(p.Compute, Fix.Ratio(pace, 60 * TicksPerSecond));
        p.Compute -= amount;
        p.AiSpent += amount;
        var capacity = amount * rules.CapacitySteps[p.AiCapacityStep] / 100;
        var nation = p.NationIndex >= 0 ? Content.Nations[p.NationIndex] : null;
        p.AiAlignmentInvested += (amount - capacity) * (100 + (nation?.AiAlignmentPercent ?? 0)) / 100;
        capacity = capacity * (100 + (nation?.AiCapacityPercent ?? 0)) / 100;
        if (AiChoiceOf(p.Index) == AiChoice.Unbridled) capacity = capacity * rules.UnbridledCapacityPercent / 100;
        p.AiCapacity += capacity;
    }

    private void RaiseAiLevel(PlayerState p)
    {
        var rules = Content.Ai;
        while (p.AiLevel < rules.Levels.Length && p.AiCapacity >= Fix.FromInt(rules.Levels[p.AiLevel].Threshold)
               && (p.AiLevel + 1 <= rules.ChoiceLevel || AiChoiceOf(p.Index) != AiChoice.None))
        {
            p.AiLevel++;
            _events.Add(new SimEvent(SimEventType.AiLevelReached, 0, p.Index, Tick, p.AiLevel));
        }
    }

    /// <summary>The levels reached, the superintelligence's branch, and the public's fear of a poorly aligned AI.</summary>
    private void AddAiModifiers(PlayerState p)
    {
        var rules = Content.Ai;
        for (int l = 0; l < p.AiLevel; l++) AddModifiers(p, rules.Levels[l].Modifiers, 0);
        if (p.AiLevel >= rules.Levels.Length)
        {
            if (AiBenevolent(p.Index)) AddModifiers(p, rules.AlignedSuperModifiers, 0);
            else if (AiChoiceOf(p.Index) == AiChoice.Unbridled) AddModifiers(p, rules.UnbridledSuperModifiers, 0);
        }
        p.ModifierTotals[(int)Stat.CohesionTarget] += AiConcern(p.Index);
    }

    /// <summary>
    /// Agents (level 2): a worker of the Earth with nothing to do helps the nearest own site, else goes back to the kind of
    /// node it last gathered (a tree when it never did), within <see cref="AiRules.AutomationRadiusTiles"/>.
    /// </summary>
    private void SetIdleWorkersToWork(PlayerState p)
    {
        int radius = Content.Ai.AutomationRadiusTiles;
        var limit = Fix.FromInt(radius * radius);
        int forest = Content.Nodes.IndexOf("forest");
        foreach (var u in _entities)
        {
            if (!u.Alive || u.Owner != p.Index || u.Kind != EntityKind.Unit || u.Theatre != Ground || u.Order != OrderKind.Idle
                || u.PendingOrders.Count > 0 || !UnitDef(u).CanGather) continue;
            if (NearestOwnSite(u, limit) is { } site) { AssignInteraction(u, site); continue; }
            int node = u.GatherSourceDef >= 0 && !u.GatherSourceIsFarm ? u.GatherSourceDef : forest;
            if (PickNode(u, node, u.Position, radius, null) is { } target) StartGather(u, target);
        }
    }

    private Entity? NearestOwnSite(Entity u, Fix limit)
    {
        Entity? best = null;
        var bestDist = limit;
        foreach (var e in _entities)
        {
            if (!e.Alive || e.Owner != u.Owner || e.Kind != EntityKind.Building || e.IsComplete || e.Theatre != u.Theatre) continue;
            var d = FixVec2.DistanceSquared(u.Position, e.Position);
            if (d < bestDist) { best = e; bestDist = d; }
        }
        return best;
    }
}
