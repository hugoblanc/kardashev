namespace Kardashev.Sim.Content;

/// <summary>The three kinds of neutral objectives of the Earth (M18), in the order of <see cref="GameContent.Objectives"/>.</summary>
public enum ObjectiveKind : byte { Deposit, Relay, Depot }

/// <summary>
/// A neutral objective of the Earth (Simulation.Objectives.cs): a place on the map that rewards the team whose armed units
/// hold it, laid out by the map generator between every two neighbouring seats.
/// </summary>
public sealed class ObjectiveDef
{
    public ObjectiveKind Kind { get; init; }
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>What it brings, for the tooltip and the guide.</summary>
    public string Description { get; init; } = "";
    /// <summary>Seconds of armed units of one team alone in the zone to take it (to search it, for the Depot).</summary>
    public int CaptureSeconds { get; init; }
    /// <summary>Materials a minute to its holder.</summary>
    public int MaterialsPerMinute { get; init; }
    /// <summary>Tiles its holder's team sees around it.</summary>
    public int SightTiles { get; init; }
    /// <summary>What the team that searches it first gets, once: the Depot is then empty for everyone.</summary>
    public Cost Loot { get; init; }
}

/// <summary>
/// The neutral objectives of the Earth (M18 of docs/ROADMAP.md): reasons to leave the base in the middle
/// of the match that no single one decides. A Gisement pays Materials while held, as a third of the starting kit's ore runs
/// dry around minute 15; an Antenne relais shows the flank between two neighbours; a Dépôt abandonné is searched once, the
/// first skirmish of the match. Taken by armed units only (workers and medics do not count), by presence, never by attack.
/// </summary>
public sealed partial class GameContent
{
    /// <summary>Radius of an objective's zone, in tiles from its centre: the armed units inside it count, no building stands in it.</summary>
    public int ObjectiveZoneTiles { get; init; } = 4;

    /// <summary>One definition per kind, in <see cref="ObjectiveKind"/> order.</summary>
    public System.Collections.Generic.IReadOnlyList<ObjectiveDef> Objectives { get; init; } =
    [
        new()
        {
            Kind = ObjectiveKind.Deposit, Key = "deposit", Name = "Gisement de lithium", CaptureSeconds = 30, MaterialsPerMinute = 90, SightTiles = 6,
            Description = "Un filon à ciel ouvert : tant que vous le tenez, il verse des Matériaux sans ouvrier.",
        },
        new()
        {
            Kind = ObjectiveKind.Relay, Key = "relay", Name = "Antenne relais", CaptureSeconds = 20, SightTiles = 16,
            Description = "Une antenne de téléphonie : tant que vous la tenez, vous et vos alliés voyez loin autour.",
        },
        new()
        {
            Kind = ObjectiveKind.Depot, Key = "depot", Name = "Dépôt abandonné", CaptureSeconds = 25, SightTiles = 0, Loot = new(0, 150, 100),
            Description = "Un entrepôt laissé à l'abandon : la première équipe qui le fouille emporte son stock, une seule fois.",
        },
    ];

    public ObjectiveDef Objective(ObjectiveKind kind) => Objectives[(int)kind];
}
