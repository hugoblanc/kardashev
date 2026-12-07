using Godot;

namespace Kardashev.Client.Game;

/// <summary>
/// Ray tests against what is actually drawn. A building's bounding box includes its masts and antennas:
/// the Centre de gouvernement's box hides whatever stands behind its mast, so a click that only meets
/// the box's empty air must go through to the next entity or the ground.
/// </summary>
public static class Picking
{
    /// <summary>Slab test: distance along the ray to the box, or null when it misses.</summary>
    public static float? RayHit(Aabb box, Vector3 from, Vector3 dir)
    {
        float tMin = 0f, tMax = float.MaxValue;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = from[axis], d = dir[axis], lo = box.Position[axis], hi = box.End[axis];
            if (Mathf.Abs(d) < 1e-6f) { if (o < lo || o > hi) return null; continue; }
            float t1 = (lo - o) / d, t2 = (hi - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return null;
        }
        return tMin;
    }

    private static readonly System.Collections.Generic.Dictionary<Mesh, Vector3[]> Faces = new();

    /// <summary>
    /// Distance along the ray to the nearest triangle of the visible meshes under <paramref name="model"/>, or null.
    /// Models are one merged mesh per building, so only their triangles tell the mast from the air around it.
    /// </summary>
    public static float? MeshHit(Node3D model, Vector3 from, Vector3 dir)
    {
        float? best = null;
        Walk(model, from, dir, ref best);
        return best;
    }

    private static void Walk(Node node, Vector3 from, Vector3 dir, ref float? best)
    {
        if (node is Node3D { Visible: false }) return;
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
        {
            var xf = mi.GlobalTransform;
            if (RayHit(xf * mesh.GetAabb(), from, dir) != null)
            {
                var inv = xf.AffineInverse();
                if (TriangleHit(FacesOf(mesh), inv * from, inv.Basis * dir) is { } local)
                {
                    float t = from.DistanceTo(xf * local);
                    if (best == null || t < best) best = t;
                }
            }
        }
        foreach (var child in node.GetChildren()) Walk(child, from, dir, ref best);
    }

    private static Vector3[] FacesOf(Mesh mesh)
    {
        if (!Faces.TryGetValue(mesh, out var faces)) Faces[mesh] = faces = mesh.GetFaces();
        return faces;
    }

    /// <summary>Nearest point where the ray crosses a triangle (Möller-Trumbore, both faces), or null.</summary>
    private static Vector3? TriangleHit(Vector3[] faces, Vector3 from, Vector3 dir)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 2 < faces.Length; i += 3)
        {
            var a = faces[i];
            var e1 = faces[i + 1] - a;
            var e2 = faces[i + 2] - a;
            var p = dir.Cross(e2);
            float det = e1.Dot(p);
            if (Mathf.Abs(det) < 1e-9f) continue;
            float inv = 1f / det;
            var s = from - a;
            float u = s.Dot(p) * inv;
            if (u < 0f || u > 1f) continue;
            var q = s.Cross(e1);
            float v = dir.Dot(q) * inv;
            if (v < 0f || u + v > 1f) continue;
            float t = e2.Dot(q) * inv;
            if (t > 0f && t < best) best = t;
        }
        return best < float.MaxValue ? from + dir * best : null;
    }
}
