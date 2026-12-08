using System.Collections.Generic;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Sim;

public sealed record PlayerSetup(string Nation, int Team);

/// <summary>Everything needed to start the same match on every machine.</summary>
public sealed record MatchSetup
{
    public ulong Seed { get; init; } = 1;
    public int MapSize { get; init; } = 96;
    public IReadOnlyList<PlayerSetup> Players { get; init; } = [new("usa", 0), new("china", 1)];
    /// <summary>Key of the starting point (see <see cref="ScenarioCatalog"/>): "debut" is the normal start.</summary>
    public string Scenario { get; init; } = ScenarioCatalog.Default;
}
