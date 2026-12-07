using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Entities;

public sealed partial class PlayerState
{
    public int Index { get; }
    public string Nation { get; }
    public int Team { get; }

    public Fix Food { get; internal set; }
    public Fix Materials { get; internal set; }
    public Fix Credits { get; internal set; }

    public int PopUsed { get; internal set; }
    public int PopCap { get; internal set; }
    public int EnergyProduced { get; internal set; }
    public int EnergyConsumed { get; internal set; }

    /// <summary>0 to 100, national social cohesion (ethics axis, see design docs).</summary>
    public Fix Cohesion { get; internal set; } = Fix.FromInt(60);

    public bool Defeated { get; internal set; }

    // Statistics for headless balance runs ------------------------------------------------
    public Fix TotalGathered { get; internal set; }
    public int UnitsLost { get; internal set; }
    public int UnitsKilled { get; internal set; }

    public PlayerState(int index, string nation, int team)
    {
        Index = index;
        Nation = nation;
        Team = team;
    }

    /// <summary>
    /// Production speed multiplier from the energy grid: 1 when production covers consumption,
    /// otherwise production / consumption (80 MW for 100 MW demanded gives 0.8).
    /// </summary>
    public Fix EnergyRatio =>
        EnergyConsumed <= EnergyProduced || EnergyConsumed == 0
            ? Fix.One
            : Fix.Ratio(EnergyProduced, EnergyConsumed);

    public Fix Get(ResourceKind kind) => kind switch
    {
        ResourceKind.Food => Food,
        ResourceKind.Materials => Materials,
        _ => Credits,
    };

    internal void AddResource(ResourceKind kind, Fix amount)
    {
        switch (kind)
        {
            case ResourceKind.Food: Food += amount; break;
            case ResourceKind.Materials: Materials += amount; break;
            default: Credits += amount; break;
        }
    }

    public bool CanAfford(Cost cost) =>
        Food >= Fix.FromInt(cost.Food) && Materials >= Fix.FromInt(cost.Materials) && Credits >= Fix.FromInt(cost.Credits);

    internal void Pay(Cost cost)
    {
        Food -= Fix.FromInt(cost.Food);
        Materials -= Fix.FromInt(cost.Materials);
        Credits -= Fix.FromInt(cost.Credits);
    }

    internal void Refund(Cost cost)
    {
        Food += Fix.FromInt(cost.Food);
        Materials += Fix.FromInt(cost.Materials);
        Credits += Fix.FromInt(cost.Credits);
    }
}
