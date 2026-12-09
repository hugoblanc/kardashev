using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Pas de tir (3x3): built by art/models/launch_pad.py. While it runs, steam rises from the flame deflector; while it
/// trains a Station module or researches an upgrade (Producing), the tower's "chopstick" arms swing away from the rocket.
/// Upgrades: a recovered first stage on its landing zone (neutral), solar panels and a green-banded electrolyser
/// (virtuous), or the next rocket already waiting on its transporter (predatory).
/// </summary>
public sealed class LaunchPadModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.LaunchPadKey, ModelKind.Building, 2.7f, 3, (owner, seed) => new LaunchPadModel(owner, seed),
        [.. Poses(2f), new("Production", ModelState.Default with { Producing = true }, 2f)]);

    private const float ArmsOpen = 0.9f;
    private readonly Node3D? _arms;
    private float _open;

    private LaunchPadModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.LaunchPadKey, owner, seed)
    {
        _arms = Part("Arms");
        AddSmoke(new Vector3(0.15f, 0.2f, 0.62f), new Color(0.96f, 0.96f, 0.96f, 0.5f), 0.3f, amount: 8, lifetime: 2.6f, speed: 0.35f);
    }

    protected override void Run(in ModelState s)
    {
        _open = Mathf.MoveToward(_open, s.Producing && s.Complete ? 1f : 0f, s.Dt * 1.2f);
        if (_arms != null) _arms.Rotation = new Vector3(0, ArmsOpen * Mathf.SmoothStep(0f, 1f, _open), 0);
    }
}
