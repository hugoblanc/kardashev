using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// When a skinned character advances its animation: never off screen (its clock only accumulates), every frame up to
/// the game's camera distance, every second frame beyond, every third when zoomed far out; the characters take turns by
/// their seed so the load stays even. The camera's frustum is read once per frame and per viewport (the gallery has one
/// per cell). Measure: --theatre test --perf 6 --perf-units 500 --perf-mix infantry, with and without --perf-lod off.
/// </summary>
public static class RigLod
{
    /// <summary>Camera distances (m) beyond which a character advances every second, then every third frame.</summary>
    public const float Near = 30f, Far = 46f;
    /// <summary>A character whose centre is this close outside the frustum still animates: its limbs may show.</summary>
    private const float Margin = 1.2f;

    /// <summary>Turns the LOD off (benches comparing with and without it).</summary>
    public static bool Enabled { get; set; } = true;

    private sealed class View
    {
        public Plane[] Planes = [];
        public Vector3 Eye;
    }

    private static readonly Dictionary<ulong, View?> Views = new();
    private static ulong _frame = ulong.MaxValue;

    /// <summary>
    /// Adds dt to the character's pending time; true when it should advance now, dt then holding all the time it missed.
    /// </summary>
    public static bool Due(Node3D root, int seed, ref float pending, ref float dt)
    {
        pending += dt;
        if (!Enabled || !root.IsInsideTree() || ViewOf(root.GetViewport()) is not { } view) return Flush(ref pending, ref dt);
        var at = root.GlobalPosition + Vector3.Up * 0.6f;
        foreach (var plane in view.Planes)
            if (plane.DistanceTo(at) > Margin) return false;
        float distance = view.Eye.DistanceTo(at);
        int every = distance < Near ? 1 : distance < Far ? 2 : 3;
        if (every > 1 && (_frame + (ulong)seed) % (ulong)every != 0) return false;
        return Flush(ref pending, ref dt);
    }

    private static bool Flush(ref float pending, ref float dt)
    {
        dt = pending;
        pending = 0f;
        return true;
    }

    private static View? ViewOf(Viewport? viewport)
    {
        if (viewport == null) return null;
        ulong frame = Engine.GetProcessFrames();
        if (frame != _frame)
        {
            _frame = frame;
            Views.Clear();
        }
        ulong id = viewport.GetInstanceId();
        if (Views.TryGetValue(id, out var view)) return view;
        var camera = viewport.GetCamera3D();
        if (camera != null)
        {
            var planes = camera.GetFrustum();
            view = new View { Planes = new Plane[planes.Count], Eye = camera.GlobalPosition };
            for (int i = 0; i < planes.Count; i++) view.Planes[i] = planes[i];
        }
        Views[id] = view;
        return view;
    }
}
