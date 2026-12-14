using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render;

/// <summary>
/// Static models for callers that only need the node tree (HUD icons, placement ghost).
/// Models themselves live in <c>Render/Models</c>, one file per content key, listed in <see cref="ModelRegistry"/>.
/// </summary>
public static class ModelFactory
{
    /// <summary>
    /// Stand-ins for the solar system's resources, which have no model of their own: the orbit's rock of the same role.
    /// A key with a model of its own never goes through here.
    /// </summary>
    private static readonly Dictionary<string, string> StandIns = new()
    {
        ["belt_asteroid"] = "asteroid",
        ["planet_ore"] = "asteroid",
        ["helium_cloud"] = "regolith",
        // The scouts of lot E1, small and fast: the Chasseur's hull until they get their own.
        ["orbital_probe"] = "fighter",
        ["solar_probe"] = "fighter",
        // The supplies of lot E2 are launches: the Pas de tir's Module for the one leaving the Earth, the Graine for the Dock's.
        ["orbit_supply"] = "station_module",
        ["solar_supply"] = "swarm_seed",
        // The galaxy (lot 3 of plan-technique-age4.md) until its own models (lot 5a): the system's piece of the same role.
        ["citadel"] = "stellar_forge",
        ["stellar_collector"] = "swarm_segment",
        ["replicator"] = "construction_swarm",
        ["galactic_probe"] = "fighter",
        ["dead_star_matter"] = "asteroid",
        ["accretion_matter"] = "regolith",
        // What a siphoned star leaves when it goes out (lot 6e): the dead stars' deposit until lot 9.
        ["extinct_star_matter"] = "asteroid",
        // The ways to and from the galaxy (lot 4), seen only as icons: the Graine d'essaim and the Navette of the same role.
        ["galactic_seed"] = "swarm_seed",
        ["galactic_supply"] = "swarm_seed",
        ["galactic_return"] = "return_shuttle",
        // The galaxy's economy (lot 6a of plan-technique-age4.md) until lot 9: the system's building of the same role.
        ["exotic_refinery"] = "scoop_station",
        ["condenser"] = "compute_substrate",
        ["galactic_habitat"] = "solar_habitat",
        // The wonder of the galaxy (lot 6c) until lot 9: the wonder of the system, on the same 4x4 footprint.
        ["layered_brain"] = "great_beam",
        // The galaxy's fleet (lot 6b) until lot 9: the system's ship or building of the same role.
        ["galactic_yard"] = "stellar_yard",
        ["bastion"] = "beam_lance",
        ["sentinel"] = "corvette",
        ["hull_breaker"] = "drone_swarm",
        ["world_ship"] = "stellar_frigate",
        ["relativistic_launcher"] = "tug",
        // The striking worker of a building's picket (ModelDressing): a nation's "striker_<nation>", else the worker.
        ["striker"] = "worker",
        // France's Centrale nucléaire (GameContent.Nation.France.cs) until its own model: the plant of the same clean source.
        ["nuclear_plant"] = "fusion",
        // The AI's Essaim de drones autonomes (12 December 2026): the system's Nuée, a cloud of small drones, reads the same.
        ["autonomous_swarm"] = "drone_swarm",
    };

    /// <summary>The key whose model draws this content key: its own, else its stand-in, else itself (the grey placeholder).</summary>
    public static string ModelKey(string key) =>
        ModelRegistry.Find(key) != null ? key
        : StandIns.TryGetValue(key, out var standIn) ? standIn
        : CommonUnit(key) is { } common ? ModelKey(common)
        : key;

    /// <summary>
    /// A nation's unit drawn with its family's model, until it has its own, stands a little taller than it: the Exosoldat
    /// beside the Fantassin must not read as one more Fantassin. 1 for every other unit.
    /// </summary>
    public static float StandInScale(string key) => CommonUnit(key) != null && ModelRegistry.Find(key) == null ? 1.18f : 1f;

    /// <summary>The common unit a key is a version of, else the key: shots, death sounds and portraits by family.</summary>
    public static string Family(string key) => CommonUnit(key) ?? key;

    /// <summary>
    /// The common unit a nation's unit is a version of (UnitDef.BaseUnit): until its own model is made, the Marine is drawn as
    /// the Fantassin, with the nation's look of it when there is one (<see cref="ModelKey(string, string?)"/>).
    /// </summary>
    private static string? CommonUnit(string key) =>
        DefaultContent.Units.Contains(key) ? DefaultContent.Units[key].BaseUnit : null;

    private static Kardashev.Sim.Content.GameContent DefaultContent => Ui.Guide.GuideBook.Content;

    /// <summary>
    /// The owner's nation's own model when there is one (key "&lt;key&gt;_&lt;nation&gt;", like worker_china), else its
    /// regional style's (a building "&lt;key&gt;_&lt;style&gt;", like hq_eastasia, <see cref="ArchitectureStyles"/>), else <see cref="ModelKey(string)"/>.
    /// <see cref="NationModels"/> off draws every nation with the shared model (comparisons, --perf-models old).
    /// </summary>
    public static string ModelKey(string key, string? nation)
    {
        if (NationModels && nation != null && ModelRegistry.Find($"{key}_{nation}") != null) return $"{key}_{nation}";
        if (NationModels && ArchitectureStyles.VariantKey(key, nation) is { } styled && ModelRegistry.Find(styled)?.Kind == ModelKind.Building) return styled;
        return ModelRegistry.Find(key) == null && !StandIns.ContainsKey(key) && CommonUnit(key) is { } common ? ModelKey(common, nation) : ModelKey(key);
    }

    public static bool NationModels { get; set; } = true;

    /// <summary>Nation drawn for each seat instead of the simulation's: the sandbox has none (benches and captures only).</summary>
    public static string[]? SeatNations { get; set; }

    /// <summary>The nation of an owner in the match shown (set by <see cref="WorldView.Init"/>), for models built without the simulation.</summary>
    public static System.Func<int, string?> OwnerNation { get; set; } = _ => null;

    public static string? NationOf(Kardashev.Sim.Simulation sim, int owner) =>
        SeatNations is { } seats && owner >= 0 && owner < seats.Length ? seats[owner]
        : owner >= 0 && owner < sim.Players.Count ? sim.Players[owner].Nation : null;

    /// <summary>Height of the top of the model, for health bars.</summary>
    public static float HeightOf(string key) => ModelRegistry.Find(ModelKey(key))?.Height ?? 1f;

    /// <summary>A building as its owner's nation draws it (placement ghost, HUD icons).</summary>
    public static Node3D Building(string key, int owner) => ModelRegistry.Create(ModelKey(key, OwnerNation(owner)), ModelKind.Building, owner, 0).Root;

    /// <summary>A unit as its owner's nation draws it (HUD portraits).</summary>
    public static Node3D Unit(string key, int owner) => ModelRegistry.Create(ModelKey(key, OwnerNation(owner)), ModelKind.Unit, owner, 0).Root;

    public static Node3D Node(string key, int seed) => ModelRegistry.Create(ModelKey(key), ModelKind.Node, -1, seed).Root;

    public static Mesh CachedTorus(float inner, float outer) => ModelKit.CachedTorus(inner, outer);
}
