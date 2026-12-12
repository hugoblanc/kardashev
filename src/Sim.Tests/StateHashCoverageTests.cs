using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Lockstep peers compare <see cref="Simulation.ComputeHash"/> to detect a desync: a state field left
/// out of it lets two machines drift apart unnoticed. Each field is changed alone and must change the
/// hash, unless it is listed below with the reason it does not need to.
/// </summary>
public class StateHashCoverageTests
{
    private static readonly Dictionary<string, string> NotHashedSimulation = new()
    {
        ["Content"] = "constant, checked by the content fingerprint",
        ["Setup"] = "constant, sent with the match",
        ["Scenario"] = "constant, comes from the setup",
        ["IsSandbox"] = "constant, benches and tests only",
        ["_theatres"] = "maps: terrain comes from the setup and the season (tick and climate, hashed), occupancy and homes from the entities; path search and spatial index are scratch; the wormhole exits drawn in the galaxy are hashed with the players (WormholeTests)",
        ["_players"] = "covered field by field below",
        ["_entities"] = "covered field by field below",
        ["_byId"] = "lookup index of _entities",
        ["_inTransit"] = "each unit in transit field by field, as _entities (HashTransits; PortalTests)",
        ["_cellNext"] = "spatial index rebuilt every step",
        ["_cellUnits"] = "spatial index rebuilt every step",
        ["_pushX"] = "separation scratch buffer",
        ["_pushY"] = "separation scratch buffer",
        ["_commandBudget"] = "reset at the start of every step",
        ["_jammers"] = "the living jammers, gathered at the start of every step",
        ["_spots"] = "work spot scratch buffer, refilled before each use",
        ["_held"] = "work spot scratch buffer, refilled before each use",
        ["_gatherers"] = "work spot scratch lookup, refilled before each use",
        ["_events"] = "output of the last step, never read back",
        ["_scenarioEvents"] = "output announced on the first step, never read back",
        ["_groundStarts"] = "constant, start tiles from the setup",
        ["_stormsTick"] = "cache key of _storms, a tick",
        ["_storms"] = "sandstorm centres, a function of the tick cached once per tick",
        ["_ruins"] = "covered field by field below (the galaxy's ruins)",
        ["_objectives"] = "covered field by field below (the neutral objectives of the Earth)",
        ["_zoneCounts"] = "objective zone counts, cleared before each use",
        ["_shellGuns"] = "the gun object of each shell, whose id is hashed with the shell",
        ["_sheltersTick"] = "cache key of _shelters, a tick",
        ["_shelters"] = "countermeasure buildings, listed from the entities once per tick",
        ["_breachesTick"] = "cache key of _breaches, a tick",
        ["_breaches"] = "breach searches of the current tick, derived from the map and the walls",
    };

    // "Recomputed every step": from hashed state, after the commands. Commands read the previous step's
    // value, itself derived from hashed state, so a divergence there still shows, one tick later.
    private static readonly Dictionary<string, string> NotHashedPlayer = new()
    {
        ["Index"] = "constant", ["Nation"] = "constant, from the setup", ["Team"] = "constant, from the setup",
        ["NationIndex"] = "constant, from the nation",
        ["Economies"] = "population and grid of each map, recomputed every step", ["Home"] = "recomputed every step",
        ["ModifierTotals"] = "recomputed every step",
        ["BuildingTotals"] = "recomputed every step",
        ["UnitTotals"] = "recomputed every step",
        ["BuildingDamageTotals"] = "recomputed every step",
    };

    private static readonly Dictionary<string, string> NotHashedEntity = new()
    {
        ["<ShelteredIn>k__BackingField"] = "only set on a unit that went into a building this tick, removed with the dead before any hash",
        ["<HiddenFrom>k__BackingField"] = "camouflage, derived from hashed state (positions, paths, last shots, trees) after each step",
        ["<SitePaid>k__BackingField"] = "price paid for a site (M14), only read when the site is cancelled, which adds it to the hashed stocks: a divergence shows on that tick; hashing it would change every reference replay (a modifier changes the price of the sites under way)",
    };

    [Fact]
    public void Every_simulation_field_changes_the_hash()
    {
        var failures = new List<string>();
        foreach (var f in StateFields(typeof(Simulation)))
        {
            if (NotHashedSimulation.ContainsKey(Name(f))) continue;
            var sim = Simulation.Create(new MatchSetup { Seed = 3 });
            Check(sim, sim, f, failures);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // Only hashed in a match with several maps, so that an age 1 match keeps its hashes.
    private static readonly string[] HashedBeyondAge1 = ["EnteredTheatres", "PlanetaryDone", "Compute", "AdvancedMaterials", "OrbitalMass", "Helium3", "PetalId", "PetalTicksDone", "ArrivalTicks"];
    // Only hashed in a match that reaches the solar system, so that an age 2 match keeps its hashes (checked from lot 4 of plan-technique-age3.md).
    private static readonly string[] HashedFromAge3 = ["Flux", "PetalDone", "GreatBeamId", "GreatBeamTicksDone", "GreatBeamWaitTicks"];
    // Only hashed in a match that has a map of age 4, so that an age 3 match keeps its hashes (lot 1 of plan-technique-age4.md).
    private static readonly string[] HashedFromAge4 =
        ["ExoticMatter", "GreatBeamDone", "TypeIIIActive", "TypeIIITicksDone", "TypeIIIWaitTicks", "LayeredBrainId", "LayeredBrainTicksDone", "LayeredBrainWaitTicks"];

    /// <summary>A match whose maps reach this age (the galaxy at 4, since lot 3 of plan-technique-age4.md).</summary>
    private static Simulation MatchOfAge(int age) => Simulation.Create(new MatchSetup { Seed = 3, MaxAge = age });

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Every_player_field_changes_the_hash(int maxAge)
    {
        var failures = new List<string>();
        foreach (var f in StateFields(typeof(PlayerState)))
        {
            if (NotHashedPlayer.ContainsKey(Name(f)) || maxAge == 1 && HashedBeyondAge1.Contains(Name(f)) || maxAge < 3 && HashedFromAge3.Contains(Name(f))
                || maxAge < 4 && HashedFromAge4.Contains(Name(f))) continue;
            var sim = MatchOfAge(maxAge);
            Check(sim, sim.Players[1], f, failures);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    public void Every_entity_field_changes_the_hash(int maxAge)
    {
        var failures = new List<string>();
        foreach (var f in StateFields(typeof(Entity)).Where(f => !NotHashedEntity.ContainsKey(f.Name)))
            foreach (var kind in CostKindsOf(f, maxAge))
            {
                _costKind = kind ?? ResourceKind.Credits;
                var sim = MatchOfAge(maxAge);
                // A second theatre: an age 1 match leaves the theatre out of the hash, to keep its age 1 value.
                if (maxAge == 1) sim.AddTheatre(new Content.TheatreDef { Key = "test" }, new World.Map(16, 16));
                var worker = sim.Entities.Last(e => e.Kind == EntityKind.Unit);
                Check(sim, worker, f, failures, kind);
            }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    /// <summary>Every changing field of a ruin of the galaxy (lot 6a of plan-technique-age4.md) is in the hash.</summary>
    [Fact]
    public void Every_ruin_field_changes_the_hash()
    {
        var failures = new List<string>();
        string[] constant = ["Index", "Theatre", "_map", "_site", "Centre"]; // its site's seat follows the exits drawn, hashed with the players
        foreach (var f in StateFields(typeof(Ruin)))
        {
            if (constant.Contains(Name(f))) continue;
            var sim = MatchOfAge(4);
            Check(sim, sim.Ruins[0], f, failures);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.Empty(MatchOfAge(3).Ruins);
    }

    /// <summary>Every changing field of a neutral objective of the Earth (M18) is in the hash.</summary>
    [Fact]
    public void Every_objective_field_changes_the_hash()
    {
        var failures = new List<string>();
        string[] constant = ["Index", "Kind", "TileX", "TileY", "Centre"];
        foreach (var f in StateFields(typeof(Objective)))
        {
            if (constant.Contains(Name(f))) continue;
            var sim = MatchOfAge(1);
            Check(sim, sim.Objectives[0], f, failures);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    /// <summary>The stock <see cref="Different"/> changes in a price; set by the entity test before each check (tests of one class run one at a time).</summary>
    private static ResourceKind _costKind = ResourceKind.Credits;

    /// <summary>
    /// Every stock of a price field is checked in turn, since a stock left out of the hash would desync as surely as a
    /// missing field; a field of another type is checked once. The Flux paid for research is only hashed from age 3, and
    /// the Exotic matter of any price from age 4.
    /// </summary>
    private static IEnumerable<ResourceKind?> CostKindsOf(FieldInfo f, int maxAge)
    {
        bool cost = f.FieldType == typeof(Content.Cost) || f.FieldType.IsGenericType && f.FieldType.GetGenericArguments()[0] == typeof(Content.Cost);
        if (!cost) return [null];
        return Content.Cost.Kinds.Where(k => (maxAge >= 3 || k != ResourceKind.Flux || Name(f) != "ResearchPaidItems")
                                             && (maxAge >= 4 || k != ResourceKind.ExoticMatter)).Cast<ResourceKind?>();
    }

    [Fact]
    public void Exemptions_name_existing_fields()
    {
        var sim = StateFields(typeof(Simulation)).Select(Name).ToHashSet();
        var player = StateFields(typeof(PlayerState)).Select(Name).ToHashSet();
        Assert.All(NotHashedSimulation.Keys, k => Assert.Contains(k, sim));
        Assert.All(NotHashedPlayer.Keys, k => Assert.Contains(k, player));
        Assert.All(NotHashedEntity.Keys, k => Assert.Contains(k, StateFields(typeof(Entity)).Select(f => f.Name)));
    }

    /// <summary>
    /// Only Step may change the state: a client or a bot that wrote into it would desync its machine.
    /// The tests assembly sees internals, so it can still set up situations.
    /// </summary>
    [Fact]
    public void State_is_read_only_outside_the_simulation()
    {
        var leaks = new List<string>();
        foreach (var t in new[] { typeof(Simulation), typeof(Entity), typeof(PlayerState), typeof(MapEconomy), typeof(World.Map), typeof(World.Theatre), typeof(Ruin), typeof(Objective) })
        {
            foreach (var p in t.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (p.SetMethod is { IsPublic: true }) leaks.Add($"{t.Name}.{p.Name} has a public setter");
                if (IsMutableCollection(p.PropertyType)) leaks.Add($"{t.Name}.{p.Name} is a mutable {p.PropertyType.Name}");
            }
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public)) leaks.Add($"{t.Name}.{f.Name} is a public field");
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (m.Name.StartsWith("Set") && !m.IsSpecialName) leaks.Add($"{t.Name}.{m.Name} is public");
        }
        Assert.True(leaks.Count == 0, string.Join("\n", leaks));
    }

    private static bool IsMutableCollection(Type t) =>
        t.IsArray || t.IsGenericType && t.GetGenericTypeDefinition() is var g && (g == typeof(List<>) || g == typeof(Dictionary<,>) || g == typeof(HashSet<>));

    private static void Check(Simulation sim, object owner, FieldInfo f, List<string> failures, ResourceKind? kind = null)
    {
        try
        {
            Fill(owner, f);
            ulong before = sim.ComputeHash();
            Change(owner, f);
            if (sim.ComputeHash() == before) failures.Add($"{owner.GetType().Name}.{Name(f)}{(kind is { } k ? $" ({k})" : "")} is not in ComputeHash (or list it as not hashed, with the reason)");
        }
        catch (NotSupportedException e) { failures.Add($"{owner.GetType().Name}.{Name(f)}: {e.Message}"); }
    }

    /// <summary>
    /// An empty list gets one element, so that changing it proves the content is hashed, not only the count. A price gets
    /// 1 of every stock rather than nothing: the prices paid for productions are hashed only when they differ from the
    /// list price (an empty queue's is nothing), and an entry hashed whole after any change would prove no single stock.
    /// </summary>
    private static void Fill(object owner, FieldInfo f)
    {
        if (f.GetValue(owner) is not IList { Count: 0 } list || !f.FieldType.IsGenericType) return;
        var type = f.FieldType.GetGenericArguments()[0];
        list.Add(type == typeof(Content.Cost) ? new Content.Cost(1, 1, 1, 1, 1, 1, 1, 1) : Activator.CreateInstance(type));
    }

    /// <summary>Instance fields, auto-property backing fields included.</summary>
    private static IEnumerable<FieldInfo> StateFields(Type t) =>
        t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static string Name(FieldInfo f) =>
        f.Name.StartsWith('<') ? f.Name[1..f.Name.IndexOf('>')] : f.Name;

    /// <summary>Changes one field; for a collection, its first element.</summary>
    private static void Change(object owner, FieldInfo f)
    {
        object? value = f.GetValue(owner);
        switch (value)
        {
            case Core.DetRandom rng:
                rng.NextULong();
                break;
            case IList list when f.FieldType.IsGenericType:
                list[0] = Different(list[0]!);
                break;
            case Array array:
                if (array.Length == 0) throw new NotSupportedException("empty array, nothing to change");
                array.SetValue(Different(array.GetValue(0)!), 0);
                break;
            default:
                f.SetValue(owner, value == null ? NonNull(f.FieldType) : Different(value));
                break;
        }
    }

    private static Content.Cost Bump(Content.Cost c, ResourceKind kind) => kind switch
    {
        ResourceKind.Food => c with { Food = c.Food + 1 },
        ResourceKind.Materials => c with { Materials = c.Materials + 1 },
        ResourceKind.Credits => c with { Credits = c.Credits + 1 },
        ResourceKind.Compute => c with { Compute = c.Compute + 1 },
        ResourceKind.AdvancedMaterials => c with { AdvancedMaterials = c.AdvancedMaterials + 1 },
        ResourceKind.OrbitalMass => c with { OrbitalMass = c.OrbitalMass + 1 },
        ResourceKind.Helium3 => c with { Helium3 = c.Helium3 + 1 },
        ResourceKind.Flux => c with { Flux = c.Flux + 1 },
        ResourceKind.ExoticMatter => c with { ExoticMatter = c.ExoticMatter + 1 },
        _ => throw Content.Cost.UnknownKind(kind),
    };

    private static object NonNull(Type nullable) =>
        nullable == typeof(FixVec2?) ? new FixVec2(Fix.FromInt(3), Fix.FromInt(4))
        : throw new NotSupportedException($"no non-null value for {nullable.Name}: extend Change");

    private static object Different(object v) => v switch
    {
        int i => i + 1,
        long l => l + 1,
        ulong u => u + 1,
        bool b => !b,
        Fix x => Fix.FromRaw(x.Raw + 1),
        FixVec2 p => new FixVec2(p.X, Fix.FromRaw(p.Y.Raw + 1)),
        ValueTuple<int, int> t => (t.Item1, t.Item2 + 1),
        Content.Cost c => Bump(c, _costKind),
        QueuedOrder q => q with { TargetPos = new FixVec2(q.TargetPos.X, Fix.FromRaw(q.TargetPos.Y.Raw + 1)) },
        DebrisField d => d with { Mass = d.Mass + 1 },
        ShellFlight s => s with { ImpactTick = s.ImpactTick + 1 },
        DisasterZone z => z with { Radius = z.Radius + 1 },
        Occupant o => o with { Hp = o.Hp + 1 },
        StarSiphon x => x with { TicksLeft = x.TicksLeft + 1 },
        Enum e => Enum.ToObject(e.GetType(), Convert.ToInt64(e) + 1),
        _ => throw new NotSupportedException($"no change for type {v.GetType().Name}: extend Different"),
    };
}
