using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Premier Pétale (3x3, L1), built by art/models/first_petal.py: a launch tripod, a mast and the first collector of
/// the Dyson swarm. The six mirror petals stay folded into a bud while the site rises, unfold with the work, and
/// once complete the light collector shows; during the countdown (Producing) the corolla turns and the collector pulses.
/// </summary>
public sealed class PetalModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.PetalKey, ModelKind.Building, 2.9f, 3, (owner, seed) => new PetalModel(owner, seed),
    [
        new("Chantier 15 %", ModelState.Default with { Progress = 0.15f }),
        new("Chantier 50 %", ModelState.Default with { Progress = 0.5f }),
        new("Chantier 85 %", ModelState.Default with { Progress = 0.85f }),
        new("Achevé", ModelState.Default),
        new("Compte à rebours", ModelState.Default with { Producing = true }, 3f),
        new("En feu", ModelState.Default with { Health = 0.2f }),
    ]);

    /// <summary>How far a petal folds up from its open pose while the site is young (a closed bud).</summary>
    private const float Folded = 1.15f;
    private const int Petals = 6;
    private readonly Node3D? _sail, _core;
    private readonly Node3D?[] _petals = new Node3D?[Petals];
    private readonly Vector3[] _hinges = new Vector3[Petals];
    private readonly StandardMaterial3D? _flux;
    private readonly float _glow;
    private float _turn;

    private PetalModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.PetalKey, owner, seed)
    {
        _sail = Part("Sail");
        _core = Part("Core");
        for (int i = 0; i < Petals; i++)
        {
            _petals[i] = Part($"Petal{i}");
            // Petal i points along 30° + 60° i in Blender (x, y); its hinge is the tangent, in Godot axes (x, z, -y).
            float a = Mathf.DegToRad(30f + 360f / Petals * i);
            _hinges[i] = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a));
        }
        _flux = StellarModels.OwnMaterial(Scene, "flux");
        _glow = _flux?.EmissionEnergyMultiplier ?? 1f;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        float open = s.Complete ? 1f : Mathf.Clamp(s.Progress * 1.25f - 0.25f, 0f, 1f);
        for (int i = 0; i < Petals; i++)
            if (_petals[i] is { } petal) petal.Basis = new Basis(_hinges[i], -Folded * (1f - Mathf.SmoothStep(0f, 1f, open)));
        if (_core != null) _core.Visible = s.Complete;
        if (s.Producing) _turn = Mathf.PosMod(_turn + s.Dt * 0.4f, Mathf.Tau);
        if (_sail != null) _sail.Basis = new Basis(Vector3.Up, _turn);
        if (_flux != null) _flux.EmissionEnergyMultiplier = _glow * (s.Producing ? 1f + 0.6f * Mathf.Sin(s.Time * 4f) : 1f);
    }
}
