using System.Collections.Generic;
using Kardashev.Bots;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Match;

/// <summary>
/// Runs the simulation at a fixed 20 ticks per second from a variable frame rate.
/// Inputs come only through <see cref="ICommandChannel"/>, so the solo loop and the lockstep
/// loop differ by the channel only. Also keeps the previous tick's positions so the renderer
/// can interpolate between two ticks. Pure C#: no Godot dependency.
/// </summary>
public sealed class MatchDriver
{
    public const double TickSeconds = 1.0 / Simulation.TicksPerSecond;
    /// <summary>Never run more ticks than this in one frame (avoids a death spiral after a hitch).</summary>
    public const int MaxTicksPerFrame = 40;

    public Simulation Sim { get; }
    public ICommandChannel Channel { get; }
    /// <summary>1 = real time. --fast raises it.</summary>
    public double Speed { get; set; } = 1.0;
    /// <summary>Only a solo match may pause or change speed: in lockstep every machine must run the same ticks.</summary>
    public bool Paused { get; set; }
    public bool IsSolo => Channel is LocalCommandChannel;
    /// <summary>Fraction of the next tick already elapsed, 0..1, for render interpolation.</summary>
    public float Alpha => (float)(_accumulator / TickSeconds);
    /// <summary>Events of every tick run since MatchScene last handled and cleared them.</summary>
    public List<SimEvent> PendingEvents { get; } = new();
    /// <summary>Players whose Resign command has run (local or remote), for the end screen.</summary>
    public HashSet<int> Resigned { get; } = new();
    /// <summary>Raised before each step with the tick and its commands (the save recorder listens).</summary>
    public event System.Action<int, IReadOnlyList<Command>>? TickExecuted;

    private readonly List<IBot> _bots = new();
    private readonly List<Command> _tickCommands = new();
    private readonly Dictionary<int, (float X, float Y)> _previous = new();
    private double _accumulator;
    private int _botsThoughtForTick = -1;

    public MatchDriver(Simulation sim, ICommandChannel channel)
    {
        Sim = sim;
        Channel = channel;
        SnapshotPositions();
    }

    /// <summary>A bot hosted on this machine. Its commands go through the channel like a human's.</summary>
    public void AddBot(IBot bot) => _bots.Add(bot);
    public IReadOnlyList<IBot> Bots => _bots;

    /// <summary>Raised for every order given through <see cref="Submit"/> (the local player's input, not the bots): audio acknowledgements.</summary>
    public event System.Action<Command>? Submitted;

    /// <summary>A watched match: the spectator's clicks give no order, only the bots play.</summary>
    public bool ReadOnly { get; set; }

    public void Submit(Command command)
    {
        if (ReadOnly) return;
        Channel.Submit(command);
        Submitted?.Invoke(command);
    }

    /// <summary>Advances real time by <paramref name="delta"/> seconds and runs the ticks that are due.</summary>
    public int Advance(double delta)
    {
        if (Paused) return 0;
        _accumulator += delta * Speed + System.Math.Min(Channel.CatchUpTicks, 4) * TickSeconds;
        int ran = 0;
        while (_accumulator >= TickSeconds && ran < MaxTicksPerFrame && !Sim.IsOver)
        {
            if (!RunOneTick()) { _accumulator = System.Math.Min(_accumulator, TickSeconds); break; }
            _accumulator -= TickSeconds;
            ran++;
        }
        if (ran == MaxTicksPerFrame || Sim.IsOver) _accumulator = System.Math.Min(_accumulator, TickSeconds * 0.999);
        return ran;
    }

    private bool RunOneTick()
    {
        if (_botsThoughtForTick != Sim.Tick)
        {
            foreach (var bot in _bots)
                foreach (var cmd in bot.Think(Sim)) Channel.Submit(cmd);
            _botsThoughtForTick = Sim.Tick;
        }
        _tickCommands.Clear();
        if (!Channel.TryTakeTick(Sim.Tick, _tickCommands)) return false;
        SnapshotPositions();
        NoteResigns(_tickCommands);
        TickExecuted?.Invoke(Sim.Tick, _tickCommands);
        Sim.Step(_tickCommands);
        Channel.TickDone(Sim);
        PendingEvents.AddRange(Sim.Events);
        return true;
    }

    /// <summary>Also called for the ticks replayed when a save is loaded.</summary>
    public void NoteResigns(IReadOnlyList<Command> commands)
    {
        foreach (var c in commands)
            if (c.Type == CommandType.Resign) Resigned.Add(c.Player);
    }

    private void SnapshotPositions()
    {
        _previous.Clear();
        foreach (var e in Sim.Entities)
            if (e.Kind == EntityKind.Unit)
                _previous[e.Id] = ((float)e.Position.X.ToDoubleForDisplay(), (float)e.Position.Y.ToDoubleForDisplay());
    }

    /// <summary>Display position of an entity, interpolated between the last two ticks.</summary>
    public (float X, float Y) DisplayPosition(Entity e)
    {
        float x = (float)e.Position.X.ToDoubleForDisplay(), y = (float)e.Position.Y.ToDoubleForDisplay();
        if (e.Kind != EntityKind.Unit || !_previous.TryGetValue(e.Id, out var p)) return (x, y);
        float a = System.Math.Clamp(Alpha, 0f, 1f);
        // A unit that teleported (spawn on a free tile) should not slide across the map.
        if ((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y) > 4f) return (x, y);
        return (p.X + (x - p.X) * a, p.Y + (y - p.Y) * a);
    }
}
