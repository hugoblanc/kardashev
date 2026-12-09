using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// A model exported by Blender (art/models/&lt;key&gt;.py, then art/build.sh) to game/assets/models/&lt;key&gt;.glb.
/// The file is read once at runtime, without the editor import step, then duplicated per entity.
/// Surfaces whose material is named "team" or "team_glow" take the owner's colour.
/// The glTF animations (one per Blender action) are driven by <see cref="Model.Animate"/> through
/// <see cref="Play"/>, with a manual clock: the gallery steps it frame by frame and gets reproducible poses.
/// </summary>
public abstract class GlbModel : Model
{
    private static readonly Dictionary<string, Node3D> Templates = new();
    private static readonly SortedSet<string> UnreadableKeys = new();

    /// <summary>Keys whose .glb could not be read this session (each drawn as a small box instead): the selftest wants none.</summary>
    public static IReadOnlyCollection<string> Unreadable => UnreadableKeys;

    /// <summary>The scene generated from the glTF file, child of <see cref="Model.Root"/>.</summary>
    protected Node3D Scene { get; }
    protected AnimationPlayer? Player { get; }
    private readonly Dictionary<string, Node3D?> _parts = new();
    private string _clip = "";
    private UpgradeMarks _upgrades = (UpgradeMarks)0xff;
    private static readonly string[] UpgradeParts = ["upg_neutral", "upg_virtuous", "upg_predatory"];

    protected GlbModel(string key, int owner, int seed) : base(key, owner, seed)
    {
        Scene = (Node3D)Template(key).Duplicate();
        Root.AddChild(Scene);
        Paint(Scene, owner);
        Player = Scene.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        if (Player != null) Player.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
        ShowUpgrades(ModelState.Default);  // icons and fresh models: no upgrade until the state says so
    }

    /// <summary>Frees the cached templates (they live outside the scene tree): call when the game quits.</summary>
    public static void ReleaseTemplates()
    {
        foreach (var t in Templates.Values) t.Free();
        Templates.Clear();
    }

    /// <summary>Cross-fades to a clip (no-op when it already plays), then advances the animation clock.</summary>
    protected void Play(string clip, float dt, float speed = 1f, float blend = 0.15f)
    {
        if (Player == null) return;
        if (clip != _clip && Player.HasAnimation(clip))
        {
            bool first = _clip == "";
            Player.Play(clip, first ? 0f : blend);
            if (first) Player.Advance(Seed % 97 / 97f * (float)Player.CurrentAnimationLength);
            _clip = clip;
        }
        Player.SpeedScale = speed;
        if (dt > 0f) Player.Advance(dt);
        else Player.Seek(Player.CurrentAnimationPosition, true);  // a zero step does not re-evaluate the pose
    }

    /// <summary>Shows or hides a named part of the Blender model (a group: tool, cargo, rotor...).</summary>
    protected void Show(string part, bool visible)
    {
        if (!_parts.TryGetValue(part, out var node)) _parts[part] = node = Scene.FindChild(part, true, false) as Node3D;
        if (node != null) node.Visible = visible;
    }

    /// <summary>
    /// Shows the Blender groups "upg_neutral", "upg_virtuous" and "upg_predatory" for the upgrades the owner bought:
    /// one visual hint per path, shared by every building of the type. Hidden while under construction.
    /// Returns the marks shown, for models that also swap a part (a basin replacing a field).
    /// </summary>
    protected UpgradeMarks ShowUpgrades(in ModelState s)
    {
        var marks = s.Complete ? s.Upgrades : UpgradeMarks.None;
        if (marks == _upgrades) return marks;
        _upgrades = marks;
        for (int i = 0; i < UpgradeParts.Length; i++) Show(UpgradeParts[i], ((int)marks & 1 << i) != 0);
        return marks;
    }

    /// <summary>The neutral upgrade with each exclusive path: the two ways a fully upgraded building can look.</summary>
    protected static ModelPose[] UpgradePoses(float period) =>
    [
        new("Neutre + vertueuse", ModelState.Default with { Upgrades = UpgradeMarks.Neutral | UpgradeMarks.Virtuous }, period),
        new("Neutre + prédatrice", ModelState.Default with { Upgrades = UpgradeMarks.Neutral | UpgradeMarks.Predatory }, period),
    ];

    /// <summary>A named part, for procedural animation (a fan, a wheel). Null if the model has none.</summary>
    protected Node3D? Part(string name)
    {
        if (!_parts.TryGetValue(name, out var node)) _parts[name] = node = Scene.FindChild(name, true, false) as Node3D;
        return node;
    }

    // Every clip loops, except those whose Blender action name ends with "_once".
    private static Node3D Template(string key)
    {
        if (Templates.TryGetValue(key, out var t)) return t;
        var path = $"res://assets/models/{key}.glb";
        var doc = new GltfDocument();
        var state = new GltfState();
        var err = doc.AppendFromFile(path, state);
        t = err == Error.Ok ? doc.GenerateScene(state) as Node3D : null;
        if (t == null)
        {
            GD.PushError($"Modèle {path} illisible ({err}) : lancer art/build.sh");
            UnreadableKeys.Add(key);
            // A box in the owner's colour (Paint recolours the "team" material), so the entity stays visible.
            t = new Node3D();
            t.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.5f, 0.5f), Material = new StandardMaterial3D { ResourceName = "team" } },
                Position = new Vector3(0, 0.25f, 0),
            });
        }
        foreach (var n in t.FindChildren("*", "AnimationPlayer", true, false))
            foreach (var lib in ((AnimationPlayer)n).GetAnimationLibraryList())
                foreach (var name in ((AnimationPlayer)n).GetAnimationLibrary(lib).GetAnimationList())
                    ((AnimationPlayer)n).GetAnimationLibrary(lib).GetAnimation(name).LoopMode = name.ToString().EndsWith("_once") ? Animation.LoopModeEnum.None : Animation.LoopModeEnum.Linear;
        Templates[key] = t;
        return t;
    }

    private static void Paint(Node node, int owner)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                var name = mesh.SurfaceGetMaterial(i)?.ResourceName;
                if (name == "team") mi.SetSurfaceOverrideMaterial(i, ModelKit.Team(owner));
                else if (name == "team_glow") mi.SetSurfaceOverrideMaterial(i, ModelKit.TeamGlow(owner));
            }
        foreach (var c in node.GetChildren()) Paint(c, owner);
    }
}
