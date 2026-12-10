using System;
using System.Collections.Generic;
using Kardashev.Bots.Governor;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Match;

/// <summary>
/// The local player's map governors (lot G of plan-technique-age4.md): one per map, off by default, switched on in the
/// map's tab. Every <see cref="MapGovernor.ThinkTicks"/> of play, each governor on thinks with the player's fog and its
/// commands go through the <see cref="ICommandChannel"/> like clicks, so the lockstep and the replays carry them as they
/// are. A setting of this machine for this match: a loaded save starts with every governor off. Pure C#.
/// </summary>
public sealed class GovernorDriver
{
    /// <summary>A unit the player ordered this recently is left alone: its order may still be on its way (lockstep delay).</summary>
    public const int RecentOrderTicks = 5 * Simulation.TicksPerSecond;

    private readonly MatchDriver _driver;
    private readonly Func<int, int, int, bool> _explored;
    private readonly MapGovernor?[] _governors;
    private readonly bool[] _on;
    private readonly Dictionary<int, int> _orderedAt = new();
    private int _thoughtAt = -1;

    public int Player { get; }

    /// <param name="explored">Whether the player's fog has uncovered a tile (theatre, x, y).</param>
    public GovernorDriver(MatchDriver driver, int player, Func<int, int, int, bool> explored)
    {
        _driver = driver;
        Player = player;
        _explored = explored;
        _governors = new MapGovernor?[driver.Sim.Theatres.Count];
        _on = new bool[driver.Sim.Theatres.Count];
        driver.Submitted += OnPlayerOrder;
    }

    /// <summary>Raised when a governor is switched on or off, or its budget changes.</summary>
    public event Action<int>? Changed;

    public int Count => _on.Length;

    /// <summary>
    /// The computer plays the local seat (autoplay): no governor on top of it. A host's bots for an absent guest never
    /// play this machine's player, whose governors stay with its own client.
    /// </summary>
    public bool Suspended
    {
        get
        {
            foreach (var bot in _driver.Bots)
                if (bot.Player == Player) return true;
            return false;
        }
    }

    public bool IsOn(int theatre) => theatre >= 0 && theatre < _on.Length && _on[theatre] && !Suspended;

    public void SetOn(int theatre, bool on)
    {
        if (theatre < 0 || theatre >= _on.Length || _on[theatre] == on) return;
        _on[theatre] = on;
        Changed?.Invoke(theatre);
    }

    public MapGovernor Governor(int theatre) => _governors[theatre] ??= new MapGovernor(Player, theatre);

    public void SetBudget(int theatre, int perMinute)
    {
        Governor(theatre).Budget.PerMinute = perMinute;
        Changed?.Invoke(theatre);
    }

    /// <summary>Called every frame after the match advanced: thinks once per <see cref="MapGovernor.ThinkTicks"/> of play.</summary>
    public void Update()
    {
        var sim = _driver.Sim;
        if (sim.IsOver || Suspended || (_thoughtAt >= 0 && sim.Tick - _thoughtAt < MapGovernor.ThinkTicks)) return;
        _thoughtAt = sim.Tick;
        for (int t = 0; t < _on.Length; t++)
        {
            if (!_on[t]) continue;
            int theatre = t;
            foreach (var command in Governor(t).Think(sim, (x, y) => _explored(theatre, x, y), Busy))
            {
                Remember(command, sim.Tick);
                _driver.Channel.Submit(command);
            }
        }
    }

    private bool Busy(int unit) => _orderedAt.TryGetValue(unit, out int at) && _driver.Sim.Tick - at < RecentOrderTicks;

    private void OnPlayerOrder(Command command)
    {
        if (command.Player != Player) return;
        Remember(command, _driver.Sim.Tick);
        if (command.Type != CommandType.Delete) return;
        foreach (var governor in _governors) governor?.NoteDeleted(command.Units);
    }

    private void Remember(Command command, int tick)
    {
        foreach (int id in command.Units) _orderedAt[id] = tick;
        if (_orderedAt.Count < 4096) return;
        foreach (var (id, at) in new List<KeyValuePair<int, int>>(_orderedAt))
            if (tick - at >= RecentOrderTicks) _orderedAt.Remove(id);
    }
}
