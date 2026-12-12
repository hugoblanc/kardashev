using Kardashev.Sim.Math;

namespace Kardashev.Sim.Entities;

/// <summary>The player's AI programme (Simulation.ArtificialIntelligence.cs): its policy, what it was fed, its level.</summary>
public sealed partial class PlayerState
{
    /// <summary>Index in <see cref="Content.AiRules.PacesPerMinute"/>: how much Compute the programme takes each minute (0 stops it).</summary>
    public int AiPace { get; internal set; }
    /// <summary>Index in <see cref="Content.AiRules.CapacitySteps"/>: the share of that Compute that goes to capacity.</summary>
    public int AiCapacityStep { get; internal set; }
    /// <summary>Compute put into capacity, as counted for the levels (the unbridled AI's bonus included).</summary>
    public Fix AiCapacity { get; internal set; }
    /// <summary>Compute put into alignment.</summary>
    public Fix AiAlignmentInvested { get; internal set; }
    /// <summary>Compute the programme took out of the stock since the start, for the panel and the summaries.</summary>
    public Fix AiSpent { get; internal set; }
    /// <summary>Level reached, 0 (none) to the number of levels; it never goes down.</summary>
    public int AiLevel { get; internal set; }
    /// <summary>Risk that the unbridled AI breaks free, in hundredths of a percent (Simulation.AiDrift.cs).</summary>
    public int AiDriftRisk { get; internal set; }
    /// <summary>Times the AI broke free since the start.</summary>
    public int AiDrifts { get; internal set; }
}
