using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Fantassin. Still the first-generation primitive figure: to be redone at the level of <see cref="WorkerModel"/>.</summary>
public sealed class InfantryModel : Model
{
    public static readonly ModelSpec Spec = new("infantry", ModelKind.Unit, 0.95f, 1, (owner, seed) => new InfantryModel(owner, seed));

    private readonly Node3D _body;
    private float _walkPhase;

    private InfantryModel(int owner, int seed) : base("infantry", owner, seed)
    {
        _body = Pivot(Root, "Body");
        var olive = Palette.Mat(new Color(0.3f, 0.33f, 0.26f));
        Box(_body, new Vector3(0.15f, 0.28f, 0.22f), new Vector3(0, 0.14f, 0), olive);
        Box(_body, new Vector3(0.22f, 0.3f, 0.32f), new Vector3(0, 0.43f, 0), Team(owner));
        Sphere(_body, 0.1f, new Vector3(0, 0.67f, 0), Palette.Mat(Palette.Skin), 8, 5);
        Hemisphere(_body, 0.12f, new Vector3(0, 0.69f, 0), olive);
        Box(_body, new Vector3(0.45f, 0.06f, 0.06f), new Vector3(0.18f, 0.45f, 0.12f), Palette.Mat(Palette.Metal, 0.4f, 0.5f));
        Box(_body, new Vector3(0.12f, 0.2f, 0.26f), new Vector3(-0.15f, 0.45f, 0), olive);
    }

    public override void Animate(in ModelState s)
    {
        bool working = !s.Moving && s.Action is UnitAction.Gather or UnitAction.Build;
        if (s.Moving) _walkPhase += s.Dt * 16f;
        if (working) _walkPhase += s.Dt * 9f;
        float bob = s.Moving ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f : 0f;
        _body.Position = new Vector3(0, bob, 0);
        _body.Rotation = working ? new Vector3(0, 0, -0.25f + Mathf.Sin(_walkPhase) * 0.25f) : Vector3.Zero;
    }
}
