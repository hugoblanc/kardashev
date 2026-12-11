using System.Linq;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// <c>--gallery closeup:KEY</c>: very close views of a skinned character to hunt skinning and modelling defects:
/// at rest and in the middle of the role's gesture (a strike, an aim), from the front, both sides, the back, 3/4 behind and above, plus the
/// neck and each hand up close. Each view frames a bone of the skeleton, wherever the animation has put it.
/// </summary>
public sealed partial class ModelGallery
{
    private sealed record CloseView(string Label, bool Strike, Vector3 From, string Bone, float Distance);

    private static readonly CloseView[] CloseViews =
    [
        new("Repos, face", false, new(1, 0.15f, 0), "spine_02", 2.3f),
        new("Repos, profil gauche", false, new(0, 0.15f, -1), "spine_02", 2.3f),
        new("Repos, profil droit", false, new(0, 0.15f, 1), "spine_02", 2.3f),
        new("Repos, dos", false, new(-1, 0.15f, 0), "spine_02", 2.3f),
        new("Repos, 3/4 arrière", false, new(-1, 0.5f, 0.9f), "spine_02", 2.3f),
        new("Repos, dessus", false, new(0.15f, 1, 0), "spine_02", 2.3f),
        new("Repos, cou et nuque", false, new(-1, 0.45f, 0.7f), "neck_01", 0.75f),
        new("Repos, visage", false, new(1, 0.2f, 0.35f), "Head", 0.75f),
        new("Repos, main droite", false, new(0.6f, 0.3f, 1), "hand_r", 0.6f),
        new("Repos, main gauche", false, new(0.6f, 0.3f, -1), "hand_l", 0.6f),
        new("Geste, face", true, new(1, 0.15f, 0), "spine_02", 2.6f),
        new("Geste, profil droit", true, new(0, 0.15f, 1), "spine_02", 2.6f),
        new("Geste, dos", true, new(-1, 0.15f, 0), "spine_02", 2.6f),
        new("Geste, 3/4 arrière", true, new(-1, 0.5f, 0.9f), "spine_02", 2.6f),
        new("Geste, cou et nuque", true, new(-1, 0.45f, 0.7f), "neck_01", 0.75f),
        new("Geste, main droite", true, new(0.6f, 0.3f, 1), "hand_r", 0.6f),
        new("Geste, main gauche", true, new(0.6f, 0.3f, -1), "hand_l", 0.6f),
        new("Geste, dessus", true, new(0.15f, 1, 0), "spine_02", 2.6f),
    ];

    /// <summary>Middle of the downswing of the wood-cutting clip (period 0.97 s, at game speed).</summary>
    private const float StrikeAt = 0.97f * 0.55f;

    private void BuildCloseups(ModelSpec spec, Vector2 size)
    {
        const int cols = 6;
        float top = 30;
        int rows = (CloseViews.Length + cols - 1) / cols;
        float w = size.X / cols, h = (size.Y - top) / rows;
        // The gesture of the role: the shouldered aim of a soldier, the heal, a genius's gesture, the striker's placard
        // (its rest pose); otherwise the downswing of the wood cut.
        var poses = RigCatalog.RoleOf(spec.Key)?.Poses ?? [];
        var fight = poses.FirstOrDefault(p => p.State.Action == UnitAction.Attack || p.State.Gesture != null)
                    ?? (poses.Any(p => p.State.Action == UnitAction.Gather) ? null : poses.FirstOrDefault());
        var strike = fight?.State ?? ModelState.Default with { Action = UnitAction.Gather, TargetKey = "forest" };
        float strikeAt = fight != null ? 1.2f : StrikeAt;
        Title($"{spec.Key} : gros plans de contrôle (peau, cou, mains, visage) ; « Geste » : {(fight != null ? fight.Label.ToLowerInvariant() : "coupe du bois")}", new Vector2(12, 4));
        for (int i = 0; i < CloseViews.Length; i++)
        {
            var view = CloseViews[i];
            var cell = NewCell(new Rect2(i % cols * w, top + i / cols * h, w, h), view.Label);
            var state = view.Strike ? strike : ModelState.Default;
            Place(cell, spec, 0, Vector3.Zero, 0f, state, view.Strike ? strikeAt : 0.8f);
            var model = cell.Models[^1].Model;
            cell.Models.Clear();  // frozen at the instant written on the cell
            var focus = BoneWorld(model.Root, view.Bone);
            var cam = new Camera3D { Fov = 30f, Current = true, Near = 0.02f };
            cell.Viewport.AddChild(cam);
            var dir = view.From.Normalized();
            cam.LookAtFromPosition(focus + dir * view.Distance, focus, Mathf.Abs(dir.Y) > 0.9f ? Vector3.Right : Vector3.Up);
        }
    }

    private static Vector3 BoneWorld(Node root, string bone)
    {
        var skeleton = root.FindChildren("*", nameof(Skeleton3D), true, false).OfType<Skeleton3D>().FirstOrDefault();
        int b = skeleton?.FindBone(bone) ?? -1;
        if (skeleton == null || b < 0) return ((Node3D)root).GlobalPosition + Vector3.Up * 0.6f;
        return skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(b).Origin;
    }
}
