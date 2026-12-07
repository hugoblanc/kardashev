using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;

namespace Kardashev.Net.Lockstep;

/// <summary>
/// Input delay from the worst of the last round trips. A full RTT covers the longest path in a
/// star (client to host to other client), plus one tick of margin for frame timing.
/// </summary>
internal sealed class DelayEstimator
{
    private const int Window = 8;
    private const int MsPerTick = 1000 / Simulation.TicksPerSecond;

    private readonly LockstepConfig _config;
    private readonly Queue<long> _samples = new();

    public DelayEstimator(LockstepConfig config)
    {
        _config = config;
        Current = Clamp(config.InputDelay);
    }

    public int Current { get; private set; }

    public void AddRoundTrip(long ms)
    {
        if (!_config.AdaptiveDelay || ms < 0) return;
        _samples.Enqueue(ms);
        if (_samples.Count > Window) _samples.Dequeue();
        long worst = _samples.Max();
        Current = Clamp((int)((worst + MsPerTick - 1) / MsPerTick) + 1);
    }

    private int Clamp(int delay) => System.Math.Clamp(delay, _config.MinInputDelay, System.Math.Max(_config.MinInputDelay, _config.MaxInputDelay));
}
