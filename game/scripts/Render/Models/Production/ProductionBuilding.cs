using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Base of the energy and resource buildings drawn in Blender: grows out of the ground while under construction,
/// then "runs" (wheels, smoke, panels, plasma) once complete, and stops during a strike.
/// Moving parts ease to a stop instead of freezing, so a strike reads as the machine winding down.
/// </summary>
public abstract class ProductionBuilding : GlbModel
{
    private readonly List<CpuParticles3D> _smoke = new();
    private bool _smoking = true, _started;
    /// <summary>0 when stopped, 1 at full run: eased toward the target, multiply animation speeds by it.</summary>
    protected float Drive { get; private set; } = 1f;

    protected ProductionBuilding(string key, int owner, int seed) : base(key, owner, seed) { }

    public sealed override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool running = s.Complete && !s.OnStrike;
        if (_started) Drive = Mathf.MoveToward(Drive, running ? 1f : 0f, s.Dt * 0.8f);
        else Start(running);
        if (running != _smoking) SetSmoke(_smoking = running);
        ShowUpgrades(s);
        Run(s);
    }

    /// <summary>A model created stopped (strike, construction) shows no leftover smoke from its warm-up.</summary>
    private void Start(bool running)
    {
        _started = true;
        Drive = running ? 1f : 0f;
        if (running) return;
        foreach (var p in _smoke) p.Emitting = p.Visible = false;
        _smoking = false;
    }

    /// <summary>Per-frame animation of the moving parts, scaled by <see cref="Drive"/>.</summary>
    protected abstract void Run(in ModelState s);

    /// <summary>A smoke or steam plume attached to the model, switched off while building and during strikes.</summary>
    /// <param name="own">The subclass switches this plume itself (it starts off); otherwise it follows construction and strikes.</param>
    protected CpuParticles3D AddSmoke(Vector3 at, Color color, float size, int amount = 10, float lifetime = 3f, float speed = 0.45f, bool own = false)
    {
        ModelKit.Smoke(Root, at, color, size);
        var p = (CpuParticles3D)Root.GetChild(Root.GetChildCount() - 1);
        if (own) p.Emitting = p.Visible = false;
        else _smoke.Add(p);
        p.Amount = amount;
        p.Lifetime = p.Preprocess = lifetime;
        p.InitialVelocityMin = speed * 0.8f;
        p.InitialVelocityMax = speed * 1.2f;
        return p;
    }

    private void SetSmoke(bool on)
    {
        foreach (var p in _smoke)
        {
            p.Emitting = on;
            if (on) p.Visible = true;
        }
    }

    /// <summary>Gallery poses shared by the family: construction, running (one cycle), strike, burning and both upgrade paths.</summary>
    protected static ModelPose[] Poses(float period) =>
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }, period),
        new("En marche", ModelState.Default, period),
        new("Grève", ModelState.Default with { OnStrike = true }, period),
        new("En feu", ModelState.Default with { Health = 0.2f }, period),
        .. UpgradePoses(period),
    ];
}
