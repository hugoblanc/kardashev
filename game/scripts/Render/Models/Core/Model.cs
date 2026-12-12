using System;
using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

public enum ModelKind { Unit, Building, Node }

/// <summary>What a unit is doing right now, at its target (walking is <see cref="ModelState.Speed"/>).</summary>
public enum UnitAction : byte { Idle, Gather, Build, Attack }

public enum Cargo : byte { None, Food, Wood, Ore }

/// <summary>Upgrades the owner bought for this building type (docs/design/rapport-ameliorations.md): one flag per path.</summary>
[Flags]
public enum UpgradeMarks : byte { None = 0, Neutral = 1, Virtuous = 2, Predatory = 4 }

/// <summary>
/// Everything a model may animate from, sampled each frame by <see cref="EntityVisual"/> (or by the gallery).
/// Models never read the simulation: this struct is the whole interface.
/// </summary>
public struct ModelState
{
    /// <summary>Display clock in seconds and the frame step. The gallery uses a fixed step, so poses are reproducible.</summary>
    public float Time, Dt;
    /// <summary>Ground speed in metres per second, 0 when standing still.</summary>
    public float Speed;
    public UnitAction Action;
    /// <summary>Content key of what the unit works on or shoots at ("forest", "ore", "farm", "hq"...), or null.</summary>
    public string? TargetKey;
    public Cargo Cargo;
    /// <summary>Seconds since the last shot (large when it never fired).</summary>
    public float SinceShot;
    /// <summary>True while a recent target is known; <see cref="AimYaw"/> is then its direction relative to the body, in radians.</summary>
    public bool Aiming;
    public float AimYaw;
    /// <summary>Building: construction progress 0..1 (1 = complete). Resource node: amount left 0..1.</summary>
    public float Progress;
    /// <summary>Building is training a unit or researching.</summary>
    public bool Producing;
    public bool OnStrike;
    public float Health;
    /// <summary>Building: the owner's upgrades for its type; models show a visual hint for each path.</summary>
    public UpgradeMarks Upgrades;
    /// <summary>Resource node: a unit works just behind it as seen from the camera, so the model should let it show.</summary>
    public bool Screening;
    /// <summary>A skinned character's clip asked by name (gallery, staged scenes: the genius talks or points), or null.</summary>
    public string? Gesture;
    /// <summary>
    /// A wall or gate: the sides of its tile where another wall or gate of its owner stands, as last seen (WallLinks bits:
    /// 1 east +X, 2 west -X, 4 south +Z, 8 north -Z).
    /// </summary>
    public int Links;
    /// <summary>A gate: 1 while open, 0 closed; the model swings its leaves toward it.</summary>
    public float Open;

    public static ModelState Default => new() { Progress = 1f, Health = 1f, SinceShot = 999f, Dt = 1f / 60f };
    public readonly bool Moving => Speed > 0f;
    public readonly bool Complete => Progress >= 1f;
}

/// <summary>A named state shown by the gallery, with the length of its animation cycle.</summary>
public sealed record ModelPose(string Label, ModelState State, float Period = 0.8f);

/// <summary>
/// One model per content key. <paramref name="Height"/> is the top of the model (health bars, icons),
/// <paramref name="Footprint"/> its size in tiles (gallery framing). <paramref name="Poses"/> overrides the gallery defaults.
/// </summary>
public sealed record ModelSpec(string Key, ModelKind Kind, float Height, int Footprint, Func<int, int, Model> Create, IReadOnlyList<ModelPose>? Poses = null)
{
    /// <summary>A vehicle: it smokes, then burns, when damaged (people do not).</summary>
    public bool Machine { get; init; }
}

/// <summary>
/// The contract every model implements: build the node tree in the constructor from the owner (team colour) and
/// a seed (variation), then animate it from a <see cref="ModelState"/>. Units face +X, buildings are centred on
/// their footprint, everything stands on y = 0. 1 world unit = 1 tile.
/// </summary>
public abstract class Model
{
    public Node3D Root { get; }
    public int Owner { get; }
    public int Seed { get; }

    protected Model(string key, int owner, int seed)
    {
        Root = new Node3D { Name = key };
        Owner = owner;
        Seed = seed;
    }

    private ModelDressing? _dressing;
    private bool? _dressable;

    public virtual void Animate(in ModelState s) { }

    /// <summary>
    /// Advances the model's own death animation by dt seconds (a skinned character falls with its skeleton).
    /// False when the model has none: the remains then topple it as a whole (WorldView.Deaths.cs).
    /// </summary>
    public virtual bool Die(float dt) => false;

    /// <summary>
    /// Animates the model, then the dressing every model shares (strike picket, damage smoke and fire).
    /// The match and the gallery call this; <see cref="Animate"/> is the model's own part.
    /// </summary>
    public void Update(in ModelState s)
    {
        Animate(s);
        if (_dressing == null && !(s.OnStrike || s.Health < ModelDressing.SmokeBelow)) return;
        _dressable ??= ModelDressing.Concerns(ModelRegistry.Find(Root.Name));
        if (_dressable != true) return;
        (_dressing ??= new ModelDressing(this)).Update(s);
    }
}
