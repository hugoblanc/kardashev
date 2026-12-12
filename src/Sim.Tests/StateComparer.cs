using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Kardashev.Sim.Tests;

/// <summary>
/// Compares two simulations field by field through their whole object graph (players, entities, maps, layouts...),
/// skipping only the <see cref="Scratch"/> fields. Shared objects (the content, the setup) compare equal by reference.
/// </summary>
internal static class StateComparer
{
    /// <summary>
    /// Fields that hold nothing between two steps: buffers refilled before each use, caches keyed on what they derive
    /// from, outputs never read back. Two simulations in the same state may differ there.
    /// </summary>
    public static readonly Dictionary<string, string> Scratch = new()
    {
        ["Simulation._cellNext"] = "spatial index, rebuilt right before each use",
        ["Simulation._cellUnits"] = "spatial index, rebuilt right before each use",
        ["Simulation._pushX"] = "separation buffer, cleared before each use",
        ["Simulation._pushY"] = "separation buffer, cleared before each use",
        ["Simulation._commandBudget"] = "reset at the start of every step",
        ["Simulation._jammers"] = "the living jammers, gathered at the start of every step (Simulation.Jamming.cs)",
        ["Simulation._spots"] = "work spot buffer, refilled before each use",
        ["Simulation._held"] = "work spot buffer, refilled before each use",
        ["Simulation._gatherers"] = "work spot lookup, refilled before each use",
        ["Simulation._zoneCounts"] = "objective zone counts, cleared before each use",
        ["Simulation._events"] = "output of the last step for the client, cleared at the start of every step",
        ["Simulation._storms"] = "sandstorm centres, a function of the tick, cached with the tick they were computed for",
        ["Simulation._stormsTick"] = "cache key of _storms",
        ["Simulation._shelters"] = "climate shelters standing, cached with the tick they were listed for",
        ["Simulation._sheltersTick"] = "cache key of _shelters, reset at the start of every step",
        ["Theatre.<Pathfinder>k__BackingField"] = "path search buffers and regions cache, derived from the grid and its version",
        ["Theatre.CellHead"] = "spatial index, rebuilt right before each use",
        ["Map.<Version>k__BackingField"] = "change counter of the grid, only compared with the pathfinder's cache key",
        ["Simulation._breaches"] = "breach searches of the current tick, cleared when the tick changes and on a load",
        ["Simulation._breachesTick"] = "cache key of _breaches",
        ["Map._fort"] = "walls and gates layer, derived from their entities, rebuilt after a load",
        ["Map.<GateVersion>k__BackingField"] = "change counter of the walls and gates layer, only compared with the pathfinder's cache key",
        ["Entity.<HiddenFrom>k__BackingField"] = "camouflage, derived from the rest of the state, recomputed after each step and after a load",
    };

    public static List<string> Differences(object a, object b, int max = 20)
    {
        var diffs = new List<string>();
        var seen = new HashSet<(object, object)>(new PairComparer());
        Compare(a, b, a.GetType().Name, diffs, seen, max);
        return diffs;
    }

    private static void Compare(object? a, object? b, string path, List<string> diffs, HashSet<(object, object)> seen, int max)
    {
        if (diffs.Count >= max) return;
        if (a == null || b == null)
        {
            if (a != null || b != null) diffs.Add($"{path}: {Show(a)} / {Show(b)}");
            return;
        }
        if (ReferenceEquals(a, b)) return;
        var type = a.GetType();
        if (type != b.GetType()) { diffs.Add($"{path}: type {type.Name} / {b.GetType().Name}"); return; }
        if (type.IsPrimitive || type.IsEnum || a is string or decimal)
        {
            if (!a.Equals(b)) diffs.Add($"{path}: {Show(a)} / {Show(b)}");
            return;
        }
        if (!type.IsValueType && !seen.Add((a, b))) return;
        switch (a)
        {
            case IDictionary da:
                var db = (IDictionary)b;
                if (da.Count != db.Count) { diffs.Add($"{path}: {da.Count} entries / {db.Count}"); return; }
                foreach (DictionaryEntry entry in da)
                {
                    if (!db.Contains(entry.Key)) { diffs.Add($"{path}[{entry.Key}]: missing"); continue; }
                    Compare(entry.Value, db[entry.Key], $"{path}[{entry.Key}]", diffs, seen, max);
                }
                return;
            case IList la:
                var lb = (IList)b;
                if (la.Count != lb.Count) { diffs.Add($"{path}: {la.Count} items / {lb.Count}"); return; }
                for (int i = 0; i < la.Count; i++) Compare(la[i], lb[i], $"{path}[{i}]", diffs, seen, max);
                return;
        }
        for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (Scratch.ContainsKey($"{t.Name}.{f.Name}")) continue;
                Compare(f.GetValue(a), f.GetValue(b), $"{path}.{Pretty(f.Name)}", diffs, seen, max);
            }
    }

    private static string Pretty(string field) => field.StartsWith('<') ? field[1..field.IndexOf('>')] : field;

    private static string Show(object? v) => v?.ToString() ?? "null";

    private sealed class PairComparer : IEqualityComparer<(object, object)>
    {
        public bool Equals((object, object) x, (object, object) y) => ReferenceEquals(x.Item1, y.Item1) && ReferenceEquals(x.Item2, y.Item2);
        public int GetHashCode((object, object) p) => HashCode.Combine(RuntimeHelpers.GetHashCode(p.Item1), RuntimeHelpers.GetHashCode(p.Item2));
    }
}
