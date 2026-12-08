namespace Kardashev.Sim.Entities;

/// <summary>The player's First Petal (Simulation.Petal.cs): which one counts down, and how far.</summary>
public sealed partial class PlayerState
{
    /// <summary>Id of the complete Petal whose countdown runs, 0 when none.</summary>
    public int PetalId { get; internal set; }
    public int PetalTicksDone { get; internal set; }
    /// <summary>A complete Petal stands and counts down to the passage to type II.</summary>
    public bool PetalActive => PetalId != 0;
}
