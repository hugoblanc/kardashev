using System.Collections.Generic;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// Render-side fog of war for the local player on one theatre (map): never seen (black), explored (dimmed),
/// visible (clear). The simulation knows nothing about it. Drawn as a full-screen pass that reads the depth
/// buffer, so terrain, buildings and trees are all darkened the same way. An entity of another theatre is never
/// seen through this fog, whatever the tile it stands on. On the Earth, the Constellations in orbit also show whole
/// sectors (Simulation.ConstellationSectors).
/// </summary>
public sealed partial class FogOfWar : Node3D
{
    private const byte Unexplored = 0, Explored = 1, VisibleState = 2;

    public bool Disabled { get; set; }
    public ImageTexture Texture { get; private set; } = null!;

    private Simulation _sim = null!;
    private int _player;
    private int _theatre;
    private byte[] _state = null!;
    private float[] _shown = null!;
    private Image _image = null!;
    private byte[]? _bytes;
    private int _lastTick = -1;
    private readonly HashSet<int> _seenBuildings = new();

    /// <summary>Ticks between two updates while the theatre is not shown: 2 Hz, enough to keep last-seen states right.</summary>
    public const int HiddenUpdateTicks = Simulation.TicksPerSecond / 2;

    private Kardashev.Sim.World.Map Map => _sim.Theatres[_theatre].Map;

    public void Init(Simulation sim, int player, int theatre)
    {
        _sim = sim;
        _player = player;
        _theatre = theatre;
        int w = Map.Width, h = Map.Height;
        _state = new byte[w * h];
        // Every map starts black, its scenery included, the orbit and the solar system like the Earth (decision 78): a
        // player arriving there sees only what its own ships and buildings see.
        _shown = new float[w * h];
        _image = Image.CreateEmpty(w, h, false, Image.Format.L8);
        Texture = ImageTexture.CreateFromImage(_image);
        Recompute();
        for (int i = 0; i < _shown.Length; i++) _shown[i] = Target(_state[i]);
        Upload();
        AddChild(BuildOverlay(w, h));
    }

    public bool IsVisible(int tileX, int tileY) =>
        Disabled || (Map.InBounds(tileX, tileY) && _state[tileY * Map.Width + tileX] == VisibleState);

    public bool IsExplored(int tileX, int tileY) =>
        Disabled || (Map.InBounds(tileX, tileY) && _state[tileY * Map.Width + tileX] != Unexplored);

    /// <summary>Whether the local player may see this entity right now (own, allied, or in sight).</summary>
    public bool CanSee(Entity e)
    {
        if (e.Theatre != _theatre) return false;
        if (Disabled || e.Owner == _player || (e.Owner >= 0 && !_sim.AreEnemies(_player, e.Owner))) return true;
        if (e.Kind == EntityKind.ResourceNode) return IsExplored(e.Position.TileX, e.Position.TileY);
        if (e.Kind == EntityKind.Building)
        {
            // Enemy buildings stay on the map once discovered, like a last-known position.
            if (IsVisible(e.Position.TileX, e.Position.TileY)) _seenBuildings.Add(e.Id);
            return _seenBuildings.Contains(e.Id);
        }
        // A camouflaged enemy (Simulation.Camouflage.cs) stays hidden on a visible tile: never show what the player does not see.
        return IsVisible(e.Position.TileX, e.Position.TileY) && !_sim.HiddenFrom(_player, e);
    }

    /// <summary>Test hook (selftest): the player has seen this enemy building once, as if a scout had passed by.</summary>
    public void Remember(Entity building) => _seenBuildings.Add(building.Id);

    /// <summary>Whether the local player sees this entity's live state right now, not just a memory of it.</summary>
    public bool InSight(Entity e) => e.Theatre == _theatre && (Disabled || e.Owner == _player || (e.Owner >= 0 && !_sim.AreEnemies(_player, e.Owner))
        || IsVisible(e.Position.TileX, e.Position.TileY) && !_sim.HiddenFrom(_player, e));

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        if (!IsVisibleInTree())
        {
            // Theatre not shown: the state only, at 2 Hz, so enemies seen meanwhile keep their last-seen state.
            if (_sim.Tick - _lastTick >= HiddenUpdateTicks) Recompute();
            return;
        }
        // Every second tick at most, but never skipped: at x2 a frame can keep landing on odd ticks.
        if (_sim.Tick - _lastTick >= 2) Recompute();
        float k = 1f - Mathf.Exp(-(float)delta * 8f);
        for (int i = 0; i < _shown.Length; i++) _shown[i] += (Target(_state[i]) - _shown[i]) * k;
        Upload();
    }

    /// <summary>The theatre is shown again: catch up at once, without fading from the state it had when it was hidden.</summary>
    public void Refresh()
    {
        Recompute();
        for (int i = 0; i < _shown.Length; i++) _shown[i] = Target(_state[i]);
        Upload();
    }

    private float Target(byte s) => Disabled ? 1f : s switch { VisibleState => 1f, Explored => 0.5f, _ => 0f };

    private void Recompute()
    {
        _lastTick = _sim.Tick;
        int w = Map.Width, h = Map.Height;
        for (int i = 0; i < _state.Length; i++) if (_state[i] == VisibleState) _state[i] = Explored;
        bool blockable = _sim.SightIsBlocked(_theatre);
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Theatre != _theatre || e.Owner < 0) continue;
            // The First Petal and the completed Grand Faisceau are wonders seen by all (lot 6c, lot 0): an enemy one shows itself,
            // not what guards it, so that the alert's "Clic ou Origine : y aller" leads somewhere.
            bool enemy = _sim.AreEnemies(_player, e.Owner);
            if (enemy && !_sim.IsPetal(e) && !(_sim.IsGreatBeam(e) && e.IsComplete)) continue;
            int sight = enemy ? _sim.BuildingDef(e).Size / 2 + 1 : _sim.SightTilesOf(e);
            // Ridges and sandstorms hide what a unit could not pick out (docs/design/rapport-biomes.md).
            bool blocked = !enemy && blockable;
            int cx = e.Position.TileX, cy = e.Position.TileY;
            int r2 = sight * sight + sight;
            for (int dy = -sight; dy <= sight; dy++)
                for (int dx = -sight; dx <= sight; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    if (blocked && _state[y * w + x] != VisibleState && !_sim.SeesTile(e, x, y)) continue;
                    _state[y * w + x] = VisibleState;
                }
        }
        if (_theatre == Simulation.Ground)
        {
            RevealConstellationSectors(w);
            RevealObjectives(w, h);
        }
    }

    /// <summary>Around the neutral objectives the player's team holds (M18): an Antenne relais shows far.</summary>
    private void RevealObjectives(int w, int h)
    {
        foreach (var (centre, sight) in _sim.ObjectiveSight(_player))
        {
            int cx = centre.TileX, cy = centre.TileY, r2 = sight * sight + sight;
            for (int dy = -sight; dy <= sight; dy++)
                for (int dx = -sight; dx <= sight; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (dx * dx + dy * dy <= r2 && x >= 0 && y >= 0 && x < w && y < h) _state[y * w + x] = VisibleState;
                }
        }
    }

    /// <summary>The sectors of the Earth that the Constellations of the player and its allies show from orbit.</summary>
    private void RevealConstellationSectors(int w)
    {
        foreach (var p in _sim.Players)
        {
            if (_sim.AreEnemies(_player, p.Index)) continue;
            foreach (var s in _sim.ConstellationSectors(p.Index))
                for (int y = s.Y; y < s.Y + s.Height; y++)
                    for (int x = s.X; x < s.X + s.Width; x++)
                        _state[y * w + x] = VisibleState;
        }
    }

    private void Upload()
    {
        _bytes ??= new byte[_shown.Length];
        for (int i = 0; i < _shown.Length; i++) _bytes[i] = (byte)Mathf.Clamp(_shown[i] * 255f + 0.5f, 0f, 255f);
        _image.SetData(Map.Width, Map.Height, false, Image.Format.L8, _bytes);
        Texture.Update(_image);
    }

    private ShaderMaterial? _overlay;

    /// <summary>Lets the scenery past the map edge show through, dimmed: it is never clearer than an explored tile's 3/4 way to visible.</summary>
    public void ShowSurroundings() => _overlay?.SetShaderParameter("outside_clear", 0.72f);

    /// <summary>
    /// The colour of the unseen: pure black in space (the orbit, the system and the galaxy, adopted after lot 5a of
    /// plan-technique-age4.md), where the slate of the Earth read as a grey veil over the dark board; a very dark slate on the Earth.
    /// </summary>
    public static Color FogColour(Kardashev.Sim.Content.TheatreGenerator generator) =>
        generator == Kardashev.Sim.Content.TheatreGenerator.Ground ? new Color(0.012f, 0.018f, 0.028f) : new Color(0, 0, 0);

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
// Below 0 (space maps), past the map edge is black. At or above 0 (the Earth and its MapSurroundings), the scenery out there
// takes the darkest fog of the nearest stretch of edge, widening with the distance, and never clears beyond this value.
uniform float outside_clear = -1.0;

uniform vec3 fog_colour;
void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}
void fragment() {
    float depth = textureLod(depth_texture, SCREEN_UV, 0.0).r;
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
    vec4 world = INV_VIEW_MATRIX * INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    vec3 p = world.xyz / world.w;
    if (depth <= 0.0) {
        // Nothing opaque here (reverse Z: the far plane is 0), as over the see-through plate of a space board:
        // the fog lies on the ground plane, where the view ray meets y = 0.
        vec3 eye = INV_VIEW_MATRIX[3].xyz;
        vec3 dir = p - eye;
        p = dir.y < 0.0 ? eye + dir * (-eye.y / dir.y) : vec3(-1.0);
    }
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
    } else if (outside_clear >= 0.0) {
        vec2 edge = clamp(p.xz, vec2(0.5), map_size - 0.5);
        float spread = 2.0 + 0.6 * length(p.xz - edge);
        vec2 along = abs(p.x - edge.x) > abs(p.z - edge.y) ? vec2(0.0, 1.0) : vec2(1.0, 0.0);
        // The darkest of the samples: the scenery never shows past a stretch of edge not yet explored.
        float seen = 1.0;
        for (int i = -2; i <= 2; i++)
            seen = min(seen, texture(fog_tex, clamp(edge + along * spread * float(i) * 0.5, vec2(0.5), map_size - 0.5) / map_size).r);
        v = min(seen, outside_clear);
    }
    // 0 = never seen, 0.5 = explored, 1 = visible.
    float a = v < 0.5 ? mix(1.0, 0.5, v * 2.0) : mix(0.5, 0.0, (v - 0.5) * 2.0);
    ALBEDO = fog_colour;
    ALPHA = a;
}",
        };
        var mat = _overlay = new ShaderMaterial { Shader = shader, RenderPriority = 100 };
        mat.SetShaderParameter("fog_tex", Texture);
        mat.SetShaderParameter("map_size", new Vector2(w, h));
        mat.SetShaderParameter("fog_colour", FogColour(_sim.Theatres[_theatre].Def.Generator));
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
