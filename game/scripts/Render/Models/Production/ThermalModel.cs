using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centrale thermique (3x3), built by art/models/thermal.py: the dirty building. White steam rises from the two
/// cooling towers and thick black smoke from the chimney while it runs; everything stops during a strike.
/// Upgrades: a gas turbine (neutral), a carbon capture column that thins the black plume (virtuous),
/// or soot everywhere and a second black plume from the boiler (predatory).
/// </summary>
public sealed class ThermalModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new("thermal", ModelKind.Building, 2.9f, 3, (owner, seed) => new ThermalModel(owner, seed), Poses(2f));

    private ThermalModel(int owner, int seed) : base("thermal", owner, seed)
    {
        // Tops printed by art/build.sh thermal (Blender x, y, z is Godot x, z, -y).
        AddSmoke(new Vector3(-0.68f, 1.95f, -0.52f), new Color(0.96f, 0.96f, 0.96f, 0.55f), 0.42f, amount: 9, lifetime: 3.2f, speed: 0.4f);
        AddSmoke(new Vector3(0.34f, 1.74f, -0.84f), new Color(0.96f, 0.96f, 0.96f, 0.55f), 0.38f, amount: 8, lifetime: 3.2f, speed: 0.4f);
        _black = AddSmoke(new Vector3(1.06f, 2.9f, -1.02f), new Color(0.1f, 0.095f, 0.09f, 0.92f), 0.25f, amount: 22, lifetime: 4.5f, speed: 0.55f, own: true);
        _captured = AddSmoke(new Vector3(1.06f, 2.9f, -1.02f), new Color(0.45f, 0.44f, 0.43f, 0.5f), 0.18f, amount: 8, lifetime: 3f, speed: 0.5f, own: true);
        _boiler = AddSmoke(new Vector3(0.57f, 1.45f, 0.05f), new Color(0.08f, 0.075f, 0.07f, 0.9f), 0.2f, amount: 16, lifetime: 3.5f, speed: 0.5f, own: true);
    }

    private readonly CpuParticles3D _black, _captured, _boiler;

    /// <summary>The upgrades decide which plumes run: capture thins the chimney's, relaxed norms add the boiler's.</summary>
    protected override void Run(in ModelState s)
    {
        bool running = s.Complete && !s.OnStrike;
        var marks = s.Complete ? s.Upgrades : UpgradeMarks.None;
        bool capture = marks.HasFlag(UpgradeMarks.Virtuous);
        Emit(_black, running && !capture);
        Emit(_captured, running && capture);
        Emit(_boiler, running && marks.HasFlag(UpgradeMarks.Predatory));
    }

    private static void Emit(CpuParticles3D p, bool on)
    {
        if (p.Emitting == on) return;
        p.Emitting = on;
        if (on) p.Visible = true;
    }
}
