using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Ouvrier.</summary>
public sealed class WorkerModel : Model
{
    public static readonly ModelSpec Spec = new("worker", ModelKind.Unit, 0.85f, 1, (owner, seed) => new WorkerModel(owner, seed));

    private readonly Node3D _body;
    private readonly MeshInstance3D _cargo;
    private float _walkPhase;

    private WorkerModel(int owner, int seed) : base("worker", owner, seed)
    {
        _body = Pivot(Root, "Body");
        var pants = Palette.Mat(new Color(0.22f, 0.27f, 0.36f));
        Box(_body, new Vector3(0.14f, 0.26f, 0.2f), new Vector3(0, 0.13f, 0), pants);
        Box(_body, new Vector3(0.2f, 0.28f, 0.3f), new Vector3(0, 0.4f, 0), Team(owner));
        Sphere(_body, 0.1f, new Vector3(0, 0.63f, 0), Palette.Mat(Palette.Skin), 8, 5);
        Hemisphere(_body, 0.115f, new Vector3(0, 0.66f, 0), Palette.Mat(Palette.HardHat, 0.5f));
        _cargo = Box(_body, new Vector3(0.18f, 0.18f, 0.18f), new Vector3(-0.17f, 0.42f, 0), Palette.Mat(Palette.Wood));
        _cargo.Name = "Cargo";
        _cargo.Visible = false;
    }

    public override void Animate(in ModelState s)
    {
        bool working = !s.Moving && s.Action is UnitAction.Gather or UnitAction.Build;
        if (s.Moving) _walkPhase += s.Dt * 16f;
        if (working) _walkPhase += s.Dt * 9f;
        float bob = s.Moving ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f : 0f;
        _body.Position = new Vector3(0, bob, 0);
        _body.Rotation = working ? new Vector3(0, 0, -0.25f + Mathf.Sin(_walkPhase) * 0.25f) : Vector3.Zero;
        _cargo.Visible = s.Cargo != Cargo.None;
        if (_cargo.Visible) _cargo.MaterialOverride = Palette.Mat(s.Cargo == Cargo.Food ? new Color(0.55f, 0.75f, 0.25f) : Palette.Wood);
    }
}
