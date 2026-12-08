using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Ferme (3x3), built by art/models/farm.py: fields, team-roofed barn, silo, and a wind pump that turns while it runs.
/// Upgrades: an autonomous harvester combs the wheat lane by lane (neutral), drip lines, a rain tank and a hedge
/// (virtuous), or a fenced mega-basin that replaces the vegetable patch (predatory).
/// </summary>
public sealed class FarmModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new("farm", ModelKind.Building, 1.75f, 3, (owner, seed) => new FarmModel(owner, seed), Poses(PassSeconds));

    /// <summary>One pass of the harvester along the wheat, then a U-turn into the next lane (Godot coordinates).</summary>
    private const float PassSeconds = 5f, TurnShare = 0.25f, LaneNear = 1.12f, LaneFar = 0.4f, LaneLeft = -1.2f, LaneWidth = 0.27f;
    private const int Lanes = 5;
    private float _harvest;

    private FarmModel(int owner, int seed) : base("farm", owner, seed) => _harvest = seed % 17 / 17f * Lanes;

    protected override void Run(in ModelState s)
    {
        // Blender's Y axis (the rotor's axle, facing the camera) is Godot's -Z.
        Part("Rotor")?.RotateZ(-s.Dt * 3.5f * Drive);
        var marks = s.Complete ? s.Upgrades : UpgradeMarks.None;
        Show("veg", !marks.HasFlag(UpgradeMarks.Predatory));
        if (marks.HasFlag(UpgradeMarks.Neutral)) Harvest(s.Dt * Drive);
    }

    /// <summary>The harvester drives down a lane, U-turns into the next one and drives back, sweeping five lanes.</summary>
    private void Harvest(float dt)
    {
        if (Part("upg_neutral") is not { } harvester) return;
        _harvest = Mathf.PosMod(_harvest + dt / PassSeconds, Lanes * 2f);
        int pass = (int)_harvest;
        float u = _harvest - pass;
        bool toCamera = pass % 2 == 0;
        int lane = LaneOf(pass), next = LaneOf((pass + 1) % (Lanes * 2));
        float x = LaneLeft + lane * LaneWidth, z, yaw;
        float from = toCamera ? LaneFar : LaneNear, to = toCamera ? LaneNear : LaneFar;
        if (u < 1f - TurnShare)
        {
            z = Mathf.Lerp(from, to, u / (1f - TurnShare));
            yaw = toCamera ? 0f : Mathf.Pi;
        }
        else
        {
            // Half circle from this lane to the next, beyond the end of the lane.
            float t = (u - (1f - TurnShare)) / TurnShare, r = (LaneLeft + next * LaneWidth - x) / 2f;
            float a = t * Mathf.Pi, side = toCamera ? 1f : -1f;
            x += r - r * Mathf.Cos(a);
            z = to + side * Mathf.Abs(r == 0f ? 0.12f : r) * Mathf.Sin(a) * 0.6f;
            yaw = (toCamera ? 0f : Mathf.Pi) + (r >= 0f ? 1f : -1f) * side * a;
        }
        harvester.Position = new Vector3(x, harvester.Position.Y, z);
        harvester.Rotation = new Vector3(0, yaw, 0);
    }

    /// <summary>Lanes 0 to 4 on the way out, 4 to 0 on the way back.</summary>
    private static int LaneOf(int pass) => pass < Lanes ? pass : Lanes * 2 - 1 - pass;
}
