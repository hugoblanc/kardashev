using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Bots.Governor;

/// <summary>
/// What a governor may spend: at most <see cref="PerMinute"/> of each stock over the last minute of play. The stocks are
/// national, so the cap keeps a governed map from emptying what the player needs elsewhere (design-age4-galactique.md, 7.2).
/// </summary>
public sealed class GovernorBudget
{
    public const int Default = 200;
    public const int WindowTicks = 60 * Simulation.TicksPerSecond;

    private readonly List<(int Tick, Cost Cost)> _spent = new();

    public int PerMinute { get; set; } = Default;

    /// <summary>Spent over the last minute, by stock.</summary>
    public Cost SpentSince(int tick)
    {
        Forget(tick);
        var total = Cost.None;
        foreach (var (_, cost) in _spent) total = Add(total, cost);
        return total;
    }

    public bool Allows(int tick, Cost cost)
    {
        var spent = SpentSince(tick);
        foreach (var kind in Cost.Kinds)
            if (cost[kind] > 0 && spent[kind] + cost[kind] > PerMinute) return false;
        return true;
    }

    public void Charge(int tick, Cost cost) => _spent.Add((tick, cost));

    private void Forget(int tick) => _spent.RemoveAll(s => s.Tick <= tick - WindowTicks);

    private static Cost Add(Cost a, Cost b) => new(a.Food + b.Food, a.Materials + b.Materials, a.Credits + b.Credits, a.Compute + b.Compute,
        a.AdvancedMaterials + b.AdvancedMaterials, a.OrbitalMass + b.OrbitalMass, a.Helium3 + b.Helium3, a.Flux + b.Flux, a.ExoticMatter + b.ExoticMatter);
}
