using System.Collections.Generic;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// Render-side fog of war for the local player: never seen (black), explored (dimmed), visible (clear).
/// The simulation knows nothing about it. Drawn as a full-screen pass that reads the depth buffer,
/// so terrain, buildings and trees are all darkened the same way.
/// </summary>
public sealed partial class FogOfWar : Node3D
{
    private const byte Unexplored = 0, Explored = 1, VisibleState = 2;

    public bool Disabled { get; set; }
    public ImageTexture Texture { get; private set; } = null!;

    private Simulation _sim = null!;
    private int _player;
    private byte[] _state = null!;
    private float[] _shown = null!;
    private Image _image = null!;
    private byte[]? _bytes;
    private int _lastTick = -1;
    private readonly HashSet<int> _seenBuildings = new();

    public void Init(Simulation sim, int player)
    {
        _sim = sim;
        _player = player;
        int w = sim.Theatres[Simulation.Ground].Map.Width, h = sim.Theatres[Simulation.Ground].Map.Height;
        _state = new byte[w * h];
        _shown = new float[w * h];
        _image = Image.CreateEmpty(w, h, false, Image.Format.L8);
        Texture = ImageTexture.CreateFromImage(_image);
        Recompute();
        for (int i = 0; i < _shown.Length; i++) _shown[i] = Target(_state[i]);
        Upload();
        AddChild(BuildOverlay(w, h));
    }

    public bool IsVisible(int tileX, int tileY) =>
        Disabled || (_sim.Theatres[Simulation.Ground].Map.InBounds(tileX, tileY) && _state[tileY * _sim.Theatres[Simulation.Ground].Map.Width + tileX] == VisibleState);

    public bool IsExplored(int tileX, int tileY) =>
        Disabled || (_sim.Theatres[Simulation.Ground].Map.InBounds(tileX, tileY) && _state[tileY * _sim.Theatres[Simulation.Ground].Map.Width + tileX] != Unexplored);

    /// <summary>Whether the local player may see this entity right now (own, allied, or in sight).</summary>
    public bool CanSee(Entity e)
    {
        if (Disabled || e.Owner == _player || (e.Owner >= 0 && !_sim.AreEnemies(_player, e.Owner))) return true;
        if (e.Kind == EntityKind.ResourceNode) return IsExplored(e.Position.TileX, e.Position.TileY);
        if (e.Kind == EntityKind.Building)
        {
            // Enemy buildings stay on the map once discovered, like a last-known position.
            if (IsVisible(e.Position.TileX, e.Position.TileY)) _seenBuildings.Add(e.Id);
            return _seenBuildings.Contains(e.Id);
        }
        return IsVisible(e.Position.TileX, e.Position.TileY);
    }

    /// <summary>Test hook (selftest): the player has seen this enemy building once, as if a scout had passed by.</summary>
    public void Remember(Entity building) => _seenBuildings.Add(building.Id);

    /// <summary>Whether the local player sees this entity's live state right now, not just a memory of it.</summary>
    public bool InSight(Entity e) =>
        Disabled || e.Owner == _player || (e.Owner >= 0 && !_sim.AreEnemies(_player, e.Owner)) || IsVisible(e.Position.TileX, e.Position.TileY);

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        // Every second tick at most, but never skipped: at x2 a frame can keep landing on odd ticks.
        if (_sim.Tick - _lastTick >= 2) Recompute();
        float k = 1f - Mathf.Exp(-(float)delta * 8f);
        for (int i = 0; i < _shown.Length; i++) _shown[i] += (Target(_state[i]) - _shown[i]) * k;
        Upload();
    }

    private float Target(byte s) => Disabled ? 1f : s switch { VisibleState => 1f, Explored => 0.5f, _ => 0f };

    private void Recompute()
    {
        _lastTick = _sim.Tick;
        int w = _sim.Theatres[Simulation.Ground].Map.Width;
        for (int i = 0; i < _state.Length; i++) if (_state[i] == VisibleState) _state[i] = Explored;
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner < 0 || _sim.AreEnemies(_player, e.Owner)) continue;
            int sight = e.Kind == EntityKind.Unit ? _sim.UnitDef(e).SightTiles : _sim.BuildingDef(e).SightTiles + _sim.BuildingDef(e).Size / 2;
            int cx = e.Position.TileX, cy = e.Position.TileY;
            int r2 = sight * sight + sight;
            for (int dy = -sight; dy <= sight; dy++)
                for (int dx = -sight; dx <= sight; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= w || y >= _sim.Theatres[Simulation.Ground].Map.Height) continue;
                    _state[y * w + x] = VisibleState;
                }
        }
    }

    private void Upload()
    {
        _bytes ??= new byte[_shown.Length];
        for (int i = 0; i < _shown.Length; i++) _bytes[i] = (byte)Mathf.Clamp(_shown[i] * 255f + 0.5f, 0f, 255f);
        _image.SetData(_sim.Theatres[Simulation.Ground].Map.Width, _sim.Theatres[Simulation.Ground].Map.Height, false, Image.Format.L8, _bytes);
        Texture.Update(_image);
    }

    private MeshInstance3D BuildOverlay(int w, int h)
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode unshaded, fog_disabled, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler2D depth_texture : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D fog_tex : filter_linear, repeat_disable;
uniform vec2 map_size;
void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}
void fragment() {
    float depth = textureLod(depth_texture, SCREEN_UV, 0.0).r;
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
    vec4 world = INV_VIEW_MATRIX * INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    vec3 p = world.xyz / world.w;
    vec2 uv = p.xz / map_size;
    float v = 0.0;
    if (uv.x >= 0.0 && uv.y >= 0.0 && uv.x <= 1.0 && uv.y <= 1.0) {
        // 3x3 blur on top of bilinear filtering: round, soft edges instead of tile steps.
        vec2 texel = 1.0 / map_size;
        float sum = 0.0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                sum += texture(fog_tex, uv + vec2(float(dx), float(dy)) * texel * 0.9).r;
        v = sum / 9.0;
    }
    // 0 = never seen, 0.5 = explored, 1 = visible.
    float a = v < 0.5 ? mix(1.0, 0.5, v * 2.0) : mix(0.5, 0.0, (v - 0.5) * 2.0);
    ALBEDO = vec3(0.012, 0.018, 0.028);
    ALPHA = a;
}",
        };
        var mat = new ShaderMaterial { Shader = shader, RenderPriority = 100 };
        mat.SetShaderParameter("fog_tex", Texture);
        mat.SetShaderParameter("map_size", new Vector2(w, h));
        var quad = new MeshInstance3D
        {
            Name = "FogOverlay",
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            MaterialOverride = mat,
            ExtraCullMargin = 16384f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        return quad;
    }
}
