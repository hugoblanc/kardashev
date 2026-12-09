using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Content keys of the solar system's models (age 3, docs/design/design-age3-stellaire.md), drawn before the content
/// exists in the simulation (lot 9 of plan-technique-age3.md): lots 3 and 6 must give their defs these same keys.
/// "stellar_forge" is the anchor key already named by the plan; the others follow the same English snake_case.
/// </summary>
public static class StellarModels
{
    public const string Forge = "stellar_forge", Segment = "swarm_segment", Yard = "stellar_yard", Scoop = "scoop_station",
        Substrate = "compute_substrate", Lance = "beam_lance", GreatBeam = "great_beam";
    public const string Builder = "construction_swarm", Corvette = "corvette", Swarm = "drone_swarm", Frigate = "stellar_frigate",
        Sail = "solar_sail", Tug = "tug";

    /// <summary>Node group of the parts the gallery leaves out of its close-up framing (the Great Beam's column of light).</summary>
    public const string NoFraming = "no_framing";

    private static readonly HashSet<string> Keys = [Forge, Segment, Yard, Scoop, Substrate, Lance, GreatBeam, Builder, Corvette, Swarm, Frigate, Sail, Tug,
        Kardashev.Sim.Content.GameContent.ReturnShuttleKey, Kardashev.Sim.Content.GameContent.MetalCoreKey,
        Kardashev.Sim.Content.GameContent.SolarHabitatKey, Kardashev.Sim.Content.GameContent.SolarFoundryKey];

    /// <summary>True for a model of the solar system board: the gallery shows it over space, as in a match.</summary>
    public static bool Contains(string key) => Keys.Contains(key);

    /// <summary>
    /// One copy per model of the glTF material named <paramref name="name"/>, put on every surface that uses it, so the
    /// model can pulse its glow without touching the other instances. Null when the model has no such surface.
    /// </summary>
    public static StandardMaterial3D? OwnMaterial(Node3D scene, string name)
    {
        var surfaces = new List<(MeshInstance3D Mesh, int Surface)>();
        Collect(scene, name, surfaces);
        if (surfaces.Count == 0) return null;
        var mat = (StandardMaterial3D)surfaces[0].Mesh.Mesh.SurfaceGetMaterial(surfaces[0].Surface).Duplicate();
        foreach (var (mesh, surface) in surfaces) mesh.SetSurfaceOverrideMaterial(surface, mat);
        return mat;
    }

    private static void Collect(Node node, string name, List<(MeshInstance3D, int)> into)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetMaterial(i)?.ResourceName == name) into.Add((mi, i));
        foreach (var c in node.GetChildren()) Collect(c, name, into);
    }
}
