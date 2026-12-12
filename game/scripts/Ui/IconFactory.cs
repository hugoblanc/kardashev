using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Ui;

/// <summary>
/// Portraits for the HUD, rendered once from the real 3D models in small off-screen viewports,
/// so an icon always matches what the player sees on the map.
/// </summary>
public sealed partial class IconFactory : Node
{
    private readonly Dictionary<(string, int), Texture2D> _icons = new();

    /// <summary>A unit as this nation draws it, outside any match (the choice-of-nation screen): its own model, else its family's.</summary>
    public Texture2D GetForNation(string key, string nation, int owner = 0) =>
        Render(key + "@" + nation, owner, () => ModelRegistry.Create(ModelFactory.ModelKey(key, nation), ModelKind.Unit, owner, 0).Root, key);

    /// <summary>Whether a unit of this nation has a model to show (its own or its family's), not a placeholder box.</summary>
    public static bool HasModel(string key, string nation) => ModelRegistry.Find(ModelFactory.ModelKey(key, nation)) != null;

    public Texture2D Get(string key, int owner)
    {
        bool unit = ModelRegistry.Find(ModelFactory.ModelKey(key))?.Kind == ModelKind.Unit;
        bool node = ModelRegistry.Find(ModelFactory.ModelKey(key))?.Kind == ModelKind.Node;
        return Render(key, owner, () => unit ? ModelFactory.Unit(key, owner) : node ? ModelFactory.Node(key, 3) : ModelFactory.Building(key, owner), key);
    }

    private Texture2D Render(string cacheKey, int owner, System.Func<Node3D> create, string key)
    {
        if (_icons.TryGetValue((cacheKey, owner), out var tex)) return tex;
        var vp = new SubViewport
        {
            Size = new Vector2I(160, 160),
            TransparentBg = true,
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            Msaa3D = Viewport.Msaa.Msaa4X,
        };
        AddChild(vp);
        bool unit = ModelRegistry.Find(ModelFactory.ModelKey(key))?.Kind == ModelKind.Unit;
        bool node = ModelRegistry.Find(ModelFactory.ModelKey(key))?.Kind == ModelKind.Node;
        Node3D model = create();
        foreach (var n in model.FindChildren("Smoke*", "CPUParticles3D", true, false)) ((Node3D)n).Visible = false;
        if (key == "drone") model.Position = new Vector3(0, -1.2f, 0);
        vp.AddChild(model);

        float h = ModelFactory.HeightOf(key) - (key == "drone" ? 1.2f : 0f);
        float size = unit ? 1.1f : node ? 1.2f : SizeOf(key);
        float extent = Mathf.Max(size * 0.95f, h * 1.15f);
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = extent * 1.25f, Near = 0.05f, Far = 100f };
        vp.AddChild(cam);
        var focus = new Vector3(0, h * 0.42f, 0);
        cam.Position = focus + new Vector3(1f, 0.85f, 1.25f).Normalized() * 20f;
        cam.LookAtFromPosition(cam.Position, focus, Vector3.Up);

        // A nation's unit drawn with its family's model gets a golden light, so that its button differs from the family's.
        bool standIn = unit && ModelFactory.StandInScale(key) > 1f;
        var sun = new DirectionalLight3D
        {
            LightEnergy = standIn ? 1.5f : 1.25f, RotationDegrees = new Vector3(-50, 35, 0),
            LightColor = standIn ? new Color(1f, 0.78f, 0.42f) : Colors.White,
        };
        vp.AddChild(sun);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.75f, 0.8f, 0.9f),
            AmbientLightEnergy = 0.75f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        vp.AddChild(new WorldEnvironment { Environment = env });
        tex = vp.GetTexture();
        _icons[(cacheKey, owner)] = tex;
        return tex;
    }

    private static float SizeOf(string key) => key switch
    {
        Kardashev.Sim.Content.GameContent.OrbitalDockKey => 5f,
        "hq" or "factory" or "spaceport" => 4f,
        "housing" or "mine" => 2f,
        _ => 3f,
    };
}
