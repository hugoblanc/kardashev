using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Mine (2x2), built by art/models/mine.py: team-painted headframe whose sheave wheel turns while it runs,
/// a cage going up and down the shaft and ore chunks riding the conveyor to the pile.
/// Upgrades: a power line and a lit charger (neutral), yellow guard rails and a safety certificate (virtuous),
/// or a cracked tailings pond that replaces the rail cart (predatory).
/// </summary>
public sealed class MineModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new("mine", ModelKind.Building, 2.0f, 2, (owner, seed) => new MineModel(owner, seed), Poses(2f));

    private const int Chunks = 3;
    private const float BeltSeconds = 2.4f, CageSeconds = 4f;
    // Conveyor from the hopper to the pile, from mine.py (Blender x, y, z is Godot x, z, -y).
    private static readonly Vector3 BeltStart = new(-0.2f, 0.54f, 0.12f), BeltEnd = new(0.6f, 0.28f, 0.44f);

    private float _belt, _cage;

    private MineModel(int owner, int seed) : base("mine", owner, seed) { }

    protected override void Run(in ModelState s)
    {
        Show("rails", !(s.Complete && s.Upgrades.HasFlag(UpgradeMarks.Predatory)));
        float dt = s.Dt * Drive;
        Part("Wheel")?.RotateZ(-dt * 3f);
        _belt = (_belt + dt / BeltSeconds) % 1f;
        for (int i = 0; i < Chunks; i++)
            if (Part($"Ore{i}") is { } chunk)
            {
                float t = (_belt + i / (float)Chunks) % 1f;
                chunk.Position = BeltStart + (BeltEnd - BeltStart) * t;
                chunk.Visible = t < 0.96f;
            }
        _cage = (_cage + dt / CageSeconds) % 1f;
        if (Part("Cage") is { } cage)
            cage.Position = cage.Position with { Y = 0.25f + 0.85f * (0.5f - 0.5f * Mathf.Cos(_cage * Mathf.Tau)) };
    }
}
