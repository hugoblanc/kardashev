using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Watch;

/// <summary>
/// The camera of a watched match: it frames the biggest fight of the map shown, else the bases in turn, goes to the map
/// of each key moment, and changes map by itself when a bigger fight starts elsewhere. It holds a map at least
/// <see cref="MinDwell"/> real seconds (a moment's map <see cref="MomentHold"/>), so it does not jump back and forth.
/// It stops as soon as the spectator moves the camera or picks a map, until <see cref="Enabled"/> is set again.
/// </summary>
public sealed class WatchDirector
{
    public const double MinDwell = 8, MomentHold = 7, LookEvery = 0.5, BaseEvery = 12;
    /// <summary>Another map takes the camera when its fight has at least this many shooters, and twice the shown one's plus two.</summary>
    public const int SwitchShooters = 4;

    private readonly MatchScene _match;
    private bool _enabled = true;
    private int _expected;
    private Vector3 _applied;
    private Vector3? _target;
    private double _sinceSwitch = 100, _hold, _look, _sinceBase;
    private int _baseCursor;
    private readonly int[] _shooters;
    private readonly Vector3?[] _fights;

    public WatchDirector(MatchScene match)
    {
        _match = match;
        _shooters = new int[match.Sim.Theatres.Count];
        _fights = new Vector3?[match.Sim.Theatres.Count];
        _expected = match.Views.Current;
        _applied = match.Camera.Focus;
    }

    /// <summary>Set false when the spectator takes the camera; true again from the R key or the console button.</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (value == _enabled) return;
            _enabled = value;
            _target = null;
            Rebase();
            _look = 0;
        }
    }

    /// <summary>The camera was taken by the spectator since the last <see cref="Enabled"/>: say so once.</summary>
    public event System.Action? TakenOver;
    /// <summary>Maps the director switched to by itself (moment or fight), for the check.</summary>
    public int Switches { get; private set; }
    /// <summary>Shooters seen on each map at the last look, for the pace: a fight anywhere is worth the reading speed.</summary>
    public int ShootersAnywhere => _shooters.Sum();

    /// <summary>Goes to the map and place of a key moment, and stays there a while.</summary>
    public void Show(KeyMoment m)
    {
        if (!_enabled) return;
        Vector3? at = m.Focus is { } f ? new Vector3(f.X, 0, f.Y) : null;
        if (GoTo(m.Theatre, at)) { _hold = MomentHold; _target = at; }
    }

    public void Update(double delta)
    {
        if (_match.Switching) return;
        if (_match.Views.Current != _expected || _match.Camera.Focus.DistanceTo(_applied) > 0.05f)
        {
            // A map switch the director asked for moves the camera to that map's framing: not the spectator.
            bool ours = _match.Views.Current == _expected && _justSwitched;
            if (_enabled && !ours) { _enabled = false; TakenOver?.Invoke(); }
            Rebase();
        }
        _justSwitched = false;
        _sinceSwitch += delta;
        _sinceBase += delta;
        _hold -= delta;
        _look -= delta;
        if (_look <= 0)
        {
            _look = LookEvery;
            Look();
            if (_enabled) Decide();
        }
        if (!_enabled || _target is not { } target) return;
        _match.Camera.LookAtPoint(_match.Camera.Focus.Lerp(target, 1f - Mathf.Exp(-(float)delta * 2.5f)));
        _applied = _match.Camera.Focus;
    }

    private bool _justSwitched;

    private void Rebase()
    {
        _expected = _match.Views.Current;
        _applied = _match.Camera.Focus;
    }

    private bool GoTo(int theatre, Vector3? at)
    {
        if (theatre == _match.Views.Current) { if (at is { } p) _target = p; return true; }
        if (!_match.CanShow(theatre) || !_match.SwitchTheatre(theatre, at)) return false;
        _target = at;
        _expected = theatre;
        _justSwitched = true;
        _sinceSwitch = 0;
        _sinceBase = 0;
        Switches++;
        return true;
    }

    /// <summary>
    /// The shooters of each map, among units that fired within the last two seconds of game, or the last real second
    /// at high speed (x32 runs sixteen seconds of game between two looks); and the centre of the biggest group.
    /// </summary>
    private void Look()
    {
        var sim = _match.Sim;
        int window = (int)(System.Math.Max(2, _match.Driver.Speed * LookEvery * 2) * Simulation.TicksPerSecond);
        var byMap = new List<Vector3>[_shooters.Length];
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || sim.Tick - e.LastAttackTick > window) continue;
            (byMap[e.Theatre] ??= new()).Add(SimBridge.ToWorld(e.Position));
        }
        for (int t = 0; t < _shooters.Length; t++)
        {
            var list = byMap[t];
            _shooters[t] = list?.Count ?? 0;
            _fights[t] = list == null ? null : Cluster(list);
        }
    }

    private static Vector3 Cluster(List<Vector3> shooters)
    {
        var best = shooters.OrderByDescending(p => shooters.Count(q => q.DistanceSquaredTo(p) < 64f)).First();
        var group = shooters.Where(q => q.DistanceSquaredTo(best) < 64f).ToList();
        return group.Aggregate(Vector3.Zero, (acc, q) => acc + q) / group.Count;
    }

    private void Decide()
    {
        int shown = _match.Views.Current;
        if (_hold <= 0 && _sinceSwitch >= MinDwell)
        {
            int best = -1;
            for (int t = 0; t < _shooters.Length; t++)
                if (t != shown && _match.CanShow(t) && _shooters[t] >= SwitchShooters && _shooters[t] >= 2 * _shooters[shown] + 2 && (best < 0 || _shooters[t] > _shooters[best])) best = t;
            if (best >= 0 && GoTo(best, _fights[best])) return;
        }
        if (_hold > 0) return;
        if (_fights[shown] is { } fight) { _target = fight; _sinceBase = 0; return; }
        if (_sinceBase < BaseEvery && _target != null) return;
        _sinceBase = 0;
        _target = NextBase(shown) ?? _target;
    }

    /// <summary>The anchor of the next player on this map (its Centre de gouvernement on Earth, its Dock in orbit...).</summary>
    private Vector3? NextBase(int theatre)
    {
        var sim = _match.Sim;
        string anchor = sim.Theatres[theatre].Def.AnchorBuilding;
        var bases = sim.Entities.Where(e => e.Alive && e.Theatre == theatre && e.Owner >= 0 && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == anchor).ToList();
        if (bases.Count == 0) return null;
        var b = bases[_baseCursor++ % bases.Count];
        return SimBridge.ToWorld(b.Position) + new Vector3(2, 0, 1);
    }
}
