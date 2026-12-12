using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// Model sheets for whoever draws the models (<c>--gallery &lt;key|all|lineup&gt; [--anim]</c>).
/// Each cell is its own small 3D world, lit like a match, over a ground marked with the 1-tile grid.
/// <list type="bullet">
/// <item>key: game view at the real camera distance and pixel scale, the same in silhouette, a 3/4 close-up
/// (blue and red side by side), then one cell per pose. With --anim, each pose at four instants of its cycle.</item>
/// <item>all: every registered model in 3/4 close-up with its triangle count.</item>
/// <item>reel: the skeletal characters' gestures one after the other, to film (<c>ModelGallery.Reel.cs</c>).</item>
/// <item>nations: each role's shared model and every nation's character at the game distance (<c>ModelGallery.Nations.cs</c>).</item>
/// <item>styles: each building's regional variants side by side, at the game distance and close up (<c>ModelGallery.Styles.cs</c>).</item>
/// <item>lineup: every model side by side from the game camera, to compare sizes; rows wrap and the camera backs
/// off only as far as needed to show them all.</item>
/// </list>
/// Models of the orbit and the solar system (<see cref="OrbitModels"/>, <see cref="StellarModels"/>) are shown over space under the space boards' light, as in a match.
/// With --screenshot the clock is fixed (1/60 s per frame), so two runs give the same picture.
/// </summary>
public sealed partial class ModelGallery : Control
{
    /// <summary>Game camera, as in <see cref="RtsCamera"/> at the start of a match.</summary>
    private const float GamePitch = RtsCamera.PitchDegrees, GameDistance = 24f, GameFov = 40f, GameWindowHeight = 900f;

    private readonly string _what;
    private readonly bool _anim;
    private readonly bool _fixedClock;
    private readonly List<Cell> _cells = new();
    private Godot.Environment? _spaceEnvironment;

    private sealed class Cell
    {
        public required SubViewport Viewport;
        public readonly List<(Model Model, ModelState State)> Models = new();
    }

    public ModelGallery(string what, bool anim, bool fixedClock)
    {
        _what = what;
        _anim = anim;
        _fixedClock = fixedClock;
    }

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.1f, 0.11f, 0.12f) };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var size = GetViewportRect().Size;
        if (_what == "all") BuildAll(size);
        else if (_what == "lineup") BuildLineup(size);
        else if (IsReel) BuildReel(size);
        else if (_what == "nations" || _what.StartsWith("nations:")) BuildNations(size);
        else if (_what == "styles" || _what.StartsWith("styles:")) BuildStyles(size);
        else if (_what.StartsWith("closeup:") && ModelRegistry.Find(_what["closeup:".Length..]) is { } close) BuildCloseups(close, size);
        else if (ModelRegistry.Find(_what) is { } spec) BuildSheet(spec, size);
        else Title($"Pas de modèle « {_what} ». Clés : {string.Join(", ", ModelRegistry.All.Select(s => s.Key))}, all, lineup", new Vector2(20, 20));
    }

    public override void _Process(double delta)
    {
        if (IsReel) { ProcessReel((float)delta); return; }
        // A capture shows each cell exactly at the instant written on it: the clock only runs in a live window.
        if (_fixedClock) return;
        float dt = (float)delta;
        foreach (var c in _cells)
            for (int i = 0; i < c.Models.Count; i++)
            {
                var (m, s) = c.Models[i];
                s.Dt = dt;
                s.Time += dt;
                m.Update(s);
                c.Models[i] = (m, s);
            }
    }

    // Sheets ---------------------------------------------------------------------------------------

    private void BuildSheet(ModelSpec spec, Vector2 size)
    {
        var poses = PosesOf(spec);
        bool space = IsSpace(spec.Key);
        float top = 34;
        Title($"{spec.Key}  -  {spec.Kind}  -  {Triangles(spec)} triangles  -  hauteur {spec.Height:0.00}  -  emprise {spec.Footprint}x{spec.Footprint}", new Vector2(12, 6));
        if (_anim)
        {
            int rows = Mathf.Min(poses.Count, 8);
            float h = (size.Y - top) / rows, w = size.X / 4;
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < 4; i++)
                {
                    var pose = poses[r];
                    var cell = NewCell(new Rect2(i * w, top + r * h, w, h), $"{pose.Label}  t = {i}/4", space: space);
                    AddPair(cell, spec, pose.State, pose.Period * i / 4f, single: true);
                    CloseUp(cell, spec, single: true);
                }
            return;
        }
        float topH = (size.Y - top) * 0.5f, cw = size.X / 3;
        var game = NewCell(new Rect2(0, top, cw, topH), "Vue de jeu, distance et taille réelles", space: space);
        AddPair(game, spec, ModelState.Default, 0f, single: false, gameYaw: true);
        GameCamera(game, spec, topH);
        var shadow = NewCell(new Rect2(cw, top, cw, topH), "Silhouette à la distance de jeu", silhouette: true);
        AddPair(shadow, spec, ModelState.Default, 0f, single: false, gameYaw: true);
        GameCamera(shadow, spec, topH);
        Silhouette(shadow.Viewport);
        var close = NewCell(new Rect2(2 * cw, top, cw, topH), "Gros plan 3/4, bleu et rouge", space: space);
        AddPair(close, spec, ModelState.Default, 0f, single: false);
        CloseUp(close, spec, single: false);

        int n = Mathf.Min(poses.Count, 8), cols = n <= 4 ? n : 4, rowsB = n <= 4 ? 1 : 2;
        float bw = size.X / cols, bh = (size.Y - top - topH) / rowsB;
        for (int i = 0; i < n; i++)
        {
            var cell = NewCell(new Rect2(i % cols * bw, top + topH + i / cols * bh, bw, bh), poses[i].Label, space: space);
            AddPair(cell, spec, poses[i].State, poses[i].Period * 0.3f, single: true);
            CloseUp(cell, spec, single: true);
        }
    }

    private void BuildAll(Vector2 size)
    {
        var specs = ModelRegistry.All;
        // Cells about as wide as they are high, whatever the number of models.
        int cols = Mathf.Max(6, Mathf.CeilToInt(Mathf.Sqrt(specs.Count * size.X / size.Y))), rows = (specs.Count + cols - 1) / cols;
        float w = size.X / cols, h = size.Y / rows;
        for (int i = 0; i < specs.Count; i++)
        {
            var spec = specs[i];
            var cell = NewCell(new Rect2(i % cols * w, i / cols * h, w, h), $"{spec.Key}  {Triangles(spec)} tri", space: IsSpace(spec.Key));
            AddPair(cell, spec, ModelState.Default, 0f, single: false);
            CloseUp(cell, spec, single: false);
        }
    }

    private void BuildLineup(Vector2 size)
    {
        var cell = NewCell(new Rect2(0, 0, size.X, size.Y), "");
        // Buildings in rows about 34 tiles wide, then units in rows of the same width (blue, red behind): every model
        // keeps its real size, and the camera of the game backs off only as far as needed to see them all.
        const float rowWidth = 34f, left = -17f, unitStep = 3.5f;
        float x = left, z = -7f, rowDepth = 0f;
        foreach (var spec in ModelRegistry.All.Where(s => s.Kind == ModelKind.Building))
        {
            if (x + spec.Footprint > left + rowWidth) { x = left; z += rowDepth + 1f; rowDepth = 0f; }
            Place(cell, spec, 0, new Vector3(x + Mathf.Floor(spec.Footprint / 2f), 0, z + Mathf.Floor(spec.Footprint / 2f)), 0f, ModelState.Default);
            x += spec.Footprint + 1;
            rowDepth = Mathf.Max(rowDepth, spec.Footprint);
        }
        z += rowDepth + 1.5f;
        float ux = left + 1.5f;
        foreach (var spec in ModelRegistry.All.Where(s => s.Kind != ModelKind.Building))
        {
            if (ux > left + rowWidth) { ux = left + 1.5f; z += 3.5f; }
            Place(cell, spec, 0, new Vector3(ux, 0, z), -0.6f, ModelState.Default);
            Place(cell, spec, 1, new Vector3(ux, 0, z + 1.5f), -0.6f, ModelState.Default);
            ux += unitStep;
        }
        // Seen from the game camera at distance d (pitch 55°, field 40°), the ground spans from 0.6 d beyond the point
        // aimed at to 0.35 d before it: aim so the last row sits at the bottom edge, and back off until the first fits.
        const float top = -11f, far = 0.596f, near = 0.354f;
        float bottom = z + 3f;
        float distance = Mathf.Max(GameDistance, (bottom - top) / (far + near) * 1.04f);
        float aim = bottom - near * distance;
        var cam = new Camera3D { Fov = GameFov, Current = true };
        cell.Viewport.AddChild(cam);
        float pitch = Mathf.DegToRad(GamePitch);
        cam.Position = new Vector3(0, Mathf.Sin(pitch) * distance, aim + Mathf.Cos(pitch) * distance);
        cam.RotationDegrees = new Vector3(-GamePitch, 0, 0);
        Title($"Toutes les tailles, caméra de jeu (distance {distance:0}), une case = un carreau", new Vector2(12, 6));
    }

    // Cells ----------------------------------------------------------------------------------------

    private static bool IsSpace(string key) => OrbitModels.Contains(key) || StellarModels.Contains(key);

    private Cell NewCell(Rect2 rect, string label, bool silhouette = false, bool space = false)
    {
        var container = new SubViewportContainer { Position = rect.Position + Vector2.One * 2, Size = rect.Size - Vector2.One * 4, Stretch = true };
        AddChild(container);
        var vp = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, Size = (Vector2I)container.Size };
        container.AddChild(vp);
        SceneLighting.AddTo(vp);
        if (space && !silhouette) vp.GetChildren().OfType<WorldEnvironment>().First().Environment = _spaceEnvironment ??= SpaceBoard.Environment();
        vp.AddChild(Ground(silhouette, space));
        var text = new Label { Text = label, Position = rect.Position + new Vector2(10, 6) };
        text.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.92f));
        text.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        text.AddThemeConstantOverride("shadow_offset_x", 1);
        text.AddThemeConstantOverride("shadow_offset_y", 1);
        text.AddThemeFontSizeOverride("font_size", 15);
        AddChild(text);
        var cell = new Cell { Viewport = vp };
        _cells.Add(cell);
        return cell;
    }

    /// <summary>Blue model, plus the red one beside it unless <paramref name="single"/>. Advanced to <paramref name="at"/> seconds.</summary>
    private void AddPair(Cell cell, ModelSpec spec, ModelState state, float at, bool single, bool gameYaw = false)
    {
        float gap = spec.Footprint * 0.5f + (spec.Kind == ModelKind.Building ? 0.5f : 0.35f);
        var right = gameYaw ? Vector3.Right : ScreenRight;
        float yaw = gameYaw && spec.Kind != ModelKind.Building ? -0.6f : 0f;
        if (single) Place(cell, spec, 0, Vector3.Zero, yaw, state, at);
        else
        {
            Place(cell, spec, 0, -right * gap, yaw, state, at);
            Place(cell, spec, 1, right * gap, yaw, state, at);
        }
    }

    private void Place(Cell cell, ModelSpec spec, int owner, Vector3 at, float yaw, ModelState state, float advance = 0f)
    {
        // Seed 0 for units and buildings, so no random animation offset; resource nodes vary with the seed.
        var model = spec.Kind == ModelKind.Node ? spec.Create(-1, 7 + owner) : spec.Create(owner, 0);
        if (spec.Kind == ModelKind.Unit) model.Root.Scale = Vector3.One * EntityVisual.UnitScale;
        // Align on the tile grid: units and odd footprints sit on a tile centre, even footprints on a tile corner.
        if (spec.Kind != ModelKind.Building || spec.Footprint % 2 == 1) at += new Vector3(0.5f, 0, 0.5f);
        var holder = new Node3D { Position = at, Rotation = new Vector3(0, yaw, 0) };
        holder.AddChild(model.Root);
        if (spec.Kind == ModelKind.Building && !state.Complete) holder.AddChild(ModelKit.Scaffold(spec.Footprint, Mathf.Min(spec.Height, 2.2f)));
        cell.Viewport.AddChild(holder);
        state.Dt = 1f / 60f;
        for (float t = 0; t < advance; t += state.Dt)
        {
            state.Time += state.Dt;
            model.Update(state);
        }
        model.Update(state with { Dt = 0f });
        cell.Models.Add((model, state));
    }

    /// <summary>Horizontal screen axis of the 3/4 close-up camera.</summary>
    private static readonly Vector3 ScreenRight = new Vector3(0.8f, 0, -1f).Normalized();
    private static readonly Vector3 CloseDir = new Vector3(1f, 0.6f, 0.8f).Normalized();

    /// <summary>Frames everything visible in the cell (bounding sphere of the meshes) from the 3/4 front.</summary>
    private static void CloseUp(Cell cell, ModelSpec spec, bool single)
    {
        Aabb? box = null;
        foreach (var (m, _) in cell.Models) box = Bounds(m.Root, box);
        var b = box ?? new Aabb(Vector3.Zero, Vector3.One);
        float radius = Mathf.Max(b.Size.Length() / 2f, spec.Kind == ModelKind.Unit ? 0.6f : 0.8f);
        var vp = cell.Viewport;
        float aspect = (float)vp.Size.X / vp.Size.Y;
        float halfV = Mathf.DegToRad(15f), halfH = Mathf.Atan(Mathf.Tan(halfV) * aspect);
        float distance = radius / Mathf.Sin(Mathf.Min(halfV, halfH)) * (single ? 0.95f : 0.9f);
        var cam = new Camera3D { Fov = 30f, Current = true, Near = 0.05f };
        vp.AddChild(cam);
        var focus = b.GetCenter();
        cam.LookAtFromPosition(focus + CloseDir * distance, focus, Vector3.Up);
    }

    private static Aabb? Bounds(Node node, Aabb? acc)
    {
        if (node is Node3D { Visible: false } || node.IsInGroup(StellarModels.NoFraming)) return acc;
        if (node is MeshInstance3D { Mesh: { } mesh } mi)
        {
            var world = mi.GlobalTransform * mesh.GetAabb();
            acc = acc is { } a ? a.Merge(world) : world;
        }
        foreach (var c in node.GetChildren()) acc = Bounds(c, acc);
        return acc;
    }

    /// <summary>The match camera, with a field of view narrowed so one tile covers as many pixels as in a 900-pixel-high game window.</summary>
    private static void GameCamera(Cell cell, ModelSpec spec, float cellHeight)
    {
        float fov = 2f * Mathf.RadToDeg(Mathf.Atan(Mathf.Tan(Mathf.DegToRad(GameFov / 2f)) * cellHeight / GameWindowHeight));
        var cam = new Camera3D { Fov = fov, Current = true };
        cell.Viewport.AddChild(cam);
        float pitch = Mathf.DegToRad(GamePitch);
        float lift = spec.Kind == ModelKind.Unit ? spec.Height * 0.5f : spec.Height * 0.35f;
        cam.Position = new Vector3(0, lift + Mathf.Sin(pitch) * GameDistance, Mathf.Cos(pitch) * GameDistance);
        cam.RotationDegrees = new Vector3(-GamePitch, 0, 0);
    }

    private static void Silhouette(Node node)
    {
        if (node is GeometryInstance3D g && node.Name != "Ground")
            g.MaterialOverride = Palette.Unshaded(new Color(0.05f, 0.05f, 0.06f), transparent: false);
        if (node is CpuParticles3D p) p.Visible = false;
        foreach (var c in node.GetChildren()) Silhouette(c);
    }

    /// <summary>
    /// The 1-tile grid on grass, plain white for silhouettes, or for space the near-black of the space boards with the
    /// same faint grid (a stronger line every ten tiles, as on the boards) and no shadow, as in a match.
    /// </summary>
    private static MeshInstance3D Ground(bool plain, bool space)
    {
        var shader = new Shader
        {
            Code = plain
                ? "shader_type spatial; render_mode unshaded; void fragment() { ALBEDO = vec3(0.86, 0.87, 0.85); }"
                : space
                ? """
                  shader_type spatial;
                  render_mode unshaded, cull_disabled, shadows_disabled;
                  varying vec3 world;
                  void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
                  void fragment() {
                      vec2 g = abs(fract(world.xz) - 0.5);
                      vec2 g10 = abs(fract(world.xz / 10.0) - 0.5);
                      float line = step(0.485, max(g.x, g.y)) * 0.35 + step(0.4985, max(g10.x, g10.y));
                      ALBEDO = mix(vec3(0.018, 0.024, 0.045), vec3(0.16, 0.24, 0.38), min(line, 1.0));
                  }
                  """
                : """
                  shader_type spatial;
                  render_mode cull_disabled;
                  varying vec3 world;
                  void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
                  void fragment() {
                      vec2 g = abs(fract(world.xz) - 0.5);
                      float line = step(0.485, max(g.x, g.y));
                      vec3 grass = vec3(0.30, 0.44, 0.21);
                      ALBEDO = mix(grass, grass * 0.72, line);
                      ROUGHNESS = 1.0;
                  }
                  """,
        };
        return new MeshInstance3D
        {
            Name = "Ground",
            Mesh = new PlaneMesh { Size = new Vector2(200, 200) },
            MaterialOverride = new ShaderMaterial { Shader = shader },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    // Helpers --------------------------------------------------------------------------------------

    private void Title(string text, Vector2 at)
    {
        var l = new Label { Text = text, Position = at };
        l.AddThemeFontSizeOverride("font_size", 17);
        l.AddThemeColorOverride("font_color", new Color(0.95f, 0.95f, 0.9f));
        AddChild(l);
    }

    private static IReadOnlyList<ModelPose> PosesOf(ModelSpec spec) => spec.Poses ?? spec.Kind switch
    {
        ModelKind.Unit =>
        [
            new("Repos", ModelState.Default),
            new("Marche", ModelState.Default with { Speed = 2f }),
            new("Tir", ModelState.Default with { Action = UnitAction.Attack, SinceShot = 0.05f, Aiming = true, AimYaw = 0.6f }),
        ],
        ModelKind.Building =>
        [
            new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
            new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
            new("Terminé", ModelState.Default),
            new("En production", ModelState.Default with { Producing = true }),
        ],
        _ => [new("Plein", ModelState.Default)],
    };

    private static int Triangles(ModelSpec spec)
    {
        var m = spec.Create(0, 1);
        int n = ModelKit.Triangles(m.Root);
        m.Root.Free();
        return n;
    }

}
