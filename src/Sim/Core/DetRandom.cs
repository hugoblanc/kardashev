namespace Kardashev.Sim.Core;

/// <summary>
/// Deterministic PRNG (SplitMix64). System.Random is banned in the simulation:
/// its algorithm is not guaranteed stable across .NET versions.
/// </summary>
public sealed class DetRandom
{
    private ulong _state;

    public DetRandom(ulong seed) => _state = seed;

    public ulong State => _state;

    /// <summary>Back to a state read from a snapshot (Simulation.Snapshot.cs).</summary>
    internal void Restore(ulong state) => _state = state;

    public ulong NextULong()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Uniform integer in [0, maxExclusive).</summary>
    public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : (int)(NextULong() % (ulong)maxExclusive);

    /// <summary>Uniform integer in [min, maxExclusive).</summary>
    public int Range(int min, int maxExclusive) => min + Next(maxExclusive - min);

    public bool Chance(int percent) => Next(100) < percent;
}
