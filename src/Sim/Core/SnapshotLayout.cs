using System.Collections.Generic;
using System.Reflection;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Sim.Core;

/// <summary>
/// The fields of the state's classes and of the structs they hold, as a fingerprint written at the head of every snapshot: a snapshot written by a
/// simulation with other fields is refused instead of read wrong, even between two development builds of the same version.
/// </summary>
public static class SnapshotLayout
{
    /// <summary>The classes whose fields a snapshot carries (StateSnapshotTests checks each of their fields).</summary>
    public static readonly IReadOnlyList<System.Type> StateTypes =
        [typeof(Simulation), typeof(PlayerState), typeof(Entity), typeof(MapEconomy), typeof(Ruin), typeof(Objective), typeof(Theatre), typeof(Map), typeof(DetRandom)];

    public static readonly ulong Signature = Compute();

    private static ulong Compute()
    {
        var lines = new List<string>();
        var structs = new List<System.Type>();
        foreach (var type in StateTypes) AddFields(type, lines, structs);
        // The structs the state holds (shells, debris, orders, costs...) are part of its layout too.
        for (int i = 0; i < structs.Count; i++) AddFields(structs[i], lines, structs);
        lines.Sort(System.StringComparer.Ordinal);
        var h = StateHasher.Create();
        foreach (string line in lines)
        {
            foreach (char c in line) h.Add((int)c);
            h.Add(-1);
        }
        return h.Value;
    }

    private static void AddFields(System.Type type, List<string> lines, List<System.Type> structs)
    {
        foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            lines.Add($"{type.Name}.{f.Name}:{TypeName(f.FieldType)}");
            foreach (var t in ValueTypesIn(f.FieldType))
                if (t.Assembly == typeof(SnapshotLayout).Assembly && !t.IsEnum && !structs.Contains(t)) structs.Add(t);
        }
    }

    /// <summary>The type itself, an array's element, a generic's arguments (a nullable's value among them), when value types.</summary>
    public static IEnumerable<System.Type> ValueTypesIn(System.Type t)
    {
        if (t.IsArray) { foreach (var e in ValueTypesIn(t.GetElementType()!)) yield return e; yield break; }
        if (t.IsGenericType)
            foreach (var a in t.GetGenericArguments())
                foreach (var e in ValueTypesIn(a)) yield return e;
        if (t.IsValueType && !t.IsGenericType) yield return t;
    }

    private static string TypeName(System.Type t)
    {
        if (!t.IsGenericType) return t.Name;
        var args = new List<string>();
        foreach (var a in t.GetGenericArguments()) args.Add(TypeName(a));
        return $"{t.Name}<{string.Join(",", args)}>";
    }
}
