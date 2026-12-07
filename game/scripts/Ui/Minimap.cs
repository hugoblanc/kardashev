using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>Whole-map view: terrain, fog, entities in team colours, camera footprint. Left click or drag moves the camera.</summary>
public sealed partial class Minimap : Control
{
    private Simulation _sim = null!;
    private WorldView _world = null!;
    private RtsCamera _camera = null!;
    private int _player;
    private ImageTexture _terrain = null!;
    private bool _dragging;

    public void Init(Simulation sim, WorldView world, RtsCamera camera, int player)
    {
        _sim = sim;
        _world = world;
        _camera = camera;
        _player = player;
        _terrain = ImageTexture.CreateFromImage(TerrainBuilder.MinimapImage(sim.Map));
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _Process(double delta) => QueueRedraw();

    private float MiniScale => Mathf.Min(Size.X / _sim.Map.Width, Size.Y / _sim.Map.Height);
    private Vector2 ToMini(float x, float z) => new(x * MiniScale, z * MiniScale);

    public override void _Draw()
    {
        if (_sim == null) return;
        var full = new Rect2(Vector2.Zero, new Vector2(_sim.Map.Width, _sim.Map.Height) * MiniScale);
        DrawTextureRect(_terrain, full, false);
        DrawFogShade();

        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || !_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible) continue;
            var p = ToMini(v.Root.Position.X, v.Root.Position.Z);
            switch (e.Kind)
            {
                case EntityKind.ResourceNode:
                    var c = _sim.NodeDef(e).Kind == Sim.Content.NodeKind.Forest ? new Color(0.12f, 0.3f, 0.14f) : new Color(0.95f, 0.65f, 0.25f);
                    DrawRect(new Rect2(p - Vector2.One * MiniScale * 0.5f, Vector2.One * MiniScale), c);
                    break;
                case EntityKind.Building:
                    float s = _sim.BuildingDef(e).Size * MiniScale;
                    var r = new Rect2(p - Vector2.One * s / 2, Vector2.One * s);
                    DrawRect(r.Grow(1), new Color(0, 0, 0, 0.8f));
                    DrawRect(r, Palette.TeamColor(e.Owner).Lightened(0.1f));
                    break;
                default:
                    float u = Mathf.Max(2.5f, MiniScale * 1.1f);
                    DrawRect(new Rect2(p - Vector2.One * u / 2, Vector2.One * u), Palette.TeamColor(e.Owner).Lightened(0.35f));
                    break;
            }
        }
        DrawCameraFootprint();
        DrawRect(full, new Color(UiTheme.Accent, 0.35f), false, 1f);
    }

    private void DrawFogShade()
    {
        // Coarse 2x2-tile cells: plenty for a 200 px minimap and cheap to draw every frame.
        const int step = 2;
        for (int y = 0; y < _sim.Map.Height; y += step)
            for (int x = 0; x < _sim.Map.Width; x += step)
            {
                float a = _world.Fog.IsVisible(x, y) ? 0f : _world.Fog.IsExplored(x, y) ? 0.45f : 0.92f;
                if (a <= 0f) continue;
                DrawRect(new Rect2(ToMini(x, y), Vector2.One * MiniScale * step), new Color(0.01f, 0.015f, 0.02f, a));
            }
    }

    private void DrawCameraFootprint()
    {
        var vp = GetViewport().GetVisibleRect().Size;
        var corners = new[] { new Vector2(0, 0), new Vector2(vp.X, 0), new Vector2(vp.X, vp.Y), new Vector2(0, vp.Y) };
        var pts = new Vector2[5];
        for (int i = 0; i < 4; i++)
        {
            var g = _camera.GroundPoint(corners[i]) ?? _camera.Focus;
            pts[i] = ToMini(Mathf.Clamp(g.X, 0, _sim.Map.Width), Mathf.Clamp(g.Z, 0, _sim.Map.Height));
        }
        pts[4] = pts[0];
        DrawPolyline(pts, Colors.White, 1.5f);
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                _dragging = mb.Pressed;
                if (mb.Pressed) MoveCamera(mb.Position);
            }
            AcceptEvent();
        }
        else if (ev is InputEventMouseMotion mm && _dragging)
        {
            MoveCamera(mm.Position);
            AcceptEvent();
        }
    }

    private void MoveCamera(Vector2 local)
    {
        var world = local / MiniScale;
        _camera.LookAtPoint(new Vector3(world.X, 0, world.Y));
    }
}
