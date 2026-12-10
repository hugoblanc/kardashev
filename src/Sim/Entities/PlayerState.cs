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
    // Age 2 stocks (design-age2-planetaire.md, section 1): national like the others, zero until the orbit opens.
    public Fix Compute { get; internal set; }
    public Fix AdvancedMaterials { get; internal set; }
    public Fix OrbitalMass { get; internal set; }
    public Fix Helium3 { get; internal set; }
    /// <summary>Age 3 stock (design-age3-stellaire.md, section 3): the sunlight caught by the swarm, zero until the solar system opens.</summary>
    public Fix Flux { get; internal set; }
    /// <summary>Age 4 stock (design-age4-galactique.md, section 3): rare and disputed, zero until the galaxy opens.</summary>
    public Fix ExoticMatter { get; internal set; }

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
        ResourceKind.Credits => Credits,
        ResourceKind.Compute => Compute,
        ResourceKind.AdvancedMaterials => AdvancedMaterials,
        ResourceKind.OrbitalMass => OrbitalMass,
        ResourceKind.Helium3 => Helium3,
        ResourceKind.Flux => Flux,
        ResourceKind.ExoticMatter => ExoticMatter,
        _ => throw Cost.UnknownKind(kind),
    };

    internal void AddResource(ResourceKind kind, Fix amount)
    {
        switch (kind)
        {
            case ResourceKind.Food: Food += amount; break;
            case ResourceKind.Materials: Materials += amount; break;
            case ResourceKind.Credits: Credits += amount; break;
            case ResourceKind.Compute: Compute += amount; break;
            case ResourceKind.AdvancedMaterials: AdvancedMaterials += amount; break;
            case ResourceKind.OrbitalMass: OrbitalMass += amount; break;
            case ResourceKind.Helium3: Helium3 += amount; break;
            case ResourceKind.Flux: Flux += amount; break;
            case ResourceKind.ExoticMatter: ExoticMatter += amount; break;
            default: throw Cost.UnknownKind(kind);
        }
    }

    public bool CanAfford(Cost cost)
    {
        foreach (var kind in Cost.Kinds)
            if (Get(kind) < Fix.FromInt(cost[kind])) return false;
        return true;
    }

    internal void Pay(Cost cost)
    {
        foreach (var kind in Cost.Kinds)
            if (cost[kind] != 0) AddResource(kind, -Fix.FromInt(cost[kind]));
    }

    internal void Refund(Cost cost)
    {
        foreach (var kind in Cost.Kinds)
            if (cost[kind] != 0) AddResource(kind, Fix.FromInt(cost[kind]));
    }
}
