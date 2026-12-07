using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;

namespace Kardashev.Net;

/// <summary>
/// Who controls a player. A seat is one machine in the match: 0 is the host, then 1, 2, ...
/// A bot slot always lives on the host seat: it thinks there and its commands travel like a human's.
/// </summary>
public sealed record PlayerSlot(int Seat, bool IsBot);

/// <summary>Everything every machine must agree on before tick 0.</summary>
public sealed record NetMatch
{
    public required MatchSetup Setup { get; init; }
    /// <summary>One slot per player of <see cref="Setup"/>, same order.</summary>
    public required IReadOnlyList<PlayerSlot> Slots { get; init; }
    public required int SeatCount { get; init; }
    /// <summary>Ticks between two state hash exchanges (20 = once per second).</summary>
    public int HashInterval { get; init; } = 20;
    /// <summary>Tick at which every machine stops, for timed matches and headless runs. 0 = until victory.</summary>
    public int TickLimit { get; init; }

    /// <summary>A single machine: every player is local, humans and bots alike.</summary>
    public static NetMatch Local(MatchSetup setup, params int[] botPlayers) => new()
    {
        Setup = setup,
        Slots = Enumerable.Range(0, setup.Players.Count).Select(p => new PlayerSlot(0, botPlayers.Contains(p))).ToList(),
        SeatCount = 1,
    };

    public IEnumerable<int> PlayersOf(int seat)
    {
        for (int p = 0; p < Slots.Count; p++)
            if (Slots[p].Seat == seat) yield return p;
    }

    public void Validate()
    {
        if (SeatCount < 1 || SeatCount > 16) throw new ArgumentException($"SeatCount {SeatCount} out of range.");
        if (Slots.Count != Setup.Players.Count) throw new ArgumentException("One slot per player is required.");
        if (HashInterval < 1) throw new ArgumentException("HashInterval must be positive.");
        if (TickLimit < 0) throw new ArgumentException("TickLimit cannot be negative.");
        foreach (var s in Slots)
        {
            if (s.Seat < 0 || s.Seat >= SeatCount) throw new ArgumentException($"Seat {s.Seat} out of range.");
            if (s.IsBot && s.Seat != 0) throw new ArgumentException("Bots run on the host seat only.");
        }
    }
}
