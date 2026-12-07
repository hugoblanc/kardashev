using System;
using System.Collections.Generic;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

public sealed record LockstepConfig
{
    /// <summary>
    /// Ticks between issuing an order and executing it. Starting value, and the fixed value when
    /// <see cref="AdaptiveDelay"/> is off. 3 ticks = 150 ms at 20 ticks/s.
    /// </summary>
    public int InputDelay { get; init; } = 3;
    public int MinInputDelay { get; init; } = 2;
    public int MaxInputDelay { get; init; } = 12;
    /// <summary>Follows the measured round trip to the host: ceil(worst recent RTT / 50 ms) + 1.</summary>
    public bool AdaptiveDelay { get; init; } = true;
    /// <summary>Pings double as heartbeats and are sent even when the delay is fixed.</summary>
    public int PingIntervalMs { get; init; } = 500;
    /// <summary>
    /// A peer silent for this long is considered gone (cable pulled, machine asleep: TCP alone may
    /// never notice). The host then drops its seat; a client stops with HostLost.
    /// </summary>
    public int PeerTimeoutMs { get; init; } = 10_000;
    /// <summary>Keeps a text dump of the state at the last hash checkpoints, to diff after a desync.</summary>
    public bool KeepDumps { get; init; }
    /// <summary>Milliseconds clock for pings. Default: a Stopwatch. Tests inject the virtual network clock.</summary>
    public Func<long>? ClockMs { get; init; }

    /// <summary>A single machine: orders run on the very next tick, nothing to wait for.</summary>
    public static LockstepConfig Offline => new() { InputDelay = 0, MinInputDelay = 0, AdaptiveDelay = false };
}

/// <param name="Tick">The tick that was executed (simulation tick before Step).</param>
/// <param name="Commands">Canonical command list passed to Step.</param>
/// <param name="HashAfter">State hash after the step when it was a checkpoint, otherwise null.</param>
public readonly record struct ExecutedTick(int Tick, IReadOnlyList<Command> Commands, ulong? HashAfter);
