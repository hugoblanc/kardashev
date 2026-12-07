using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Base for buildings: grows out of the ground while under construction and only smokes once complete.
/// Override <see cref="Animate"/> for running parts (fans, wheels, lights) and call the base first.
/// </summary>
public abstract class BuildingModel : Model
{
    private bool _wasComplete = true;

    protected BuildingModel(string key, int owner, int seed) : base(key, owner, seed) { }

    /// <summary>The same team materials every building uses.</summary>
    protected Material TeamMat => ModelKit.Team(Owner);
    protected Material Glow => ModelKit.TeamGlow(Owner);

    public override void Animate(in ModelState s)
    {
        if (!s.Complete)
        {
            Root.Scale = new Vector3(1f, Mathf.Max(0.04f, s.Progress), 1f);
            if (_wasComplete) SetSmoke(false);
            _wasComplete = false;
        }
        else if (!_wasComplete)
        {
            Root.Scale = Vector3.One;
            SetSmoke(true);
            _wasComplete = true;
        }
    }

    private void SetSmoke(bool on)
    {
        foreach (var n in Root.FindChildren("Smoke*", "CPUParticles3D", true, false))
            ((CpuParticles3D)n).Emitting = on;
    }
}
