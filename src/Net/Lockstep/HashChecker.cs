using System.Collections.Generic;

namespace Kardashev.Net.Lockstep;

/// <summary>
/// Two machines disagree on the state after <see cref="Tick"/> ticks. The divergence happened
/// after <see cref="LastAgreedTick"/> (last tick both hashes matched, -1 if never) and at or before Tick.
/// </summary>
public sealed record DesyncReport(int Tick, int LastAgreedTick, int LocalSeat, ulong LocalHash, int RemoteSeat, ulong RemoteHash)
{
    public override string ToString() =>
        $"Désynchronisation au tick {Tick} (dernier accord au tick {LastAgreedTick}) : " +
        $"siège {LocalSeat} {LocalHash:x16}, siège {RemoteSeat} {RemoteHash:x16}";
}

/// <summary>Compares local state hashes with the ones other seats report for the same tick.</summary>
internal sealed class HashChecker
{
    private readonly int _localSeat;
    private readonly Dictionary<int, ulong> _local = new();
    private readonly Dictionary<int, List<(int Seat, ulong Hash)>> _waiting = new();
    private readonly Dictionary<int, int> _agreedSeats = new();
    private readonly Dictionary<int, int> _lastAgreed = new();
    private readonly HashSet<(int Seat, int Tick)> _reported = new();

    public HashChecker(int localSeat) => _localSeat = localSeat;

    public DesyncReport? Desync { get; private set; }

    /// <summary>The latest local hash, for a resume snapshot. Tick -1 when none yet.</summary>
    public (int Tick, ulong Hash) LastLocal { get; private set; } = (-1, 0);

    /// <returns>False when this tick was already recorded.</returns>
    public bool AddLocal(int tick, ulong hash)
    {
        if (!_local.TryAdd(tick, hash)) return false;
        if (tick > LastLocal.Tick) LastLocal = (tick, hash);
        if (_waiting.Remove(tick, out var remotes))
            foreach (var (seat, h) in remotes) Compare(seat, tick, h);
        return true;
    }

    /// <returns>False for a hash this seat already reported for this tick.</returns>
    public bool AddRemote(int seat, int tick, ulong hash)
    {
        if (!_reported.Add((seat, tick))) return false;
        if (_local.ContainsKey(tick)) Compare(seat, tick, hash);
        else
        {
            if (!_waiting.TryGetValue(tick, out var list)) _waiting[tick] = list = new();
            list.Add((seat, hash));
        }
        return true;
    }

    /// <summary>True when every seat in <paramref name="seats"/> reported the same hash as ours for this tick.</summary>
    public bool IsConfirmed(int tick, IEnumerable<int> seats)
    {
        _agreedSeats.TryGetValue(tick, out int mask);
        foreach (int s in seats)
            if (s != _localSeat && (mask & (1 << s)) == 0) return false;
        return _local.ContainsKey(tick);
    }

    private void Compare(int seat, int tick, ulong hash)
    {
        ulong local = _local[tick];
        if (local == hash)
        {
            _agreedSeats[tick] = _agreedSeats.GetValueOrDefault(tick) | (1 << seat);
            _lastAgreed[seat] = System.Math.Max(_lastAgreed.GetValueOrDefault(seat, -1), tick);
        }
        else if (Desync == null || tick < Desync.Tick)
        {
            Desync = new DesyncReport(tick, _lastAgreed.GetValueOrDefault(seat, -1), _localSeat, local, seat, hash);
        }
    }
}
