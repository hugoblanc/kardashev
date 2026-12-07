using System.Linq;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Prototypes.Space;

/// <summary>
/// A real age-1 base for the space mock-up: the actual simulation, played by two bots for a few minutes
/// before the first frame, drawn by the game's own <see cref="WorldView"/>. The age-1 board is this base,
/// so that map is the game as it is today.
/// </summary>
public sealed partial class ProtoBase : Node3D
{
    public const int MapTiles = 96;

    public Simulation Sim { get; }
    public MatchDriver Driver { get; }
    public WorldView World { get; private set; } = null!;
    /// <summary>Centre of the local player's headquarters, in world metres.</summary>
    public Vector3 Home { get; }

    public ProtoBase(ulong seed, double minutes)
    {
        Sim = Simulation.Create(new MatchSetup { Seed = seed, MapSize = MapTiles });
        Driver = new MatchDriver(Sim, new LocalCommandChannel());
        Driver.AddBot(BotFactory.CreateBot(BotLevel.Normal, 0, BotProfile.Balanced, seed));
        Driver.AddBot(BotFactory.CreateBot(BotLevel.Normal, 1, BotProfile.Balanced, seed));
        int ticks = (int)(minutes * 60 * Simulation.TicksPerSecond);
        for (int i = 0; i < ticks && !Sim.IsOver; i++) Driver.Advance(MatchDriver.TickSeconds);
        Driver.PendingEvents.Clear();
        var hq = Sim.Entities.First(e => e.Owner == 0 && e.Kind == EntityKind.Building);
        Home = SimBridge.ToWorld(hq.Position);
    }

    public override void _Ready()
    {
        World = new WorldView { Name = "World" };
        AddChild(World);
        World.Init(Sim, Driver, 0, revealAll: true);
    }

    /// <summary>Keeps the match alive in the background (units walk, buildings work) without any player.</summary>
    public void Tick(double delta)
    {
        Driver.Advance(delta);
        if (Driver.PendingEvents.Count == 0) return;
        World.HandleEvents(Driver.PendingEvents);
        Driver.PendingEvents.Clear();
    }
}
