using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render;

/// <summary>
/// Static models for callers that only need the node tree (HUD icons, placement ghost).
/// Models themselves live in <c>Render/Models</c>, one file per content key, listed in <see cref="ModelRegistry"/>.
/// </summary>
public static class ModelFactory
{
    /// <summary>Height of the top of the model, for health bars.</summary>
    public static float HeightOf(string key) => ModelRegistry.Find(key)?.Height ?? 1f;

    public static Node3D Building(string key, int owner) => ModelRegistry.Create(key, ModelKind.Building, owner, 0).Root;

    public static Node3D Unit(string key, int owner) => ModelRegistry.Create(key, ModelKind.Unit, owner, 0).Root;

    public static Node3D Node(string key, int seed) => ModelRegistry.Create(key, ModelKind.Node, -1, seed).Root;

    public static Mesh CachedTorus(float inner, float outer) => ModelKit.CachedTorus(inner, outer);
}
