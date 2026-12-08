using System.Collections.Generic;
using Kardashev.Sim.Commands;

namespace Kardashev.Net.Lockstep;

/// <summary>
/// Commands received per tick and per seat, until every seat has spoken for a tick.
/// Keyed by tick, so arrival order does not matter.
/// </summary>
internal sealed class InputBuffer
{
    private readonly NetMatch _match;
    private readonly Dictionary<int, List<Command>?[]> _byTick = new();
    private readonly int[] _leftFrom;
    private readonly int[] _nextMissing;
    private int _floor;

    /// <param name="firstTick">Tick the match starts at on this machine: 0, or the tick of a resumed match.</param>
    public InputBuffer(NetMatch match, int firstTick = 0)
    {
        _match = match;
        _leftFrom = new int[match.SeatCount];
        _nextMissing = new int[match.SeatCount];
        System.Array.Fill(_leftFrom, int.MaxValue);
        System.Array.Fill(_nextMissing, firstTick);
        _floor = firstTick;
    }

    /// <summary>
    /// A departure known from a resumed match's history. Unlike <see cref="MarkLeft"/>, a tick before the floor is
    /// kept as is: the resign of that seat already ran, and must not run a second time at the floor.
    /// </summary>
    public void RestoreLeft(int seat, int fromTick)
    {
        if (!HasLeft(seat)) _leftFrom[seat] = fromTick;
    }

    /// <summary>Seats gone for good, with their first tick without input, for a resume snapshot.</summary>
    public List<(int Seat, int FromTick)> LeftSeats()
    {
        var left = new List<(int, int)>();
        for (int seat = 0; seat < _match.SeatCount; seat++)
            if (HasLeft(seat)) left.Add((seat, _leftFrom[seat]));
        return left;
    }

    /// <summary>Every input received for a tick not run yet, in tick then seat order, for a resume snapshot.</summary>
    public List<PendingInput> Pending()
    {
        var pending = new List<PendingInput>();
        var ticks = new List<int>(_byTick.Keys);
        ticks.Sort();
        foreach (int tick in ticks)
            for (int seat = 0; seat < _match.SeatCount; seat++)
                if (_byTick[tick][seat] is { } commands) pending.Add(new PendingInput(seat, tick, Command.Serialize(commands)));
        return pending;
    }

    public bool HasLeft(int seat) => _leftFrom[seat] != int.MaxValue;

    /// <summary>First tick without this seat, int.MaxValue while it is in the match.</summary>
    public int LeftFrom(int seat) => _leftFrom[seat];

    /// <summary>Lowest tick for which this seat's input is still unknown.</summary>
    public int NextMissing(int seat) => HasLeft(seat) ? int.MaxValue : _nextMissing[seat];

    /// <summary>
    /// How far ahead of the next executed tick an input may be. No honest seat gets further ahead
    /// than its input delay plus the ticks it may run while others still have to catch up.
    /// </summary>
    public const int MaxTicksAhead = 256;

    /// <returns>False for a duplicate, a tick already executed or too far ahead: such inputs must not be relayed.</returns>
    public bool Add(int seat, int tick, List<Command> commands)
    {
        if (!CanAdd(seat, tick)) return false;
        if (!_byTick.TryGetValue(tick, out var seats)) _byTick[tick] = seats = new List<Command>?[_match.SeatCount];
        seats[seat] = commands;
        while (_byTick.TryGetValue(_nextMissing[seat], out var s) && s[seat] != null) _nextMissing[seat]++;
        return true;
    }

    /// <summary>What <see cref="Add"/> would accept, checked before paying for decoding the commands.</summary>
    public bool CanAdd(int seat, int tick) =>
        tick >= _floor && tick <= _floor + MaxTicksAhead && seat >= 0 && seat < _match.SeatCount && tick < _leftFrom[seat] &&
        !(_byTick.TryGetValue(tick, out var seats) && seats[seat] != null);

    public void MarkLeft(int seat, int fromTick)
    {
        if (!HasLeft(seat)) _leftFrom[seat] = System.Math.Max(fromTick, _floor);
    }

    public bool IsReady(int tick)
    {
        for (int seat = 0; seat < _match.SeatCount; seat++)
            if (!Has(seat, tick)) return false;
        return true;
    }

    public List<int> MissingSeats(int tick)
    {
        var missing = new List<int>();
        for (int seat = 0; seat < _match.SeatCount; seat++)
            if (!Has(seat, tick)) missing.Add(seat);
        return missing;
    }

    /// <summary>
    /// The canonical command list of a ready tick: by player, then in issue order. A command whose
    /// player does not belong to the seat that sent it is dropped, identically on every machine.
    /// </summary>
    public List<Command> Take(int tick)
    {
        _byTick.Remove(tick, out var seats);
        _floor = tick + 1;
        var result = new List<Command>();
        for (int player = 0; player < _match.Slots.Count; player++)
        {
            int seat = _match.Slots[player].Seat;
            if (tick >= _leftFrom[seat])
            {
                if (tick == _leftFrom[seat]) result.Add(Command.Resign(player));
                continue;
            }
            foreach (var c in seats![seat]!)
                if (c.Player == player) result.Add(c);
        }
        return result;
    }

    private bool Has(int seat, int tick) =>
        tick >= _leftFrom[seat] || (_byTick.TryGetValue(tick, out var seats) && seats[seat] != null);
}
