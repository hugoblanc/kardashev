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
