using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Parc solaire (3x3), built by art/models/solar.py: four tracker rows framed in the team colour and a team
/// inverter. While it runs, the rows slowly sweep to follow the sun; during a strike they stay where they are.
/// Upgrades: white reflective ground under the rows (neutral), a recycling container (virtuous),
/// or a heap of cracked cheap panels (predatory).
/// </summary>
public sealed class SolarModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new("solar", ModelKind.Building, 1.0f, 3, (owner, seed) => new SolarModel(owner, seed), Poses(SweepSeconds));

    private const int Rows = 4;
    private const float SweepSeconds = 16f, MeanTilt = 0.42f, Swing = 0.38f;
    private float _sun;

    private SolarModel(int owner, int seed) : base("solar", owner, seed) { }

    // A positive tilt turns the cells toward the camera (Godot +Z).
    protected override void Run(in ModelState s)
    {
        _sun += s.Dt * Drive / SweepSeconds;
        float tilt = MeanTilt + Swing * Mathf.Sin(_sun * Mathf.Tau);
        for (int i = 0; i < Rows; i++)
            if (Part($"Row{i}") is { } row) row.Rotation = new Vector3(tilt, 0, 0);
    }
}
