using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Ouvrier squeletté d'une nation (art/models/worker_&lt;nation&gt;.py, sur le mannequin et les animations CC0 de
/// Quaternius, art/lib/humanoid.py). Même contrat que <see cref="WorkerModel"/> : le clip suit l'action, l'outil du
/// geste est dans la main droite, la charge sur le dos ; s'y ajoute une mort jouée par le squelette.
/// La variante d'une nation est choisie par <see cref="ModelFactory.ModelKey(string, string?)"/> (clé worker_&lt;nation&gt;).
/// </summary>
public sealed class WorkerRigModel : GlbModel
{
    public static readonly ModelSpec Usa = SpecFor("worker_usa");
    public static readonly ModelSpec China = SpecFor("worker_china");

    /// <summary>
    /// World speed (m/s) at which the run clip plays at 1x without sliding: its stride (1.14 per second, printed by
    /// art/build.sh) times <see cref="EntityVisual.UnitScale"/>. The worker goes at 2.2 m/s, so the clip plays at about 1.4x.
    /// </summary>
    private const float RunSpeed = 1.14f * EntityVisual.UnitScale;
    private const float ContentSpeed = 2.2f;
    private static readonly string[] Tools = ["tool_hammer", "tool_axe", "tool_pick"];

    private bool _dead;

    private static ModelSpec SpecFor(string key) => new(key, ModelKind.Unit, 0.9f, 1, (owner, seed) => new WorkerRigModel(key, owner, seed),
    [
        new("Repos", ModelState.Default, 2.5f),
        new("Course", ModelState.Default with { Speed = ContentSpeed }, 0.65f),
        new("Bois", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "forest" }, 0.97f),
        new("Minerai", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "ore" }, 1.5f),
        new("Ferme", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "farm" }, 2.5f),
        new("Chantier", ModelState.Default with { Action = UnitAction.Build, TargetKey = "housing" }, 5.2f),
        new("Retour, bois", ModelState.Default with { Speed = ContentSpeed, Cargo = Cargo.Wood }, 0.65f),
        new("Retour, récolte", ModelState.Default with { Speed = ContentSpeed, Cargo = Cargo.Food }, 0.65f),
    ]);

    private WorkerRigModel(string key, int owner, int seed) : base(key, owner, seed) => Equip(ModelState.Default);

    public override void Animate(in ModelState s)
    {
        if (_dead) return;
        float speed = s.Moving ? Mathf.Clamp(s.Speed / RunSpeed, 0.6f, 2.2f) : 1f;
        Play(Equip(s), s.Dt, speed);
    }

    /// <summary>Plays the death clip from its start, then keeps it advancing: the remains call this every frame.</summary>
    public override bool Die(float dt)
    {
        if (!_dead)
        {
            _dead = true;
            foreach (var t in Tools) Show(t, false);
            Play("death_once", 0f, 1f, 0.1f);
        }
        if (Player != null && dt > 0f) Player.Advance(dt);
        return true;
    }

    /// <summary>Shows the tool of the current gesture and what the worker carries; returns the clip to play.</summary>
    private string Equip(in ModelState s)
    {
        string clip = s.Moving ? "walk" : s.Action switch
        {
            UnitAction.Gather => s.TargetKey switch { "ore" => "mine", "farm" => "farm", _ => "chop" },
            UnitAction.Build or UnitAction.Attack => "build",
            _ => "idle",
        };
        string? tool = clip switch { "chop" => "tool_axe", "mine" => "tool_pick", "build" => "tool_hammer", _ => null };
        foreach (var t in Tools) Show(t, t == tool);
        Show("cargo_wood", s.Cargo == Cargo.Wood);
        Show("cargo_food", s.Cargo == Cargo.Food);
        Show("cargo_ore", s.Cargo == Cargo.Ore);
        return clip;
    }
}
