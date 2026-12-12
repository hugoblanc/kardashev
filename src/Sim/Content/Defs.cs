using System.Collections.Generic;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Stocks of a player. The first three are age 1; the next four come with age 2 (design-age2-planetaire.md, section 1),
/// the Flux with age 3 (design-age3-stellaire.md, section 3), the Exotic matter with age 4 (design-age4-galactique.md,
/// section 3); each age is appended so that the earlier values never move.
/// </summary>
public enum ResourceKind : byte { Food = 0, Materials = 1, Credits = 2, Compute = 3, AdvancedMaterials = 4, OrbitalMass = 5, Helium3 = 6, Flux = 7, ExoticMatter = 8 }

/// <summary>
/// Ship (the Frégate), Fighter and Torpedo: warships of the orbit (age 2), one class each for the triangle, outside the
/// armor upgrades of the ground army. Drone: the Nuée de drones of the solar system (age 3), so that only it takes the
/// Corvette's bonus. Appended, so that the earlier values never move.
/// </summary>
public enum ArmorClass : byte { Civilian, Infantry, Vehicle, Air, Siege, Building, Ship, Fighter, Torpedo, Drone }

/// <summary>
/// An amount of every stock: a price, or a flow per minute (<see cref="BuildingDef.ConsumesPerMinute"/>).
/// Energy is not a stock: it is a capacity in MW (see PlayerState). The stocks of later ages default to zero, so an
/// age 1 price reads as before. The Exotic matter stays out of the content fingerprint while it is zero, so that content
/// which never costs it keeps the fingerprint it had before age 4 (saves and replays stay readable).
/// </summary>
public readonly record struct Cost(int Food, int Materials, int Credits,
    int Compute = 0, int AdvancedMaterials = 0, int OrbitalMass = 0, int Helium3 = 0, int Flux = 0,
    [property: FingerprintSkipsDefault] int ExoticMatter = 0)
{
    public static readonly Cost None = new(0, 0, 0);
    /// <summary>Every stock, in display order.</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<ResourceKind> Kinds =
        [ResourceKind.Food, ResourceKind.Materials, ResourceKind.Credits, ResourceKind.Compute, ResourceKind.AdvancedMaterials, ResourceKind.OrbitalMass, ResourceKind.Helium3, ResourceKind.Flux, ResourceKind.ExoticMatter];

    /// <summary>A stock missing from a switch throws instead of reading another one (plan-technique-age3.md, B1).</summary>
    public int this[ResourceKind kind] => kind switch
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
        _ => throw UnknownKind(kind),
    };

    /// <summary>Only <paramref name="amount"/> of one stock.</summary>
    public static Cost Of(ResourceKind kind, int amount) => kind switch
    {
        ResourceKind.Food => new(amount, 0, 0),
        ResourceKind.Materials => new(0, amount, 0),
        ResourceKind.Credits => new(0, 0, amount),
        ResourceKind.Compute => new(0, 0, 0, Compute: amount),
        ResourceKind.AdvancedMaterials => new(0, 0, 0, AdvancedMaterials: amount),
        ResourceKind.OrbitalMass => new(0, 0, 0, OrbitalMass: amount),
        ResourceKind.Helium3 => new(0, 0, 0, Helium3: amount),
        ResourceKind.Flux => new(0, 0, 0, Flux: amount),
        ResourceKind.ExoticMatter => new(0, 0, 0, ExoticMatter: amount),
        _ => throw UnknownKind(kind),
    };

    /// <summary>Each amount times <paramref name="percent"/> / 100, rounded down like every other scaled cost.</summary>
    public Cost Percent(int percent) => new(Food * percent / 100, Materials * percent / 100, Credits * percent / 100,
        Compute * percent / 100, AdvancedMaterials * percent / 100, OrbitalMass * percent / 100, Helium3 * percent / 100, Flux * percent / 100,
        ExoticMatter * percent / 100);

    public static Cost operator +(Cost a, Cost b) => new(a.Food + b.Food, a.Materials + b.Materials, a.Credits + b.Credits,
        a.Compute + b.Compute, a.AdvancedMaterials + b.AdvancedMaterials, a.OrbitalMass + b.OrbitalMass, a.Helium3 + b.Helium3,
        a.Flux + b.Flux, a.ExoticMatter + b.ExoticMatter);

    /// <summary>Each amount times <paramref name="numerator"/> / <paramref name="denominator"/>, rounded down.</summary>
    public Cost Fraction(long numerator, long denominator)
    {
        int Part(int amount) => (int)(amount * numerator / denominator);
        return new(Part(Food), Part(Materials), Part(Credits), Part(Compute), Part(AdvancedMaterials), Part(OrbitalMass),
            Part(Helium3), Part(Flux), Part(ExoticMatter));
    }

    public static System.ArgumentOutOfRangeException UnknownKind(ResourceKind kind) =>
        new(nameof(kind), kind, "Unknown stock: add it to every switch on ResourceKind.");
}

public readonly record struct DamageBonus(ArmorClass Against, int Percent);

public sealed class UnitDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required Cost Cost { get; init; }
    public int Pop { get; init; } = 1;
    public required int Hp { get; init; }
    public required ArmorClass Armor { get; init; }
    /// <summary>Tiles per tick.</summary>
    public required Fix Speed { get; init; }
    /// <summary>Collision radius in tiles.</summary>
    public Fix Radius { get; init; } = Fix.Cents(30);
    public int SightTiles { get; init; } = 7;
    public int Damage { get; init; }
    public Fix Range { get; init; } = Fix.Cents(60);
    public int AttackCooldownTicks { get; init; } = 20;
    /// <summary>
    /// Hit points given back to a wounded soldier (Infantry armour, or the classes of <see cref="HealArmor"/>) of its owner
    /// within <see cref="Range"/>, every <see cref="AttackCooldownTicks"/>: the medic (Simulation.Medics.cs). Zero for every other unit.
    /// </summary>
    public int Heal { get; init; }
    public DamageBonus[] Bonuses { get; init; } = [];
    /// <summary>
    /// Minimum range in tiles, measured like <see cref="Range"/> (edge to edge): a closer enemy cannot be shot. The unit
    /// does not pick it, drops it, or backs away from it under a direct attack order (Simulation.Units.cs). Zero: none.
    /// </summary>
    [FingerprintSkipsDefault] public Fix MinRange { get; init; }
    /// <summary>
    /// Radius in tiles of the blast where a shot lands: every enemy within it is hit, from full damage at the centre down to
    /// <see cref="SplashEdgePercent"/> at the rim. Allies are spared. Zero: the shot hits its target only (Simulation.Shells.cs).
    /// </summary>
    [FingerprintSkipsDefault] public Fix SplashRadius { get; init; }
    /// <summary>Damage at the rim of the blast, in percent of a direct hit.</summary>
    [FingerprintSkipsDefault] public int SplashEdgePercent { get; init; }
    /// <summary>
    /// Speed of the shell in tiles per tick. Above zero the shot is a shell that flies to where the target stood when it was
    /// fired: a target that moved away in the meantime is missed (Simulation.Shells.cs). Shells never reach flying units.
    /// Zero: the shot hits at once.
    /// </summary>
    [FingerprintSkipsDefault] public Fix ShellSpeed { get; init; }
    public bool CanGather { get; init; }
    public bool CanBuild { get; init; }
    /// <summary>Flying units ignore terrain and buildings when moving.</summary>
    public bool Flying { get; init; }
    public required int TrainTicks { get; init; }
    /// <summary>MW consumed while alive.</summary>
    public int EnergyUpkeep { get; init; }
    public int CarryCapacity { get; init; } = 10;
    /// <summary>Gather rate: resource units per tick.</summary>
    public Fix GatherRate { get; init; } = Fix.Ratio(1, 20);
    public Fix BuildRate { get; init; } = Fix.One;
    /// <summary>Key of the theatre (map) where this unit exists: only a building of that map trains it.</summary>
    public string Theatre { get; init; } = GameContent.GroundTheatre;
    /// <summary>
    /// Not a unit but a return to another map (plan-technique-age2.md, section 3.7): when its production ends,
    /// what it delivers appears on that map instead. None for every ordinary unit.
    /// </summary>
    public Delivery Delivers { get; init; }
    /// <summary>
    /// A supply launch only (<see cref="Delivery.OrbitSupply"/>, <see cref="Delivery.SolarSupply"/>, lot E2): the unit it
    /// lands beside the player's first anchor of the other map, null for none, how many of it, and the stock it brings.
    /// The stock also comes with a return that lands an anchor (the Vaisseau de retour, decision 85).
    /// </summary>
    public string? SupplyUnit { get; init; }
    public int SupplyUnitCount { get; init; } = 1;
    public Cost SupplyStock { get; init; }
    /// <summary>
    /// Within this many tiles of its map's centre (<see cref="World.Theatre.Hub"/>, the Sun), the unit moves
    /// <see cref="FastNearHubPercent"/> faster: the Voile photonique rides the light (age 3). Zero for every other unit.
    /// </summary>
    public int FastNearHubTiles { get; init; }
    public int FastNearHubPercent { get; init; }

    // Civilisations (docs/design/civilisations/GABARIT.md): a unit of one nation only, listed in its NationDef.

    /// <summary>Key of the only nation that trains it (<see cref="NationDef.UniqueUnits"/>); null for a common unit.</summary>
    [FingerprintSkipsDefault] public string? Nation { get; init; }
    /// <summary>
    /// The common unit this one is a version of: it takes every upgrade scoped to that unit (Simulation.Modifiers.cs), its
    /// place in the bots' army mix and its model, icon and sounds until it has its own. Null for a common unit.
    /// </summary>
    [FingerprintSkipsDefault] public string? BaseUnit { get; init; }
    /// <summary>Age its owner must have reached to train it (PlayerState.Age); 0 or 1: from the start.</summary>
    [FingerprintSkipsDefault] public int Age { get; init; }
    /// <summary>Its role in a sentence, for its tooltip (the common units have theirs in the client's texts).</summary>
    public string Description { get; init; } = "";

    // Generic rules the civilisations ask for (docs/design/civilisations/GABARIT.md, section 11), usable by any unit.

    /// <summary>
    /// Hit points the unit gets back each second once it has taken no damage for <see cref="RegenDelayTicks"/>, up to its
    /// full hit points (Simulation.Recovery.cs). Zero: none.
    /// </summary>
    [FingerprintSkipsDefault] public int RegenPerSecond { get; init; }
    [FingerprintSkipsDefault] public int RegenDelayTicks { get; init; }
    /// <summary>
    /// Hit points it gives back each second to the most wounded unit of its owner within <see cref="RepairRange"/> (edge to
    /// edge), never itself nor a building, whatever else it does, firing included (Simulation.Recovery.cs). Zero: none.
    /// A unit with no weapon that repairs is steered like the medic: it walks to the wounded and holds back from enemies.
    /// </summary>
    [FingerprintSkipsDefault] public int RepairPerSecond { get; init; }
    [FingerprintSkipsDefault] public Fix RepairRange { get; init; }
    /// <summary>
    /// Armour classes the unit heals (<see cref="Heal"/>) or repairs (<see cref="RepairPerSecond"/>). Null: Infantry for a
    /// medic, every class for a repairer.
    /// </summary>
    [FingerprintSkipsDefault] public ArmorClass[]? HealArmor { get; init; }
    /// <summary>
    /// Camouflage (Simulation.Camouflage.cs): standing still within this many tiles of a tree, without having fired for
    /// <see cref="CamouflageRevealTicks"/>, the unit is seen by an enemy only when one of that enemy's units or buildings
    /// is within <see cref="CamouflageSpotTiles"/> of it. Zero: none.
    /// </summary>
    [FingerprintSkipsDefault] public int CamouflageForestTiles { get; init; }
    [FingerprintSkipsDefault] public int CamouflageSpotTiles { get; init; }
    [FingerprintSkipsDefault] public int CamouflageRevealTicks { get; init; }

    // Artificial intelligence (GameContent.ArtificialIntelligence.cs, Simulation.ArtificialIntelligence.cs).

    /// <summary>Level of its owner's AI programme needed to train it (PlayerState.AiLevel); 0: none.</summary>
    [FingerprintSkipsDefault] public int AiLevel { get; init; }
    /// <summary>
    /// Fights without a crew (Simulation.Jamming.cs): a jammer within reach cuts its link, and it takes no part in the
    /// cohesion's defence bonus near home (no morale to lift). The units a drifting AI would take over (phase 2).
    /// </summary>
    [FingerprintSkipsDefault] public bool Autonomous { get; init; }
    /// <summary>
    /// Radius in tiles of the jamming it emits around itself (Simulation.Jamming.cs): enemy <see cref="Autonomous"/> units
    /// within it lose their link. Zero: none.
    /// </summary>
    [FingerprintSkipsDefault] public int JamRadiusTiles { get; init; }

    public int Index { get; internal set; }
}

/// <summary>What a production delivers on another map, instead of a unit beside its building.</summary>
public enum Delivery : byte
{
    None,
    /// <summary>Built on the Earth: a Dock in the player's start zone of the orbit.</summary>
    StationModule,
    /// <summary>Built at a Dock: a Centre de gouvernement site and a few workers on the player's Earth start.</summary>
    ReturnCapsule,
    /// <summary>Built at a Dock: a Stellar Forge with the system's arrival units and its return stock (age 3).</summary>
    SwarmSeed,
    /// <summary>Built at a Stellar Forge: a Dock in the player's start zone of the orbit (age 3).</summary>
    ReturnShuttle,
    /// <summary>Built at the Centre spatial: a Cargo and Orbital mass at the player's Dock (lot E2, the bridge from the Earth).</summary>
    OrbitSupply,
    /// <summary>Built at a Dock: an Essaim and Advanced materials at the player's Forge (lot E2, the bridge from the orbit).</summary>
    SolarSupply,
    /// <summary>Built at a Stellar Forge: a Citadel with the galaxy's arrival units and its return stock (age 4, lot 4 of plan-technique-age4.md).</summary>
    GalacticSeed,
    /// <summary>Built at a Citadel: a Stellar Forge, one Essaim and its stock in the player's start zone of the system (age 4).</summary>
    GalacticReturn,
    /// <summary>Built at a Stellar Forge: Replicators and Exotic matter at the player's Citadel (age 4, the bridge from the system).</summary>
    GalacticSupply,
}

public sealed class BuildingDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required Cost Cost { get; init; }
    public required int Hp { get; init; }
    /// <summary>Footprint is Size x Size tiles.</summary>
    public required int Size { get; init; }
    public required int BuildTicks { get; init; }
    /// <summary>Positive produces MW, negative consumes MW once built.</summary>
    public int EnergyDelta { get; init; }
    public int PopProvided { get; init; }
    public string[] Trains { get; init; } = [];
    public ResourceKind[] DropOff { get; init; } = [];
    public string[] RequiresBuildings { get; init; } = [];
    /// <summary>Losing every HQ defeats the player.</summary>
    public bool IsHeadquarters { get; init; }
    /// <summary>A farm is an infinite food source that workers gather from.</summary>
    public bool IsFarm { get; init; }
    public int FarmWorkerSlots { get; init; } = 3;
    /// <summary>Passive credits per second once built.</summary>
    public int CreditsPerSecond { get; init; }
    /// <summary>
    /// Flux per minute once built (the Stellar Forge, the Swarm segments), scaled by <see cref="Stat.FluxYield"/>:
    /// light, not the grid, so it does not follow the map's energy ratio.
    /// </summary>
    public int FluxPerMinute { get; init; }
    public int SightTiles { get; init; } = 8;
    public int Damage { get; init; }
    public Fix Range { get; init; } = Fix.Zero;
    public int AttackCooldownTicks { get; init; } = 30;
    /// <summary>Flux paid by each shot of its defence (the Lance-faisceau): without it in stock, the building holds fire.</summary>
    public int FluxPerShot { get; init; }
    /// <summary>Climate cost in thousandths of a degree per minute (fossil plants).</summary>
    public int EmissionsMilliDegPerMinute { get; init; }
    public EnergySource Source { get; internal set; }
    /// <summary>Running cost (fuel) in hundredths of a credit per second, paid while the building works.</summary>
    public int FuelCentiPerSecond { get; internal set; }
    /// <summary>Technology key that must be researched before building it.</summary>
    public string? RequiresTech { get; init; }
    /// <summary>Key of the theatre (map) where this building stands: builders of another map cannot raise it.</summary>
    public string Theatre { get; init; } = GameContent.GroundTheatre;
    /// <summary>Age that unlocks it: an age 2 building needs the player's Planetary project done (PlayerState.Age).</summary>
    public int Age { get; init; } = 1;
    /// <summary>
    /// Stocks used per minute while the building works: the inputs of a converter, or the fuel of a plant. Without
    /// them it stands still (a converter) or gives <see cref="UnfueledEnergyPercent"/> of its MW (a plant).
    /// </summary>
    public Cost ConsumesPerMinute { get; init; }
    /// <summary>Stocks made per minute while the building works and has its inputs, at the pace of its map's grid.</summary>
    public Cost ProducesPerMinute { get; init; }
    /// <summary>
    /// Its inputs are alternatives: each tick it draws only the one the player holds most of (the first in
    /// <see cref="Cost.Kinds"/> on a tie), so it eats whatever piles up. Otherwise it draws them all.
    /// </summary>
    public bool DrawsLargestStock { get; init; }
    /// <summary>Share of its MW that a plant still gives without its fuel (<see cref="ConsumesPerMinute"/>), in percent.</summary>
    public int UnfueledEnergyPercent { get; init; } = 100;
    /// <summary>Most of it a player may have, sites included (the Condenseur, two at most); 0 for no limit.</summary>
    [FingerprintSkipsDefault] public int MaxPerPlayer { get; init; }
    /// <summary>
    /// Workers and foot soldiers it shelters (Simulation.Garrison.cs): the Centre de gouvernement and the Tourelle. 0: none.
    /// Set after the definition by the defences (GameContent.Defenses.cs), so that the headquarters keeps its place.
    /// </summary>
    [FingerprintSkipsDefault] public int GarrisonSlots { get; internal set; }
    /// <summary>Damage each sheltered unit adds to every shot of its defence, before <see cref="Stat.GarrisonDamage"/>.</summary>
    [FingerprintSkipsDefault] public int GarrisonShotDamage { get; internal set; }
    /// <summary>Key of the only nation that raises it (a civilisation's unique building); null for a common building.</summary>
    [FingerprintSkipsDefault] public string? Nation { get; init; }
    /// <summary>A wall or a gate (Simulation.Fortifications.cs); None for every other building.</summary>
    [FingerprintSkipsDefault] public FortKind Fort { get; init; }

    public int Index { get; internal set; }
}

/// <summary>What a building is to the paths: an ordinary one, a wall, or a gate that opens for its side (M2).</summary>
public enum FortKind : byte { None, Wall, Gate }

public enum NodeKind : byte { Forest, Ore }

public sealed class ResourceNodeDef
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required NodeKind Kind { get; init; }
    public required ResourceKind Gives { get; init; }
    public required int Amount { get; init; }
    /// <summary>Workers on one node at most (0: as many as fit around it). Beyond, a group spreads to nearby nodes.</summary>
    public int MaxGatherers { get; init; }

    public int Index { get; internal set; }
}

public sealed class Registry<T> where T : class
{
    private readonly List<T> _items = new();
    private readonly Dictionary<string, int> _byKey = new();

    public IReadOnlyList<T> All => _items;
    public int Count => _items.Count;
    public T this[int index] => _items[index];
    public T this[string key] => _items[_byKey[key]];
    public int IndexOf(string key) => _byKey[key];
    public bool Contains(string key) => _byKey.ContainsKey(key);

    internal int Add(string key, T item)
    {
        _byKey.Add(key, _items.Count);
        _items.Add(item);
        return _items.Count - 1;
    }
}
