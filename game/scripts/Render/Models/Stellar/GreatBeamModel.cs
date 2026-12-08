using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Grand Faisceau (4x4), the wonder of age 3: built by art/models/great_beam.py. Complete, the emitter crown turns
/// slowly; during the countdown (Producing, as for the First Petal) it turns fast and a column of light rises from
/// the lens toward the stars, with a wide halo around it, pulsing as it pushes the probe.
/// </summary>
public sealed class GreatBeamModel : GlbModel
{
    public static readonly ModelSpec Spec = new(StellarModels.GreatBeam, ModelKind.Building, 4.0f, 4, (owner, seed) => new GreatBeamModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("Achevé", ModelState.Default, 4f),
        new("Décompte", ModelState.Default with { Producing = true }, 4f),
        new("En feu", ModelState.Default with { Health = 0.2f }, 4f),
    ]);

    /// <summary>Top of the lens in art/models/great_beam.py, where the column starts, and how high it rises.</summary>
    private const float LensTop = 3.85f, ColumnHeight = 7f;
    private static readonly Color Light = new(1f, 0.86f, 0.55f);

    private readonly Node3D _column;
    private readonly MeshInstance3D _halo;
    private float _turn, _countdown = -1f;

    private GreatBeamModel(int owner, int seed) : base(StellarModels.GreatBeam, owner, seed)
    {
        _column = new Node3D { Name = "Column", Position = new Vector3(0, LensTop, 0), Visible = false };
        Root.AddChild(_column);
        _column.AddToGroup(StellarModels.NoFraming);
        Beam(0.12f, Palette.Glow(Light, 3f));
        _halo = Beam(0.42f, Palette.Unshaded(Light with { A = 0.22f }));
    }

    private MeshInstance3D Beam(float radius, Material mat)
    {
        var mesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = radius * 0.6f, BottomRadius = radius, Height = ColumnHeight, RadialSegments = 12, Rings = 1, Material = mat },
            Position = new Vector3(0, ColumnHeight / 2f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _column.AddChild(mesh);
        return mesh;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool counting = s.Complete && s.Producing && !s.OnStrike;
        // A model created mid-countdown (joining the view, the gallery) shows the column at once.
        _countdown = _countdown < 0f ? (counting ? 1f : 0f) : Mathf.MoveToward(_countdown, counting ? 1f : 0f, s.Dt * 0.7f);
        float spin = s.Complete && !s.OnStrike ? 0.25f + 1.6f * _countdown : 0f;
        _turn = Mathf.PosMod(_turn + s.Dt * spin, Mathf.Tau);
        if (Part("Array") is { } array) array.Rotation = new Vector3(0, _turn, 0);

        _column.Visible = _countdown > 0.02f;
        if (!_column.Visible) return;
        float pulse = 1f + 0.12f * Mathf.Sin(s.Time * 9f + Seed) + 0.06f * Mathf.Sin(s.Time * 23f);
        // The column shoots up as the countdown starts, then breathes.
        _column.Scale = new Vector3(pulse * _countdown, Mathf.SmoothStep(0f, 1f, _countdown), pulse * _countdown);
        _halo.Scale = Vector3.One * (1f + 0.1f * Mathf.Sin(s.Time * 3f));
    }
}
