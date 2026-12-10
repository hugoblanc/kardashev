namespace Kardashev.Sim.Content;

/// <summary>
/// A playable map of a match (docs/design/plan-technique-age2.md, section 3.1): the Earth at age 1, the
/// orbit at age 2, the solar system at age 3, the galactic arm at age 4. Every theatre of a match lives in the same simulation, at the same tick. A match holds every
/// theatre whose <see cref="Age"/> is at most its <see cref="MatchSetup.MaxAge"/> (Simulation.Create).
/// </summary>
public sealed class TheatreDef
{
    public string Key { get; init; } = "";
    /// <summary>Shown to the player (French).</summary>
    public string Name { get; init; } = "";
    /// <summary>"Where" in a sentence shown to the player (French): "sur Terre", "en orbite", "dans le système".</summary>
    [NotInFingerprint]
    public string Where { get; init; } = "";
    /// <summary>The age that opens this theatre.</summary>
    public int Age { get; init; } = 1;
    /// <summary>
    /// Key of the building that holds the theatre; ties between equally near spots go toward it ("home").
    /// Named here rather than read from IsHeadquarters, which carries other effects an orbital dock must not inherit.
    /// </summary>
    public string AnchorBuilding { get; init; } = "";
    /// <summary>
    /// Most A* nodes one path search may expand. The Earth keeps the 8 000 of age 1; a bigger map whose
    /// obstacles are large (a globe to go around) needs more, or ships stop at the edge of the explored area.
    /// </summary>
    public int PathSearchBudget { get; init; } = 8000;
    /// <summary>
    /// How far a path search looks around a blocked goal for a free tile to aim at. It must exceed the radius of
    /// the largest obstacle: a click inside the globe that finds no free tile searches until the budget runs out.
    /// </summary>
    public int BlockedGoalRings { get; init; } = 8;
    /// <summary>Whether a ship or building destroyed here leaves a debris field (Simulation.Debris.cs): the orbit, not the Earth.</summary>
    public bool LeavesDebris { get; init; }
    /// <summary>Radius of the zone where debris is denser and lasts longer (the low orbit), around the map's hub (Theatre.Hub); 0 for none.</summary>
    public int DenseDebrisRadius { get; init; }
    /// <summary>What lays out this map, and how the client draws it.</summary>
    public TheatreGenerator Generator { get; init; }
    /// <summary>Units beside the anchor when the map opens to a player (the Cargos of the orbit); null for none.</summary>
    public string? ArrivalUnit { get; init; }
    public int ArrivalUnitCount { get; init; }
    /// <summary>Stock given with the anchor when the map opens to a player.</summary>
    public Cost ArrivalStock { get; init; }
    /// <summary>
    /// Stock given with the anchor when a return that brings the arrival units lands here (the Swarm seed's Forge,
    /// design-age3-stellaire.md, section 2.2): coming back is worth something even at 0 Flux.
    /// </summary>
    public Cost ReturnStock { get; init; }
    /// <summary>
    /// The catch-up of a late arrival (lot E2): stock given for each whole minute the player opens this map after the first
    /// enemy, one more arrival unit every <see cref="CatchUpUnitEveryMinutes"/>, up to <see cref="CatchUpMaxMinutes"/> (0: none).
    /// </summary>
    public Cost CatchUpPerMinute { get; init; }
    public int CatchUpUnitEveryMinutes { get; init; }
    public int CatchUpMaxMinutes { get; init; }
    /// <summary>
    /// The armed part of the catch-up (decision 83): <see cref="CatchUpWarshipsPerMinute"/> warships of this map for each
    /// whole minute late, taken in turn from this list, up to the same cap; empty for none. Enough to threaten a Grand
    /// Faisceau that waits for the late arrival (lot 0), not to win the war alone.
    /// </summary>
    public string[] CatchUpWarships { get; init; } = [];
    public int CatchUpWarshipsPerMinute { get; init; } = 1;
    /// <summary>The map's housing, given complete beside the anchor as many times as the catch-up's units need (null: none).</summary>
    public string? CatchUpHousing { get; init; }
    public int Index { get; internal set; }
}

/// <summary>Generator of a theatre's map: the Earth, the orbit, the solar system and the galaxy, each from the match's seed and Earth size.</summary>
public enum TheatreGenerator : byte { Ground, Orbit, Solar, Galaxy }

public sealed partial class GameContent
{
    public const string GroundTheatre = "ground";
    public const string OrbitTheatre = "orbit";
    public const string SolarTheatre = "solar";
    /// <summary>Key of the galactic arm of age 4 (plan-technique-age4.md), in every match whose maximum age is 4.</summary>
    public const string GalaxyTheatre = "galaxy";

    /// <summary>Theatres in index order. Index 0 is always the Earth, whose size comes from <see cref="MatchSetup.MapSize"/>.</summary>
    public Registry<TheatreDef> Theatres { get; } = DefaultTheatres();

    private static Registry<TheatreDef> DefaultTheatres()
    {
        var r = new Registry<TheatreDef>();
        AddTheatre(r, new TheatreDef { Key = GroundTheatre, Name = "Terre", Where = "sur Terre", Age = 1, AnchorBuilding = "hq" });
        // A sweep over 44 000 start and goal pairs expanded at most 10 742 nodes on the 220 x 200 orbit of lot 3 (a corner to
        // behind the Moon), above the Earth's 8 000: a search that gives up halfway would leave a fleet stuck on the near side.
        // The budget is twice that, grown with the map's area past 240 x 240 (Theatre.SearchBudget); a goal inside the globe
        // (radius 20) is moved to its edge first (OrbitTheatreTests).
        AddTheatre(r, new TheatreDef
        {
            Key = OrbitTheatre, Name = "Orbite terrestre", Where = "en orbite", Age = 2, AnchorBuilding = OrbitalDockKey,
            Generator = TheatreGenerator.Orbit,
            // Two Cargos (design-age2-planetaire.md, section 0), the 200 Orbital mass of the design, and enough
            // Advanced materials for a first Cargo, since everything in orbit is also paid in them.
            ArrivalUnit = CargoKey, ArrivalUnitCount = 2, ArrivalStock = new(0, 0, 0, AdvancedMaterials: 100, OrbitalMass: 200),
            CatchUpPerMinute = new(0, 0, 0, AdvancedMaterials: 20, OrbitalMass: 50), CatchUpUnitEveryMinutes = 3, CatchUpMaxMinutes = 10,
            PathSearchBudget = 22_000, BlockedGoalRings = World.OrbitMapGenerator.EarthRadius + 4,
            // The low orbit, where the Docks stand, out to halfway to the medium orbit (design-age2-planetaire.md, section 3).
            LeavesDebris = true,
            DenseDebrisRadius = (World.OrbitMapGenerator.LowOrbitRadius + World.OrbitMapGenerator.MediumOrbitRadius) / 2,
        });
        // The solar system (plan-technique-age3.md, lot 3). A sweep of the map at 2, 3, 4 and 8 players expands at most
        // 13 100 nodes, corner to corner around the Sun (SolarMapTests); the orbit's 22 000 keeps a third in hand, and grows with the map.
        AddTheatre(r, new TheatreDef
        {
            Key = SolarTheatre, Name = "Système solaire", Where = "dans le système", Age = 3, AnchorBuilding = StellarForgeKey,
            Generator = TheatreGenerator.Solar,
            // Two Essaims and the stocks of design-age3-stellaire.md, sections 2.1 (opening) and 2.2 (Swarm seed).
            ArrivalUnit = ConstructionSwarmKey, ArrivalUnitCount = 2, ArrivalStock = new(0, 0, 0, AdvancedMaterials: 200, Flux: 300),
            ReturnStock = new(0, 0, 0, AdvancedMaterials: 200, Flux: 150),
            CatchUpPerMinute = new(0, 0, 0, AdvancedMaterials: 120, Flux: 60), CatchUpUnitEveryMinutes = 2, CatchUpMaxMinutes = 10,
            // Two warships a minute late (decision 83): Difficile duels where both arrive, the first one wins 65 % of them
            // (83 % with none; one a minute changed nothing, three fell to 27 %). The Remorqueur breaks the Beam, the
            // Frégate holds the line, the Corvette answers the Nuées and the enemy Remorqueurs.
            CatchUpWarships = [StellarFrigateKey, TugKey, CorvetteKey], CatchUpWarshipsPerMinute = 2, CatchUpHousing = SolarHabitatKey,
            PathSearchBudget = 22_000, BlockedGoalRings = World.SolarMapGenerator.SunRadius + 4,
        });
        // The galactic arm (lot 3 of plan-technique-age4.md, section 3.1; design-age4-galactique.md, sections 2.2 and 2.3).
        // The path search budget is the system's, grown with the map (GalaxyMapTests sweeps it).
        AddTheatre(r, new TheatreDef
        {
            Key = GalaxyTheatre, Name = "Bras galactique", Where = "dans la galaxie", Age = 4, AnchorBuilding = CitadelKey,
            Generator = TheatreGenerator.Galaxy,
            ArrivalUnit = ReplicatorKey, ArrivalUnitCount = 2, ArrivalStock = new(0, 0, 0, Flux: 400, ExoticMatter: 150),
            ReturnStock = new(0, 0, 0, Flux: 200, ExoticMatter: 100),
            CatchUpPerMinute = new(0, 0, 0, Flux: 150, ExoticMatter: 30), CatchUpUnitEveryMinutes = 2, CatchUpMaxMinutes = 10,
            PathSearchBudget = 22_000, BlockedGoalRings = World.GalaxyMapGenerator.BlackHoleRadius + 4,
        });
        return r;
    }

    private static void AddTheatre(Registry<TheatreDef> r, TheatreDef def) => def.Index = r.Add(def.Key, def);
}
