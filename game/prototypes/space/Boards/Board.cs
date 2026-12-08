using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>A resource of a board: where it is, what it gives, how much is left.</summary>
public sealed class Field
{
    public required Vector3 Position { get; init; }
    public required string Resource { get; init; }
}

/// <summary>A way to another board: descend into a planet, or climb back to the wider map.</summary>
public sealed record Portal(Vector3 Position, int Target, string Label);

/// <summary>
/// One map of the game, as Hugo framed it on 2026-12-07: every age is an RTS board seen from above with the game's
/// own <see cref="RtsCamera"/> and the same actions as age 1 (box selection, harvest, build, fight); only the scale,
/// the resources and the units change. Boards keep running when they are not shown: the earlier maps stay playable.
/// </summary>
public abstract partial class Board : Node3D
{
    public abstract int Age { get; }
    public abstract string MapName { get; }
    public abstract Vector2 Size { get; }
    public virtual float MinZoom => 14f;
    public virtual float MaxZoom => 120f;
    /// <summary>Warship speed in board units per second; harvesters and cargos go at 70 %.</summary>
    public virtual float ShipSpeed => 10f;
    /// <summary>Resources shown in the top bar, as (name, colour); the amounts are counted from the harvests.</summary>
    public abstract (string Name, Color Colour)[] Resources { get; }
    public Dictionary<string, float> Stock { get; } = new();
    public List<Craft> Crafts { get; } = new();
    public List<Field> Fields { get; } = new();
    public List<Portal> Portals { get; } = new();
    /// <summary>Bases and big bodies, for the minimap: position, colour, radius in board units.</summary>
    public List<(Vector3 Position, Color Colour, float Radius)> Landmarks { get; } = new();
    public RtsCamera Cam { get; private set; } = null!;
    /// <summary>Seconds since the last shot fired on this board: drives the "combat" alert on the map tabs.</summary>
    public float SinceCombat { get; private set; } = 99f;

    private readonly List<(Node3D Node, float Life, float Total, bool Grow)> _effects = new();
    private int _seed;

    protected abstract void Build();

    /// <summary>False for the age-1 ground map, which keeps the game's own sky, light and terrain.</summary>
    protected virtual bool InSpace => true;

    public override void _Ready()
    {
        if (InSpace)
        {
            AddChild(SpaceKit.SpaceEnvironment(0.16f));
            AddChild(BoardPlane());
        }
        Cam = new RtsCamera { Name = "Camera", MapSize = Size, MinDistance = MinZoom, MaxDistance = MaxZoom, HudCompensation = 0.05f };
        AddChild(Cam);
        Cam.Camera.Far = 2000f;
        Cam.SetZoom(MaxZoom * 0.7f);
        Cam.LookAtPoint(new Vector3(Size.X / 2, 0, Size.Y / 2));
        foreach (var (name, _) in Resources) Stock.TryAdd(name, 0);
        Build();
    }

    /// <summary>The board itself: a dark plate with a faint 10-unit grid, so the map reads as a playing surface.</summary>
    private MeshInstance3D BoardPlane()
    {
        var shader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform vec2 size;
uniform vec3 tint;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
    vec2 p = wpos.xz;
    vec2 g = abs(fract(p / 10.0 - 0.5) - 0.5) * 10.0;
    float w = fwidth(p.x) * 1.2;
    float line = 1.0 - smoothstep(0.0, w, min(g.x, g.y));
    vec2 e = min(p, size - p);
    float inside = smoothstep(0.0, 3.0, min(e.x, e.y));
    float border = 1.0 - smoothstep(0.0, w * 2.0, abs(min(e.x, e.y)));
    ALBEDO = tint;
    ALPHA = inside * (0.05 + line * 0.10) + border * 0.5;
}",
        };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("size", Size);
        mat.SetShaderParameter("tint", new Color(0.45f, 0.65f, 0.95f));
        return new MeshInstance3D
        {
            Name = "Plate",
            Mesh = new PlaneMesh { Size = Size + new Vector2(2, 2) },
            Position = new Vector3(Size.X / 2, -0.02f, Size.Y / 2),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public Craft Spawn(int owner, CraftRole role, Vector3 at, float size = 1f)
    {
        var craft = new Craft(owner, role, size, _seed++)
        {
            Position = new Vector3(at.X, Craft.Hover, at.Z),
            Speed = role == CraftRole.Warship ? ShipSpeed : ShipSpeed * 0.7f,
        };
        Crafts.Add(craft);
        AddChild(craft);
        return craft;
    }

    /// <summary>A harvester bound to a field and a dock: it shuttles between them on its own, like an age-1 worker.</summary>
    public Craft SpawnHarvester(int owner, Field field, Vector3 dock, float phase, CraftRole role = CraftRole.Harvester, float size = 1f)
    {
        var c = Spawn(owner, role, dock.Lerp(field.Position, phase), size);
        c.Field = field.Position;
        c.Dock = dock;
        c.Loaded = phase > 0.5f;
        c.Target = c.Loaded ? dock : field.Position;
        c.Work = phase * 3f % 1.5f;
        return c;
    }

    /// <summary>Team-coloured territory: a soft filled disc on the board.</summary>
    protected void Territory(Vector3 centre, float radius, int owner)
    {
        Holders.Add(owner);
        var disc = SpaceKit.Ring(radius / 2, radius, Palette.TeamColor(owner) with { A = 0.07f }, 96);
        disc.Position = centre with { Y = 0.01f };
        AddChild(disc);
        var rim = SpaceKit.Ring(radius, 0.35f, Palette.TeamColor(owner) with { A = 0.45f }, 128);
        rim.Position = centre with { Y = 0.02f };
        AddChild(rim);
    }

    protected Label3D Name3D(string text, Vector3 at, Color colour, int fontSize = 22)
    {
        var label = SpaceKit.Label(text, colour, fontSize);
        label.Position = at;
        AddChild(label);
        return label;
    }

    protected void AddPortal(Vector3 at, int target, string label)
    {
        Portals.Add(new Portal(at, target, label));
        var ring = SpaceKit.Ring(2.2f, 0.25f, new Color(0.95f, 0.85f, 0.4f, 0.85f), 64);
        ring.Position = at + new Vector3(0, 0.05f, 0);
        AddChild(ring);
        var name = Name3D(label, at + new Vector3(0, 0.4f, 0), new Color(1f, 0.9f, 0.55f), 17);
        name.Offset = new Vector2(0, -26);
    }

    // Toy rules, run every frame whether the board is shown or not ----------------------------------------------

    public void Advance(float dt)
    {
        SinceCombat += dt;
        foreach (var c in Crafts.ToList())
        {
            if (c.Health <= 0) continue;
            bool arrived = c.Step(dt);
            if (c.Role == CraftRole.Warship) Fight(c, dt);
            else if (arrived) Shuttle(c, dt);
        }
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var (node, life, total, grow) = _effects[i];
            life -= dt;
            if (life <= 0)
            {
                node.QueueFree();
                _effects.RemoveAt(i);
                continue;
            }
            _effects[i] = (node, life, total, grow);
            float k = life / total;
            if (grow) node.Scale = Vector3.One * (1.6f - k);
            if (node is GeometryInstance3D g) g.Transparency = 1f - k;
        }
        Animate(dt);
    }

    protected virtual void Animate(float dt) { }

    private void Shuttle(Craft c, float dt)
    {
        c.Work += dt;
        if (c.Work < 1.5f) return;
        c.Work = 0;
        if (c.Loaded)
        {
            string res = Fields.MinBy(f => f.Position.DistanceSquaredTo(c.Field))?.Resource ?? Resources[0].Name;
            Stock[res] = Stock.GetValueOrDefault(res) + (c.Role == CraftRole.Cargo ? 40 : 10);
        }
        c.Loaded = !c.Loaded;
        c.Target = c.Loaded ? c.Dock : c.Field;
    }

    private void Fight(Craft c, float dt)
    {
        c.SinceShot += dt;
        // Warships only fight warships: the mock-up keeps its harvest loops alive for the pictures.
        var foe = Crafts.Where(o => o.Team != c.Team && o.Role == CraftRole.Warship && o.Health > 0)
            .MinBy(o => o.Position.DistanceSquaredTo(c.Position));
        if (foe == null || foe.Position.DistanceTo(c.Position) > 13f) return;
        if (c.Target == null) c.Face((foe.Position - c.Position).Normalized(), dt);
        if (c.SinceShot < 0.9f) return;
        c.SinceShot = (_seed++ % 5) * 0.08f;
        SinceCombat = 0;
        Beam(c.Position, foe.Position, Palette.TeamColor(c.Team).Lightened(0.45f));
        foe.Health -= 0.12f;
        if (foe.Health > 0) return;
        Effect(SpaceKit.Glow(foe.Size * 6f, new Color(1f, 0.65f, 0.3f)), foe.Position, 0.9f, grow: true);
        Crafts.Remove(foe);
        foe.QueueFree();
    }

    protected void Beam(Vector3 a, Vector3 b, Color colour)
    {
        var beam = SpaceKit.Segment(a, b, 0.14f, SpaceKit.Flat(colour * 2.2f, additive: true));
        Effect(beam, Vector3.Zero, 0.22f, grow: false);
        Effect(SpaceKit.Glow(1.4f, colour), b, 0.25f, grow: false);
    }

    protected void Effect(MeshInstance3D node, Vector3 at, float life, bool grow)
    {
        if (at != Vector3.Zero) node.Position = at;
        AddChild(node);
        _effects.Add((node, life, life, grow));
    }

    // Player actions, the same as on the age-1 map -------------------------------------------------------------

    public IEnumerable<Craft> Selection => Crafts.Where(c => c.Selected);

    /// <summary>Box selection: the player's units whose screen position falls in the rectangle.</summary>
    public void SelectInRect(Rect2 screen, int player = 0)
    {
        foreach (var c in Crafts)
            c.Selected = c.Team == player && !Cam.Camera.IsPositionBehind(c.Position) && screen.HasPoint(Cam.Camera.UnprojectPosition(c.Position));
    }

    /// <summary>What a warship is called on this board, for the selection panel.</summary>
    public virtual string ShipName => "frégate";

    /// <summary>Right click: the selection moves there in a loose grid, as age-1 groups do.</summary>
    public void Order(Vector3 point)
    {
        var group = Selection.ToList();
        int side = Mathf.CeilToInt(Mathf.Sqrt(group.Count));
        for (int i = 0; i < group.Count; i++)
        {
            var c = group[i];
            var slot = new Vector3((i % side - (side - 1) / 2f) * 2.6f, 0, (i / side - (side - 1) / 2f) * 2.6f);
            c.Target = point + slot;
            if (c.Role != CraftRole.Warship)
            {
                c.Field = c.Target.Value;
                c.Loaded = false;
            }
        }
        if (group.Count > 0) Effect(SpaceKit.Ring(1.6f, 0.25f, new Color(0.45f, 1f, 0.55f, 0.9f), 48), point with { Y = 0.1f }, 0.7f, grow: true);
    }

    /// <summary>The portal drawn near a screen point, if any (compared on screen: portals may stand on a globe).</summary>
    public Portal? PortalAt(Vector2 screen, float pixels = 48f) => Portals.FirstOrDefault(p =>
        !Cam.Camera.IsPositionBehind(p.Position) && Cam.Camera.UnprojectPosition(p.Position).DistanceTo(screen) < pixels);

    /// <summary>Civilisations holding territory or bases here, whether or not they have units left.</summary>
    protected SortedSet<int> Holders { get; } = new();

    /// <summary>Which civilisations have something on this board (units, bases, territory): the map tabs show it.</summary>
    public virtual IEnumerable<int> Presence => Crafts.Select(c => c.Team).Concat(Holders).Distinct().OrderBy(o => o);

    protected static Vector3 Polar(Vector3 centre, float radius, float angle) =>
        centre + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);

}
