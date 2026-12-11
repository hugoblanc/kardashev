using System.Collections.Generic;
using System.IO;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Core;

/// <summary>
/// Writes a state snapshot (Simulation.Snapshot.cs): little-endian, fixed width, in a fixed order. The same state gives
/// the same bytes on every machine.
/// </summary>
internal sealed class StateWriter
{
    private readonly MemoryStream _stream = new();
    private readonly BinaryWriter _w;

    public StateWriter() => _w = new BinaryWriter(_stream);

    public byte[] ToArray() { _w.Flush(); return _stream.ToArray(); }

    public void Int(int v) => _w.Write(v);
    public void Long(long v) => _w.Write(v);
    public void ULong(ulong v) => _w.Write(v);
    public void Bool(bool v) => _w.Write(v);
    public void Byte(byte v) => _w.Write(v);
    public void Fix(Fix v) => _w.Write(v.Raw);
    public void Vec(FixVec2 v) { _w.Write(v.X.Raw); _w.Write(v.Y.Raw); }

    public void OptVec(FixVec2? v)
    {
        Bool(v.HasValue);
        if (v is { } value) Vec(value);
    }

    public void Cost(Cost c)
    {
        foreach (var kind in Content.Cost.Kinds) Int(c[kind]);
    }

    public void Ints(IReadOnlyList<int> values)
    {
        Int(values.Count);
        foreach (int v in values) Int(v);
    }

    public void Bytes(byte[] values)
    {
        Int(values.Length);
        _w.Write(values);
    }

    public void Shorts(short[] values)
    {
        Int(values.Length);
        foreach (short v in values) _w.Write(v);
    }
}
