using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centrale à fusion (3x3), built by art/models/fusion.py: a pearl tokamak ringed by a violet plasma torus.
/// While it runs, the plasma pulses (glow and a slight swell); during a strike it fades to a dim ember.
/// Upgrades: frosted superconducting coils around the ring (neutral), a public data dish and a visitor kiosk
/// (virtuous), or yellow waste drums, torn hazard tape and amber lights (predatory).
/// </summary>
public sealed class FusionModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new("fusion", ModelKind.Building, 2.2f, 3, (owner, seed) => new FusionModel(owner, seed), Poses(PulseSeconds));

    private const float PulseSeconds = 1.6f, StrikeGlow = 0.12f;
    private readonly StandardMaterial3D? _plasma;
    private readonly float _glow;
    private readonly Color _albedo;
    private float _phase;

    private FusionModel(int owner, int seed) : base("fusion", owner, seed)
    {
        // One plasma material per plant, so each pulses on its own clock without touching the shared glTF material.
        var surfaces = new List<(MeshInstance3D Mesh, int Surface)>();
        Collect(Scene, surfaces);
        if (surfaces.Count == 0) return;
        _plasma = (StandardMaterial3D)surfaces[0].Mesh.Mesh.SurfaceGetMaterial(surfaces[0].Surface).Duplicate();
        _glow = _plasma.EmissionEnergyMultiplier;
        _albedo = _plasma.AlbedoColor;
        foreach (var (mesh, surface) in surfaces) mesh.SetSurfaceOverrideMaterial(surface, _plasma);
        _phase = seed % 13 / 13f;
    }

    protected override void Run(in ModelState s)
    {
        _phase = (_phase + s.Dt * Drive / PulseSeconds) % 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau);
        float level = Mathf.Lerp(StrikeGlow, 1f, Drive);
        if (_plasma != null)
        {
            _plasma.EmissionEnergyMultiplier = _glow * level * (0.7f + 0.6f * pulse);
            _plasma.AlbedoColor = _albedo.Darkened(0.75f * (1f - level));
        }
        if (Part("Plasma") is { } ring) ring.Scale = Vector3.One * (1f + 0.025f * pulse * Drive);
    }

    private static void Collect(Node node, List<(MeshInstance3D, int)> into)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetMaterial(i)?.ResourceName == "plasma") into.Add((mi, i));
        foreach (var c in node.GetChildren()) Collect(c, into);
    }
}
