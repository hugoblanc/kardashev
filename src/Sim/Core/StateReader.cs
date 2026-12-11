using System.Collections.Generic;
using System.IO;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Core;

/// <summary>
/// Reads what <see cref="StateWriter"/> wrote. A snapshot comes from a file or from another machine: every count is
/// bounded by the bytes left, every index and enum is checked against what it points to, and anything out of bounds
/// throws <see cref="InvalidDataException"/> before the simulation could index with it.
/// </summary>
internal sealed class StateReader
{
    private readonly BinaryReader _r;
    private readonly long _length;

    public StateReader(byte[] data)
    {
        _r = new BinaryReader(new MemoryStream(data, writable: false));
        _length = data.Length;
    }

    private long Left => _length - _r.BaseStream.Position;
    public bool AtEnd => Left == 0;

    public int Int() => _r.ReadInt32();
    public long Long() => _r.ReadInt64();
    public ulong ULong() => _r.ReadUInt64();
    public byte Byte() => _r.ReadByte();
    public Fix Fixed() => Fix.FromRaw(_r.ReadInt64());
    public FixVec2 Vec() => new(Fixed(), Fixed());
    public FixVec2? OptVec() => Bool() ? Vec() : null;

    public bool Bool() => Byte() switch
    {
        0 => false,
        1 => true,
        var b => throw Bad($"boolean {b}"),
    };

    /// <summary>An int in [<paramref name="min"/>, <paramref name="maxExclusive"/>).</summary>
    public int Int(int min, int maxExclusive)
    {
        int v = Int();
        return v >= min && v < maxExclusive ? v : throw Bad($"value {v} out of [{min}, {maxExclusive})");
    }

    /// <summary>An index of a list of <paramref name="count"/> items, or -1 when <paramref name="noneAllowed"/>.</summary>
    public int Index(int count, bool noneAllowed = false) => Int(noneAllowed ? -1 : 0, count);

    /// <summary>A list length: never more than the bytes left (each item takes one byte at least), nor than <paramref name="max"/>.</summary>
    public int Count(int max = int.MaxValue)
    {
        int n = Int();
        return n >= 0 && n <= max && n <= Left ? n : throw Bad($"count {n}");
    }

    /// <summary>A count that must be exactly <paramref name="expected"/>: the layout of this match (players, maps, content).</summary>
    public void Expect(int expected, string what)
    {
        int n = Int();
        if (n != expected) throw Bad($"{what}: {n} instead of {expected}");
    }

    public T Enum<T>() where T : struct, System.Enum
    {
        byte b = Byte();
        var v = (T)System.Enum.ToObject(typeof(T), b);
        return System.Enum.IsDefined(v) ? v : throw Bad($"{typeof(T).Name} {b}");
    }

    /// <summary>Every bit a flags enum defines: a stored value with another bit is damaged.</summary>
    public static int AllBits<T>() where T : struct, System.Enum
    {
        int bits = 0;
        foreach (var v in System.Enum.GetValues<T>()) bits |= System.Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture);
        return bits;
    }

    public Cost Cost()
    {
        var v = new int[Content.Cost.Kinds.Count];
        foreach (var kind in Content.Cost.Kinds) v[(int)kind] = Int();
        return new Cost(v[(int)ResourceKind.Food], v[(int)ResourceKind.Materials], v[(int)ResourceKind.Credits],
            v[(int)ResourceKind.Compute], v[(int)ResourceKind.AdvancedMaterials], v[(int)ResourceKind.OrbitalMass],
            v[(int)ResourceKind.Helium3], v[(int)ResourceKind.Flux], v[(int)ResourceKind.ExoticMatter]);
    }

    /// <summary>Exactly <c>into.Length</c> ints into <paramref name="into"/>.</summary>
    public void Ints(int[] into)
    {
        Expect(into.Length, "int array");
        for (int i = 0; i < into.Length; i++) into[i] = Int();
    }

    public List<int> IntList(int max = int.MaxValue)
    {
        int n = Count(max);
        var list = new List<int>(n);
        for (int i = 0; i < n; i++) list.Add(Int());
        return list;
    }

    public byte[] Bytes(int expected)
    {
        Expect(expected, "byte array");
        var bytes = _r.ReadBytes(expected);
        return bytes.Length == expected ? bytes : throw new EndOfStreamException();
    }

    public short[] Shorts(int expected)
    {
        Expect(expected, "short array");
        var values = new short[expected];
        for (int i = 0; i < expected; i++) values[i] = _r.ReadInt16();
        return values;
    }

    public static InvalidDataException Bad(string what) => new($"Bad state snapshot: {what}.");
}
