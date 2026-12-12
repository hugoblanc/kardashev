using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Core;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Tests;

/// <summary>
/// A state snapshot (Simulation.Snapshot.cs) must give back a simulation that steps exactly like the one saved. Every
/// field of the state's classes is changed alone and must survive a snapshot, unless it is listed below with the reason it
/// needs no saving; played matches of every age are saved and loaded at several moments, then both go on side by side.
/// </summary>
public class StateSnapshotTests
{
    /// <summary>
    /// Fields a snapshot does not carry. A field added to the state fails <see cref="Every_state_field_survives_a_snapshot"/>
    /// until it is written in Simulation.Snapshot.cs, or listed here (or in <see cref="StateComparer.Scratch"/>) with why.
    /// </summary>
    private static readonly Dictionary<string, string> NotSaved = new()
    {
        ["Simulation.Content"] = "the same content object, checked by the save's content fingerprint",
        ["Simulation.Setup"] = "constant, the snapshot is loaded into a simulation created from it",
        ["Simulation.Scenario"] = "constant, from the setup",
        ["Simulation.IsSandbox"] = "a sandbox has no snapshot",
        ["Simulation._groundStarts"] = "constant, start tiles from the setup",
        ["Simulation._players"] = "each player field by field",
        ["Simulation._entities"] = "each entity field by field",
        ["Simulation._theatres"] = "each theatre field by field",
        ["Simulation._ruins"] = "each ruin field by field",
        ["Simulation._objectives"] = "each objective field by field",
        ["Simulation._byId"] = "lookup index of _entities, rebuilt from them",
        ["Simulation._inTransit"] = "each unit in transit field by field, as _entities (ReadTransits; PortalTests)",
        ["Simulation._shellGuns"] = "checked with the shells (Shells_in_flight_keep_their_gun)",
        ["Entity.ShelteredIn"] = "only set on a unit that went into a shelter this tick, removed with the dead before the tick ends",
        ["PlayerState.Index"] = "constant", ["PlayerState.Nation"] = "constant, from the setup", ["PlayerState.Team"] = "constant, from the setup",
        ["PlayerState.NationIndex"] = "constant, from the nation",
        ["Ruin.Index"] = "constant", ["Ruin.Theatre"] = "constant", ["Ruin._map"] = "constant", ["Ruin._site"] = "constant", ["Ruin.Centre"] = "constant",
        ["Objective.Index"] = "constant", ["Objective.Kind"] = "constant, from the generator", ["Objective.TileX"] = "constant", ["Objective.TileY"] = "constant", ["Objective.Centre"] = "constant",
        ["Theatre.Index"] = "constant", ["Theatre.Def"] = "constant", ["Theatre.Map"] = "each map field by field",
        ["Theatre.AnchorDef"] = "constant, from the content", ["Theatre.Exits"] = "constant, from the generator", ["Theatre.DrawsExits"] = "constant",
        ["Theatre.Hub"] = "constant", ["Theatre.Solar"] = "constant", ["Theatre.Galaxy"] = "constant", ["Theatre._layout"] = "constant, from the generator",
        ["Theatre._startZones"] = "rebuilt from the exits drawn", ["Theatre._stars"] = "rebuilt from the exits drawn", ["Theatre._sites"] = "rebuilt from the exits drawn",
        ["Map.Width"] = "constant", ["Map.Height"] = "constant",
    };

    private static MatchSetup Age4Setup => new() { Seed = 3, MaxAge = 4 };

    /// <summary>The object of each state class whose fields are changed one by one, in a match that has every map.</summary>
    private static object OwnerOf(Simulation sim, Type type) => type.Name switch
    {
        nameof(Simulation) => sim,
        nameof(PlayerState) => sim.Players[1],
        nameof(Entity) => sim.Entities.First(e => e.Kind == EntityKind.Unit && e.Owner == 0),
        nameof(MapEconomy) => sim.Players[1].Economies[0],
        nameof(Ruin) => sim.Ruins[0],
        nameof(Objective) => sim.Objectives[0],
        nameof(Theatre) => sim.Theatres.First(t => t.DrawsExits),
        nameof(Map) => sim.Theatres[0].Map,
        nameof(DetRandom) => Field(sim, "_rng"),
        _ => throw new NotSupportedException($"no owner for {type.Name}: extend OwnerOf"),
    };

    [Fact]
    public void Every_state_field_survives_a_snapshot()
    {
        var failures = new List<string>();
        var sim = Simulation.Create(Age4Setup);
        var target = Simulation.Create(Age4Setup);
        byte[] start = sim.SaveState();
        foreach (var type in SnapshotLayout.StateTypes)
            foreach (var f in Fields(type))
            {
                string name = $"{type.Name}.{Name(f)}";
                if (NotSaved.ContainsKey(name) || StateComparer.Scratch.ContainsKey($"{type.Name}.{f.Name}")) continue;
                foreach (var variant in VariantsOf(f))
                {
                    sim.LoadState(start);
                    try
                    {
                        Mutate(sim, OwnerOf(sim, type), f, variant);
                        target.LoadState(sim.SaveState());
                        var diffs = StateComparer.Differences(sim, target, 3);
                        if (diffs.Count > 0) failures.Add($"{name}{Label(variant)} does not survive a snapshot: {string.Join("; ", diffs)}");
                    }
                    catch (Exception e) when (e is NotSupportedException or InvalidDataException)
                    {
                        failures.Add($"{name}: {e.Message}");
                    }
                    // A field left behind by the snapshot would show again in every next check: start from a new match.
                    if (failures.Count > 0 && failures[^1].StartsWith(name)) { sim = Simulation.Create(Age4Setup); target = Simulation.Create(Age4Setup); }
                }
            }
        Assert.True(failures.Count == 0, "Write the field in Simulation.Snapshot.cs (or list it in NotSaved with why):\n" + string.Join("\n", failures));
    }

    [Fact]
    public void Exemptions_name_existing_fields()
    {
        var names = SnapshotLayout.StateTypes.SelectMany(t => Fields(t).Select(f => $"{t.Name}.{Name(f)}")).ToHashSet();
        var raw = SnapshotLayout.StateTypes.SelectMany(t => Fields(t).Select(f => $"{t.Name}.{f.Name}")).ToHashSet();
        Assert.All(NotSaved.Keys, k => Assert.Contains(k, names));
        Assert.All(StateComparer.Scratch.Keys, k => Assert.Contains(k, raw));
    }

    /// <summary>Every class holding state the simulation reaches is in <see cref="SnapshotLayout.StateTypes"/>, so that its fields are checked above.</summary>
    [Fact]
    public void Every_class_of_the_state_is_checked()
    {
        var known = SnapshotLayout.StateTypes.ToHashSet();
        var missing = new SortedSet<string>();
        foreach (var type in known)
            foreach (var f in Fields(type))
            {
                string name = $"{type.Name}.{Name(f)}";
                if (NotSaved.ContainsKey(name) && !NotSaved[name].Contains("field by field") || StateComparer.Scratch.ContainsKey($"{type.Name}.{f.Name}")) continue;
                foreach (var t in Reached(f.FieldType))
                    if (t.Assembly == typeof(Simulation).Assembly && t.IsClass && !known.Contains(t) && !t.IsSubclassOf(typeof(Delegate)))
                        missing.Add($"{name}: {t.Name}");
            }
        Assert.True(missing.Count == 0, "Add these classes to SnapshotLayout.StateTypes (and to OwnerOf):\n" + string.Join("\n", missing));
    }

    /// <summary>The class itself, an array's element, a generic collection's arguments.</summary>
    private static IEnumerable<Type> Reached(Type t)
    {
        if (t.IsArray) return Reached(t.GetElementType()!);
        if (t.IsGenericType) return t.GetGenericArguments().SelectMany(Reached);
        return [t];
    }

    [Theory]
    [InlineData("age1-desert")]
    [InlineData("age1-tundra-4")]
    [InlineData("orbite")]
    [InlineData("systeme")]
    [InlineData("galaxie")]
    public void Played_match_resumes_from_a_snapshot_bit_for_bit(string name)
    {
        var (setup, minutes) = name switch
        {
            "age1-desert" => (new MatchSetup { Seed = 5, MapType = MapType.Desert }, 14),
            "age1-tundra-4" => (new MatchSetup { Seed = 2, MapType = MapType.Tundra, MapSize = MapSizes.MinFor(4),
                                                  Players = [new("usa", 0), new("china", 1), new("usa", 0), new("china", 1)] }, 10),
            "orbite" => (new MatchSetup { Seed = 4, MaxAge = 2, Scenario = "orbite" }, 8),
            "systeme" => (new MatchSetup { Seed = 6, MaxAge = 3, Scenario = "systeme" }, 6),
            _ => (new MatchSetup { Seed = 7, MaxAge = 4, Scenario = "galaxie", MapSize = MapSizes.MinFor(4),
                                   Players = [new("usa", 0), new("china", 1), new("usa", 2), new("china", 3)] }, 6),
        };
        var content = GameContent.CreateDefault();
        var sim = Simulation.Create(setup, content);
        var bots = Enumerable.Range(0, setup.Players.Count).Select(p => BotFactory.CreateBot(BotLevel.Hard, p, seed: setup.Seed)).ToList();
        int end = minutes * 60 * Simulation.TicksPerSecond, every = end / 4, follow = 30 * Simulation.TicksPerSecond;
        var followers = new List<(Simulation Sim, int Until)>();
        var failures = new List<string>();
        while (sim.Tick < end && !sim.IsOver)
        {
            if (sim.Tick > 0 && sim.Tick % every == 0)
            {
                byte[] state = sim.SaveState();
                var loaded = Simulation.Create(setup, content);
                loaded.LoadState(state);
                Check(sim, loaded, "just loaded", failures);
                if (!state.AsSpan().SequenceEqual(loaded.SaveState())) failures.Add($"tick {sim.Tick}: the loaded state saves to other bytes");
                followers.Add((loaded, sim.Tick + follow));
            }
            var commands = bots.SelectMany(b => b.Think(sim)).ToList();
            sim.Step(commands);
            foreach (var (f, until) in followers)
            {
                f.Step(Command.Deserialize(Command.Serialize(commands)));
                if (f.ComputeHash() != sim.ComputeHash()) failures.Add($"tick {sim.Tick}: hash differs after a load");
                if (sim.Tick == until) Check(sim, f, "after going on", failures);
            }
            followers.RemoveAll(f => f.Sim.Tick >= f.Until);
            if (failures.Count > 0) break;
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.True(sim.Entities.Count > 50, $"{sim.Entities.Count} entities: the match should have grown");
    }

    private static void Check(Simulation original, Simulation loaded, string when, List<string> failures)
    {
        var diffs = StateComparer.Differences(original, loaded);
        if (diffs.Count > 0) failures.Add($"tick {original.Tick}, {when}:\n  " + string.Join("\n  ", diffs));
    }

    /// <summary>
    /// A shell keeps the object of its gun, alive or not: the damage rules read it. A destroyed gun is gone from the
    /// entity list but its shell still lands, so the snapshot carries that gun in full.
    /// </summary>
    [Fact]
    public void Shells_in_flight_keep_their_gun()
    {
        var sim = Simulation.Create(new MatchSetup { Seed = 3 });
        var gunner = sim.Entities.First(e => e.Kind == EntityKind.Unit && e.Owner == 0);
        var gone = new Entity { Id = 9999, Kind = EntityKind.Unit, DefIndex = gunner.DefIndex, Owner = 0, Position = gunner.Position, Hp = 0 };
        var shells = (List<ShellFlight>)Field(sim, "_shells");
        var guns = (List<Entity>)Field(sim, "_shellGuns");
        shells.Add(new ShellFlight(500, gunner.Id, 0, gunner.DefIndex, 0, gunner.Position, gunner.Position, 7, 1, 30));
        guns.Add(gunner);
        shells.Add(new ShellFlight(501, gone.Id, 0, gone.DefIndex, 0, gone.Position, gone.Position, 7, 1, 31));
        guns.Add(gone);

        var loaded = Simulation.Create(new MatchSetup { Seed = 3 });
        loaded.LoadState(sim.SaveState());

        Assert.Empty(StateComparer.Differences(sim, loaded));
        var loadedGuns = (List<Entity>)Field(loaded, "_shellGuns");
        Assert.Same(loaded.Entities.First(e => e.Id == gunner.Id), loadedGuns[0]);
        Assert.DoesNotContain(loadedGuns[1], loaded.Entities);
    }

    [Fact]
    public void A_snapshot_of_another_match_is_refused()
    {
        byte[] state = Simulation.Create(new MatchSetup { Seed = 3 }).SaveState();
        Assert.Throws<InvalidDataException>(() => Simulation.Create(new MatchSetup { Seed = 4 }).LoadState(state));
        Assert.Throws<InvalidDataException>(() => Simulation.Create(new MatchSetup { Seed = 3, MaxAge = 2 }).LoadState(state));
        Assert.Throws<InvalidDataException>(() => Simulation.Create(new MatchSetup { Seed = 3 }).LoadState(state[..^1]));
        Assert.Throws<InvalidDataException>(() => Simulation.Create(new MatchSetup { Seed = 3 }).LoadState([.. state, 0]));
        Assert.Throws<InvalidOperationException>(() => Simulation.CreateSandbox().SaveState());
    }

    /// <summary>
    /// A snapshot comes from a file or another machine: a damaged or forged one is refused with
    /// <see cref="InvalidDataException"/>, never another exception, and never with a huge allocation.
    /// </summary>
    [Fact]
    public void A_damaged_snapshot_is_refused_cleanly()
    {
        var setup = new MatchSetup { Seed = 3, MaxAge = 4 };
        var sim = Simulation.Create(setup);
        sim.Run(200);
        byte[] state = sim.SaveState();
        var target = Simulation.Create(setup);
        var rng = new DetRandom(11);
        int refused = 0;
        for (int i = 0; i < 400; i++)
        {
            var bad = (byte[])state.Clone();
            int flips = 1 + rng.Next(4);
            for (int k = 0; k < flips; k++) bad[rng.Next(bad.Length)] ^= (byte)(1 << rng.Next(8));
            try { target.LoadState(bad); }
            catch (InvalidDataException) { refused++; continue; }
            // An accepted state, wrong as it may be, must still play: a forged save cannot crash the match.
            target.Run(20);
        }
        for (int cut = 0; cut < state.Length; cut += 1 + state.Length / 300)
            Assert.Throws<InvalidDataException>(() => target.LoadState(state[..cut]));
        Assert.True(refused > 0);
    }

    // Changing one field ---------------------------------------------------------------------------------------------

    private static object Field(object owner, string name) =>
        owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;

    private static IEnumerable<FieldInfo> Fields(Type t) => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static string Name(FieldInfo f) => f.Name.StartsWith('<') ? f.Name[1..f.Name.IndexOf('>')] : f.Name;

    private static ResourceKind _costKind = ResourceKind.Credits;
    private static FieldInfo? _member;

    /// <summary>
    /// What to change in a field: the field itself, or each resource of a cost, or each member of a struct (a shell, an
    /// order...), so that a member added to a struct and forgotten by the snapshot fails too.
    /// </summary>
    private static IEnumerable<object?> VariantsOf(FieldInfo f)
    {
        var item = SnapshotLayout.ValueTypesIn(f.FieldType).FirstOrDefault();
        if (item == typeof(Cost)) return Cost.Kinds.Cast<object?>();
        if (item != null && IsStateStruct(item)) return Fields(item).Cast<object?>();
        return [null];
    }

    private static bool IsStateStruct(Type t) =>
        t.Assembly == typeof(Simulation).Assembly && !t.IsEnum && t != typeof(Fix) && t != typeof(FixVec2) && t != typeof(Cost);

    private static string Label(object? variant) => variant switch
    {
        ResourceKind k => $" ({k})",
        FieldInfo m => $" ({Name(m)})",
        _ => "",
    };

    private static void Mutate(Simulation sim, object owner, FieldInfo f, object? variant)
    {
        _costKind = variant as ResourceKind? ?? ResourceKind.Credits;
        _member = variant as FieldInfo;
        // An entity id stays below the next id and in order: take the last entity, and move the counter on.
        if (owner is Entity && Name(f) == "Id")
        {
            var last = sim.Entities[^1];
            var next = typeof(Simulation).GetField("_nextId", BindingFlags.Instance | BindingFlags.NonPublic)!;
            next.SetValue(sim, (int)next.GetValue(sim)! + 1);
            foreach (var t in sim.Theatres)
            {
                var occupant = (int[])Field(t.Map, "_occupant");
                for (int i = 0; i < occupant.Length; i++)
                    if (occupant[i] == last.Id) occupant[i] = last.Id + 1;
            }
            var byId = (Dictionary<int, Entity>)Field(sim, "_byId");
            byId.Remove(last.Id);
            byId[last.Id + 1] = last;
            f.SetValue(last, last.Id + 1);
            return;
        }
        if (owner is Simulation && Name(f) == "ClimateTier")
        {
            typeof(Simulation).GetProperty(nameof(Simulation.ClimateTier))!.SetValue(sim, sim.ClimateTier + 1);
            return;
        }
        // The exits drawn decide the start zones, stars and sites of the galaxy: move one the way the game does.
        if (owner is Theatre theatre && Name(f) == "_exitOf")
        {
            int free = Enumerable.Range(0, theatre.Exits.Count).First(e => theatre.HolderOfExit(e) < 0);
            theatre.AssignExit(0, free);
            return;
        }
        // A siphon is on a star of a map that has stars (lot 6e): one valid siphon, with the member of the variant changed.
        if (owner is Simulation && Name(f) == "_siphons")
        {
            var s = new StarSiphon(sim.TheatreIndex(GameContent.GalaxyTheatre), 1, 0, 100, false);
            ((List<StarSiphon>)Field(sim, "_siphons")).Add(_member == null ? s : Name(_member) switch
            {
                nameof(StarSiphon.Theatre) => s with { Theatre = sim.TheatreIndex(GameContent.SolarTheatre), Star = 0 },
                nameof(StarSiphon.Star) => s with { Star = 2 },
                nameof(StarSiphon.Player) => s with { Player = 1 },
                nameof(StarSiphon.TicksLeft) => s with { TicksLeft = 0 },
                _ => s with { Draining = true },
            });
            return;
        }
        object? value = f.GetValue(owner);
        // A shell never goes without its gun (same index in _shellGuns).
        if (owner is Simulation && Name(f) == "_shells")
            ((List<Entity>)Field(sim, "_shellGuns")).Add(sim.Entities.First(e => e.Kind == EntityKind.Unit));
        if (value is IList { Count: 0 } empty && f.FieldType.IsGenericType)
        {
            var item = f.FieldType.GetGenericArguments()[0];
            empty.Add(item == typeof(Cost) ? new Cost(1, 1, 1, 1, 1, 1, 1, 1, 1)
                      : item == typeof(QueuedOrder) ? new QueuedOrder(CommandType.Move, 0, default)
                      : Activator.CreateInstance(item));
        }
        switch (value)
        {
            case DetRandom rng: rng.NextULong(); break;
            case IList list when f.FieldType.IsGenericType: list[0] = Different(list[0]!); break;
            case Array array:
                if (array.Length == 0) throw new NotSupportedException("empty array, nothing to change");
                array.SetValue(array.GetValue(0) is { } first ? Different(first) : NonNull(array.GetType().GetElementType()!, owner), 0);
                break;
            default: f.SetValue(owner, value == null ? NonNull(f.FieldType, owner) : Different(value)); break;
        }
    }

    /// <summary>A value for a field or an item that was null: a position, or a layer of a map that had none.</summary>
    private static object NonNull(Type type, object owner)
    {
        if (type == typeof(FixVec2?) || type == typeof(FixVec2)) return new FixVec2(Fix.FromInt(3), Fix.FromInt(4));
        if (type.IsArray && owner is Map map)
        {
            var layer = Array.CreateInstance(type.GetElementType()!, map.Width * map.Height);
            layer.SetValue(Different(layer.GetValue(0)!), 0);
            return layer;
        }
        throw new NotSupportedException($"no non-null value for {type.Name}: extend NonNull");
    }

    private static object Different(object v) => v switch
    {
        int i => i + 1,
        long l => l + 1,
        ulong u => u + 1,
        short s => (short)(s + 1),
        bool b => !b,
        Fix x => Fix.FromRaw(x.Raw + 1),
        FixVec2 p => new FixVec2(p.X, Fix.FromRaw(p.Y.Raw + 1)),
        ValueTuple<int, int> t => (t.Item1, t.Item2 + 1),
        Cost c => Bump(c, _costKind),
        _ when _member != null && v.GetType() == _member.DeclaringType => WithMember(v, _member),
        MapEconomy m => new MapEconomy { PopCap = m.PopCap + 1 },
        TileFeature t => t ^ TileFeature.Ford,
        Enum e => NextDefined(e),
        _ => throw new NotSupportedException($"no change for type {v.GetType().Name}: extend Different"),
    };

    /// <summary>The next value the enum defines (a snapshot refuses an undefined one).</summary>
    private static object NextDefined(Enum e)
    {
        var values = Enum.GetValues(e.GetType());
        int i = Array.IndexOf(values, e);
        return values.GetValue((i + 1) % values.Length)!;
    }

    /// <summary>A copy of the struct with one member changed (a boxed struct takes the change in place).</summary>
    private static object WithMember(object boxed, FieldInfo member)
    {
        member.SetValue(boxed, Different(member.GetValue(boxed)!));
        return boxed;
    }

    private static Cost Bump(Cost c, ResourceKind kind) => kind switch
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
        _ => throw Cost.UnknownKind(kind),
    };
}
