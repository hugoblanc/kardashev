namespace Kardashev.Sim.Entities;

/// <summary>
/// The player's countdowns to the victories of the galaxy (Simulation.GalaxyVictory.cs). The Type III is a team's: every
/// living member of the team carries the same values, advanced together, so that the team keeps its countdown when one
/// of them is beaten.
/// </summary>
public sealed partial class PlayerState
{
    /// <summary>The team holds the Type III threshold, and its countdown runs (or waits) since then.</summary>
    public bool TypeIIIActive { get; internal set; }
    /// <summary>Ticks of the Type III countdown run; back to zero as soon as the team falls under the threshold.</summary>
    public int TypeIIITicksDone { get; internal set; }
    /// <summary>Ticks the Type III waited for the enemies (the safety valve); never set back to zero.</summary>
    public int TypeIIIWaitTicks { get; internal set; }

    /// <summary>Id of the complete Cerveau en couches whose countdown runs (or waits), 0 when none.</summary>
    public int LayeredBrainId { get; internal set; }
    /// <summary>Ticks of the Cerveau's countdown run; a suspended countdown keeps them, a destroyed Cerveau loses them.</summary>
    public int LayeredBrainTicksDone { get; internal set; }
    /// <summary>Ticks a complete Cerveau of the player waited for its enemies (the safety valve); never set back to zero.</summary>
    public int LayeredBrainWaitTicks { get; internal set; }
    public bool LayeredBrainActive => LayeredBrainId != 0;
}
