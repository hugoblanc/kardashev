using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Any skinned character "&lt;role&gt;_&lt;nation&gt;" (art/models/&lt;role&gt;_&lt;nation&gt;.py on art/lib/humanoid.py), found by
/// <see cref="RigCatalog"/> without a line of code per character. The clip follows the unit's state through the standard
/// clip names of art/lib/anim.py (idle, walk, run, carry, chop, mine, farm, build, aim, fire, reload, heal, death_once...):
/// a character plays the first of them its file has, so every role shares this one class.
/// Parts named "tool_&lt;name&gt;__&lt;clip&gt;[__&lt;clip&gt;]" show only during those clips, "cargo_wood|food|ore" with the load.
/// Off screen the clock only accumulates, and far away it advances every second or third frame (<see cref="RigLod"/>).
/// </summary>
public sealed class RigModel : GlbModel
{
    /// <summary>
    /// World speeds (m/s) at which the run and walk clips play at 1x without sliding: their stride, printed by art/build.sh
    /// (0.840 and 0.315 per second), times <see cref="EntityVisual.UnitScale"/>. Every character shares the skeleton and these clips.
    /// </summary>
    public const float RunStride = 0.840f * EntityVisual.UnitScale, WalkStride = 0.315f * EntityVisual.UnitScale;
    /// <summary>Below this ground speed (m/s) a character walks: pushed in a crowd, sliding into its slot of a formation.</summary>
    public const float WalkBelow = 1.25f;
    /// <summary>Seconds after a shot (or a heal) during which the character keeps firing rather than just aiming (at most the fire clip).</summary>
    public const float FireWindow = 1.4f;

    private static readonly Dictionary<string, (string Part, string[] Clips)[]> ToolsOf = new();
    private readonly HashSet<string> _clips = new();
    private readonly (string Part, string[] Clips)[] _tools;
    private readonly string _idle;
    private string _clip = "", _shown = "";
    private Cargo _shownCargo = (Cargo)255;
    private bool _dead, _posed;
    private float _turn, _pending, _reloadLength, _fireWindow = FireWindow;

    public RigModel(string key, int owner, int seed) : base(key, owner, seed)
    {
        if (Player != null)
            foreach (var name in Player.GetAnimationList()) _clips.Add(name.ToString());
        if (!ToolsOf.TryGetValue(key, out _tools!))
            ToolsOf[key] = _tools = Scene.FindChildren("tool_*", "", true, false).Select(n => n.Name.ToString())
                .Select(n => (n, n.Split("__").Skip(1).ToArray())).ToArray();
        if (Player != null && !Has("idle")) GD.PushError($"{key} : pas de clip idle (docs/design/personnages-kit.md)");
        _idle = "idle";
        if (Has("reload")) _reloadLength = (float)Player!.GetAnimation("reload").Length;
        if (Has("fire")) _fireWindow = Mathf.Min(FireWindow, (float)Player!.GetAnimation("fire").Length);
        ShowFor(_idle, Cargo.None);
        // A portrait renders the model once, without Animate: it stands in its rest pose, not in a T.
        Root.TreeEntered += () => { if (!_posed && Player != null) Play(_idle, 0f); };
    }

    /// <summary>The clips of the character's file, for the selftest and the gallery.</summary>
    public IReadOnlyCollection<string> Clips => _clips;

    /// <summary>The clip shown now ("" before the first frame).</summary>
    public string Clip => _clip;

    public bool Has(string clip) => _clips.Contains(clip);

    public override void Animate(in ModelState s)
    {
        if (_dead) return;
        _posed = true;
        var (clip, at) = Pick(s);
        ShowFor(clip, s.Cargo);
        TurnTowardTarget(s);
        float dt = s.Dt;
        if (clip != _clip) _pending = 0f;
        else if (!RigLod.Due(Root, Seed, ref _pending, ref dt)) return;
        // A clip posed by the state (a shot's recoil, a reload) runs on its own clock and is set back only when it
        // drifts (a new shot): the blend from the previous clip keeps advancing instead of freezing at its start.
        bool resync = at >= 0f && (clip != _clip || Player == null || Mathf.Abs((float)Player.CurrentAnimationPosition - at) > 0.12f + dt);
        _clip = clip;
        Play(clip, resync ? 0f : dt, SpeedOf(clip, s));
        if (resync && Player != null) Player.Seek(Mathf.Min(at, (float)Player.CurrentAnimationLength - 0.001f), true);
    }

    /// <summary>Plays the death clip from its start, then keeps it advancing: the remains call this every frame.</summary>
    public override bool Die(float dt)
    {
        if (!Has("death_once")) return false;
        if (!_dead)
        {
            _dead = true;
            foreach (var (part, _) in _tools) Show(part, false);
            Play("death_once", 0f, 1f, 0.1f);
        }
        if (Player != null && dt > 0f) Player.Advance(dt);
        return true;
    }

    /// <summary>
    /// The clip for this state, and the instant to pose it at when the state fixes it (a shot's recoil, a reload),
    /// -1 to let the clock run. Each wish falls back to the next clip the character has.
    /// </summary>
    private (string Clip, float At) Pick(in ModelState s)
    {
        if (s.Gesture is { } gesture && Has(gesture)) return (gesture, -1f);
        if (s.Moving)
        {
            if (s.Cargo != Cargo.None && Has("carry")) return ("carry", -1f);
            if (s.Speed < WalkBelow && Has("walk")) return ("walk", -1f);
            return (First("run", "walk"), -1f);
        }
        switch (s.Action)
        {
            case UnitAction.Gather:
                return (First(s.TargetKey switch { "ore" => "mine", "farm" => "farm", _ => "chop" }, "build"), -1f);
            case UnitAction.Build:
                return (First("build"), -1f);
            case UnitAction.Attack when Has("fire"):
                return s.SinceShot < _fireWindow ? ("fire", s.SinceShot) : (First("aim"), -1f);
            case UnitAction.Attack when Has("heal"):
                return (s.SinceShot < FireWindow ? "heal" : _idle, -1f);
            case UnitAction.Attack:
                return (First("build"), -1f);
        }
        // The reload plays once the fight is over (the unit no longer attacks), right after the last shot.
        if (_reloadLength > 0f && s.SinceShot >= _fireWindow && s.SinceShot < _fireWindow + _reloadLength)
            return ("reload", s.SinceShot - _fireWindow);
        return (_idle, -1f);
    }

    private string First(params string[] wishes) => wishes.FirstOrDefault(Has) ?? _idle;

    private static float SpeedOf(string clip, in ModelState s) => clip switch
    {
        "run" or "carry" => Mathf.Clamp(s.Speed / RunStride, 0.6f, 2.2f),
        "walk" => Mathf.Clamp(s.Speed / WalkStride, 0.5f, 2.6f),
        _ => 1f,
    };

    /// <summary>Shows the tools of the clip and what the character carries.</summary>
    private void ShowFor(string clip, Cargo cargo)
    {
        if (clip == _shown && cargo == _shownCargo) return;
        _shown = clip;
        _shownCargo = cargo;
        foreach (var (part, clips) in _tools) Show(part, System.Array.IndexOf(clips, clip) >= 0);
        Show("cargo_wood", cargo == Cargo.Wood);
        Show("cargo_food", cargo == Cargo.Food);
        Show("cargo_ore", cargo == Cargo.Ore);
    }

    /// <summary>A character at work or in a fight squares up to its target; on the move, it faces where it goes.</summary>
    private void TurnTowardTarget(in ModelState s)
    {
        float goal = s.Aiming && !s.Moving ? s.AimYaw : 0f;
        _turn = s.Dt > 0f ? Mathf.LerpAngle(_turn, goal, 1f - Mathf.Exp(-s.Dt * 12f)) : _turn;
        Scene.Rotation = new Vector3(0, _turn, 0);
    }
}
