using Godot;
using Kardashev.Client.Render.Models;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// What stays a moment after a death, on top of the flash and debris of <see cref="WorldView.SpawnDeath"/>:
/// a soldier or a worker falls and lies still, a wrecked vehicle burns where it stopped, a drone drops spinning,
/// a building slumps into its dust. Then the remains sink into the ground and are freed.
/// </summary>
public sealed partial class WorldView
{
    private const float LieSeconds = 2.5f, SinkSeconds = 1f, SinkDepth = 0.5f;

    private static bool IsPerson(EntityVisual v) =>
        v.Kind == EntityKind.Unit && !v.Flying && ModelRegistry.Find(ModelFactory.ModelKey(v.Key)) is not { Machine: true };

    private void LeaveRemains(EntityVisual v)
    {
        v.Wreck();
        var root = v.Root;
        var start = root.Transform;
        if (v.Kind == EntityKind.Building)
        {
            AddEffect(root, 2.2f, (fx, t) =>
            {
                float slump = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.8f));
                root.Scale = new Vector3(1f + 0.06f * slump, 1f - 0.9f * slump, 1f + 0.06f * slump);
                root.Position = start.Origin + Vector3.Down * 0.3f * Mathf.Max(0f, t - 0.6f) / 0.4f;
            });
            return;
        }
        if (v.Flying)
        {
            float spin = (v.Id % 2 == 0 ? 1f : -1f) * 7f;
            AddEffect(root, 0.8f, (fx, t) =>
            {
                root.Position = start.Origin + Vector3.Down * EntityVisual.FlyHeight * t * t;
                root.Rotation = new Vector3(0.6f * t, start.Basis.GetEuler().Y + spin * t, 0.4f * t);
            });
            return;
        }
        bool person = IsPerson(v);
        if (person && v.PlayDeath(0f))
        {
            // A skinned character falls with its own death clip, then sinks like the others.
            float span = LieSeconds + SinkSeconds, last = 0f;
            AddEffect(root, span, (fx, t) =>
            {
                v.PlayDeath((t - last) * span);
                last = t;
                float sink = Mathf.Max(0f, t * span - LieSeconds) / SinkSeconds;
                root.Position = start.Origin + Vector3.Down * SinkDepth * sink;
            });
            return;
        }
        // People topple sideways around their forward axis (+X), to a random side; wrecks only settle and tilt.
        float side = v.Id % 2 == 0 ? 1f : -1f;
        float life = LieSeconds + SinkSeconds;
        AddEffect(root, life, (fx, t) =>
        {
            float age = t * life;
            float fall = person ? Mathf.Min(1f, age / 0.45f) : Mathf.Min(1f, age / 0.3f);
            float angle = person ? side * Mathf.Pi / 2f * fall * fall : side * 0.12f * fall;
            float sink = Mathf.Max(0f, age - LieSeconds) / SinkSeconds;
            root.Transform = new Transform3D(start.Basis * new Basis(Vector3.Right, angle), start.Origin + Vector3.Down * SinkDepth * sink);
        });
    }
}
