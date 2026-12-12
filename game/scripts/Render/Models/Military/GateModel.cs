using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Porte (1x1), built by art/models/gate.py: two pillars and two steel leaves. The leaves swing open while the gate is
/// open (<see cref="ModelState.Open"/>) and shut after; the gate turns a quarter to follow a north-south wall.
/// </summary>
public sealed class GateModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.GateKey, ModelKind.Building, 1.3f, 1, (owner, seed) => new GateModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }),
        new("Fermée", ModelState.Default with { Links = WallLinks.East | WallLinks.West }),
        new("Ouverte", ModelState.Default with { Open = 1f, Links = WallLinks.East | WallLinks.West }, 2f),
        new("Mur nord-sud, ouverte", ModelState.Default with { Open = 1f, Links = WallLinks.North | WallLinks.South }, 2f),
        new("En feu", ModelState.Default with { Health = 0.2f }),
    ]);

    /// <summary>Openness per second of the leaves: about half a second from shut to open.</summary>
    private const float SwingSpeed = 2.2f;
    private const float OpenAngle = Mathf.Pi * 0.5f;

    private readonly Node3D? _left, _right;
    private float _open = -1f;

    private GateModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.GateKey, owner, seed)
    {
        _left = Part("LeafL");
        _right = Part("LeafR");
    }

    /// <summary>How far the leaves are open, 0 to 1 (the self-test reads it).</summary>
    public float Openness => Mathf.Max(0f, _open);

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool northSouth = (s.Links & (WallLinks.North | WallLinks.South)) != 0 && (s.Links & (WallLinks.East | WallLinks.West)) == 0;
        Scene.Rotation = new Vector3(0, northSouth ? OpenAngle : 0f, 0);
        float target = s.Complete ? s.Open : 0f;
        // The first frame (and the gallery, whose step may be zero) shows the state as is.
        _open = _open < 0f || s.Dt <= 0f ? target : Mathf.MoveToward(_open, target, s.Dt * SwingSpeed);
        float eased = _open * _open * (3f - 2f * _open);
        if (_left != null) _left.Rotation = new Vector3(0, eased * OpenAngle, 0);
        if (_right != null) _right.Rotation = new Vector3(0, -eased * OpenAngle, 0);
    }
}
