using System.Linq;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// <c>--gallery closeup:KEY</c>: very close views of a skinned character to hunt skinning and modelling defects:
/// at rest and in the middle of a strike, from the front, both sides, the back, 3/4 behind and above, plus the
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
        new("Frappe, face", true, new(1, 0.15f, 0), "spine_02", 2.6f),
        new("Frappe, profil droit", true, new(0, 0.15f, 1), "spine_02", 2.6f),
        new("Frappe, dos", true, new(-1, 0.15f, 0), "spine_02", 2.6f),
        new("Frappe, 3/4 arrière", true, new(-1, 0.5f, 0.9f), "spine_02", 2.6f),
        new("Frappe, cou et nuque", true, new(-1, 0.45f, 0.7f), "neck_01", 0.75f),
        new("Frappe, main droite", true, new(0.6f, 0.3f, 1), "hand_r", 0.6f),
        new("Frappe, main gauche", true, new(0.6f, 0.3f, -1), "hand_l", 0.6f),
        new("Frappe, dessus", true, new(0.15f, 1, 0), "spine_02", 2.6f),
    ];

    /// <summary>Middle of the downswing of the wood-cutting clip (period 0.97 s, at game speed).</summary>
    private const float StrikeAt = 0.97f * 0.55f;

    private void BuildCloseups(ModelSpec spec, Vector2 size)
    {
        const int cols = 6;
        float top = 30;
        int rows = (CloseViews.Length + cols - 1) / cols;
        float w = size.X / cols, h = (size.Y - top) / rows;
        Title($"{spec.Key} : gros plans de contrôle (peau, cou, mains, visage)", new Vector2(12, 4));
        for (int i = 0; i < CloseViews.Length; i++)
        {
            var view = CloseViews[i];
            var cell = NewCell(new Rect2(i % cols * w, top + i / cols * h, w, h), view.Label);
            var state = view.Strike ? ModelState.Default with { Action = UnitAction.Gather, TargetKey = "forest" } : ModelState.Default;
            Place(cell, spec, 0, Vector3.Zero, 0f, state, view.Strike ? StrikeAt : 0.8f);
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
        var skeleton = Descendants(root).OfType<Skeleton3D>().FirstOrDefault();
        int b = skeleton?.FindBone(bone) ?? -1;
        if (skeleton == null || b < 0) return ((Node3D)root).GlobalPosition + Vector3.Up * 0.6f;
        return skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(b).Origin;
    }

    private static System.Collections.Generic.IEnumerable<Node> Descendants(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            yield return c;
            foreach (var d in Descendants(c)) yield return d;
        }
    }
}
