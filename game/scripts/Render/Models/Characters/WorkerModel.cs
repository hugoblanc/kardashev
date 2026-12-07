using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Ouvrier, the reference model of the art direction: built by art/models/worker.py.
/// Picks the clip and the tool from the action, shows what it carries on its back.
/// </summary>
public sealed class WorkerModel : GlbModel
{
    public static readonly ModelSpec Spec = new("worker", ModelKind.Unit, 0.85f, 1, (owner, seed) => new WorkerModel(owner, seed),
    [
        new("Repos", ModelState.Default, 2f),
        new("Marche", ModelState.Default with { Speed = WalkSpeed }, 0.5f),
        new("Bois", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "forest" }, 20 / 24f),
        new("Minerai", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "ore" }, 1f),
        new("Ferme", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "farm" }, 1f),
        new("Chantier", ModelState.Default with { Action = UnitAction.Build, TargetKey = "housing" }, 0.5f),
        new("Retour, bois", ModelState.Default with { Speed = WalkSpeed, Cargo = Cargo.Wood }, 0.5f),
        new("Retour, récolte", ModelState.Default with { Speed = WalkSpeed, Cargo = Cargo.Food }, 0.5f),
    ]);

    /// <summary>World speed (m/s) at which the walk clip plays at 1x: the worker's speed in the content.</summary>
    private const float WalkSpeed = 2.2f;
    private static readonly string[] Tools = ["tool_hammer", "tool_axe", "tool_pick", "tool_hoe"];

    // Gear only: the first clip starts with the first Animate, without a cross-fade from rest.
    private WorkerModel(int owner, int seed) : base("worker", owner, seed) => Equip(ModelState.Default);

    public override void Animate(in ModelState s)
    {
        float speed = s.Moving ? Mathf.Clamp(s.Speed / WalkSpeed, 0.5f, 1.6f) : 1f;
        Play(Equip(s), s.Dt, speed);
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
        string tool = clip switch { "chop" => "tool_axe", "mine" => "tool_pick", "farm" => "tool_hoe", _ => "tool_hammer" };
        foreach (var t in Tools) Show(t, t == tool);
        Show("cargo_wood", s.Cargo == Cargo.Wood);
        Show("cargo_food", s.Cargo == Cargo.Food);
        Show("cargo_ore", s.Cargo == Cargo.Ore);
        return clip;
    }
}
