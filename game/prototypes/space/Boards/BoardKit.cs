using System;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>Bodies and bases shared by the space boards: faceted planets, rock fields, planetary bases.</summary>
public static class BoardKit
{
    /// <summary>A faceted planet whose colour blends two tones along latitude bands and noise.</summary>
    public static MeshInstance3D Planet(float radius, Color low, Color high, int seed, float bands = 0f, float relief = 0.03f)
    {
        var noise = new FastNoiseLite { Seed = seed, Frequency = 1.8f, FractalOctaves = 3 };
        return new MeshInstance3D
        {
            Mesh = SpaceKit.Faceted(4, radius,
                d => Mathf.Max(0f, noise.GetNoise3D(d.X, d.Y, d.Z)) * relief,
                d =>
                {
                    float n = noise.GetNoise3D(d.X * 1.3f, d.Y * 1.3f, d.Z * 1.3f) * 0.5f + 0.5f;
                    if (bands > 0) n = Mathf.Lerp(n, Mathf.Sin(d.Y * bands) * 0.5f + 0.5f, 0.7f);
                    return low.Lerp(high, Mathf.Clamp(n, 0f, 1f));
                }),
            MaterialOverride = SpaceKit.VertexColor(0.9f),
        };
    }

    /// <summary>
    /// Real game buildings standing on top of a planet, tilted to its surface, at <paramref name="scale"/>: the
    /// base of a civilisation on that world, read at a glance as "the same kind of base as on Earth".
    /// </summary>
    public static Node3D SurfaceBase(float radius, int owner, string[] keys, float scale, float spread = 0.42f, int seed = 0)
    {
        var root = new Node3D { Name = "Base" };
        for (int i = 0; i < keys.Length; i++)
        {
            float a = i == 0 ? 0 : Mathf.Tau * (i - 1) / Math.Max(1, keys.Length - 1) + seed;
            float tilt = i == 0 ? 0 : spread;
            var normal = new Vector3(Mathf.Sin(tilt) * Mathf.Cos(a), Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Sin(a));
            var model = ModelRegistry.Create(keys[i], ModelKind.Building, owner, seed + i).Root;
            var side = normal.Cross(Vector3.Forward).Normalized();
            if (side.LengthSquared() < 0.01f) side = Vector3.Right;
            var basis = new Basis(side, normal, side.Cross(normal)).Orthonormalized().Scaled(Vector3.One * scale);
            model.Transform = new Transform3D(basis, normal * radius * 0.985f);
            root.AddChild(model);
        }
        return root;
    }

    /// <summary>A field of low-poly rocks in an annulus (or a disc when inner is 0), flattened onto the board.</summary>
    public static MultiMeshInstance3D Rocks(int count, Vector3 centre, float inner, float outer, float minSize, float maxSize, Color colour, int seed, float arcFrom = 0f, float arcTo = Mathf.Tau)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        var mesh = SpaceKit.Faceted(1, 1f, d => (Mathf.Sin(d.X * 7 + d.Z * 5) * 0.5f + 0.5f) * 0.35f - 0.1f, _ => colour);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count };
        for (int i = 0; i < count; i++)
        {
            float a = rng.RandfRange(arcFrom, arcTo);
            float r = Mathf.Sqrt(rng.RandfRange(inner * inner, outer * outer));
            float s = Mathf.Lerp(minSize, maxSize, Mathf.Pow(rng.Randf(), 3f));
            var basis = new Basis(new Vector3(rng.Randf(), rng.Randf(), rng.Randf()).Normalized(), rng.Randf() * Mathf.Tau).Scaled(new Vector3(s, s * 0.7f, s));
            mm.SetInstanceTransform(i, new Transform3D(basis, centre + new Vector3(Mathf.Cos(a) * r, rng.RandfRange(-0.4f, 0.4f), Mathf.Sin(a) * r)));
        }
        return new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = SpaceKit.VertexColor(0.95f) };
    }

    /// <summary>A rich deposit: a cluster of glowing rocks the harvesters go to.</summary>
    public static Node3D Deposit(Color glow, int seed)
    {
        var root = new Node3D();
        root.AddChild(Rocks(5, Vector3.Zero, 0f, 1.6f, 0.5f, 1.1f, new Color(0.42f, 0.38f, 0.36f), seed));
        var light = SpaceKit.Glow(4.5f, glow with { A = 0.8f });
        light.Position = new Vector3(0, 0.6f, 0);
        root.AddChild(light);
        for (int i = 0; i < 3; i++)
        {
            var crystal = new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.35f, 0.9f, 0.35f) }, MaterialOverride = SpaceKit.Emissive(glow, 2.2f) };
            crystal.Position = new Vector3(Mathf.Cos(i * 2.1f + seed) * 0.8f, 0.5f, Mathf.Sin(i * 2.1f + seed) * 0.8f);
            crystal.Rotation = new Vector3(0.3f * (i - 1), i, 0.2f);
            root.AddChild(crystal);
        }
        return root;
    }

    /// <summary>A ring station in orbit: hub, ring and team-coloured lights, the age-2+ counterpart of a headquarters.</summary>
    public static Node3D Station(int owner, float size)
    {
        var root = new Node3D { Name = "Station" };
        var team = Render.Palette.TeamColor(owner);
        var armour = new StandardMaterial3D { AlbedoColor = new Color(0.66f, 0.69f, 0.74f), Roughness = 0.5f, Metallic = 0.3f };
        root.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = size * 0.8f, OuterRadius = size, Rings = 32, RingSegments = 8 }, MaterialOverride = armour });
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = size * 0.25f, BottomRadius = size * 0.3f, Height = size * 0.9f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = team, Roughness = 0.5f } });
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2;
            root.AddChild(SpaceKit.Segment(Vector3.Zero, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * size * 0.85f, size * 0.08f, armour));
            var lamp = SpaceKit.Glow(size * 0.5f, team.Lightened(0.3f));
            lamp.Position = new Vector3(Mathf.Cos(a + 0.78f), 0.1f, Mathf.Sin(a + 0.78f)) * size * 0.9f;
            root.AddChild(lamp);
        }
        return root;
    }
}
