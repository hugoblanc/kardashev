using Kardashev.Sim.Math;

namespace Kardashev.Sim.Core;

/// <summary>FNV-1a 64 bits. Used to compare simulation state between machines and runs.</summary>
public struct StateHasher
{
    private ulong _hash;

    public static StateHasher Create() => new() { _hash = 14695981039346656037UL };

    public void Add(long value)
    {
        for (int i = 0; i < 8; i++)
        {
            _hash ^= (byte)(value >> (i * 8));
            _hash *= 1099511628211UL;
        }
    }

    public void Add(int value) => Add((long)value);
    public void Add(bool value) => Add(value ? 1L : 0L);
    public void Add(ulong value) => Add(unchecked((long)value));
    public void Add(Fix value) => Add(value.Raw);
    public void Add(FixVec2 value) { Add(value.X.Raw); Add(value.Y.Raw); }

    public readonly ulong Value => _hash;
}
