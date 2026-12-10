namespace Kardashev.Sim.Entities;

/// <summary>The player's Grand Faisceau (Simulation.GreatBeam.cs): which one counts down, and how far.</summary>
public sealed partial class PlayerState
{
    /// <summary>Id of the complete Grand Faisceau whose countdown runs (or waits), 0 when none.</summary>
    public int GreatBeamId { get; internal set; }
    /// <summary>Ticks of countdown already run; a suspended countdown keeps them and resumes from there.</summary>
    public int GreatBeamTicksDone { get; internal set; }
    /// <summary>
    /// Ticks a complete Grand Faisceau of the player waited for its enemies (lot 0); never set back to zero, even when the
    /// Grand Faisceau is destroyed, so that the safety valve is a total over the match.
    /// </summary>
    public int GreatBeamWaitTicks { get; internal set; }
    /// <summary>
    /// The Grand Faisceau was completed in a match that has the galaxy: it opened that map and is never run again. In a
    /// match without the galaxy the Grand Faisceau wins instead, and this stays false.
    /// </summary>
    public bool GreatBeamDone { get; internal set; }
    /// <summary>A complete Grand Faisceau stands and counts down to the victory.</summary>
    public bool GreatBeamActive => GreatBeamId != 0;
}
