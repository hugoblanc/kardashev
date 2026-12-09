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
    /// Stand-ins for the solar system's keys (lot 3 of age 3) until their own models are registered (lot 9): an existing
    /// model of the same role, so that a Forge reads as a station and a corvette as a ship rather than a grey box. A key
    /// with a model of its own never goes through here, so each line is dead as soon as lot 9 lands.
    /// </summary>
    private static readonly Dictionary<string, string> StandIns = new()
    {
        ["stellar_forge"] = "orbital_dock",
        ["construction_swarm"] = "cargo",
        ["belt_asteroid"] = "asteroid",
        ["planet_ore"] = "asteroid",
        ["helium_cloud"] = "regolith",
        // The scouts of lot E1, small and fast: the Chasseur's hull until they get their own.
        ["orbital_probe"] = "fighter",
        ["solar_probe"] = "fighter",
    };

    /// <summary>The key whose model draws this content key: its own, else its stand-in, else itself (the grey placeholder).</summary>
    public static string ModelKey(string key) =>
        ModelRegistry.Find(key) == null && StandIns.TryGetValue(key, out var standIn) ? standIn : key;

    /// <summary>Height of the top of the model, for health bars.</summary>
    public static float HeightOf(string key) => ModelRegistry.Find(ModelKey(key))?.Height ?? 1f;

    public static Node3D Building(string key, int owner) => ModelRegistry.Create(ModelKey(key), ModelKind.Building, owner, 0).Root;

    public static Node3D Unit(string key, int owner) => ModelRegistry.Create(ModelKey(key), ModelKind.Unit, owner, 0).Root;

    public static Node3D Node(string key, int seed) => ModelRegistry.Create(ModelKey(key), ModelKind.Node, -1, seed).Root;

    public static Mesh CachedTorus(float inner, float outer) => ModelKit.CachedTorus(inner, outer);
}
