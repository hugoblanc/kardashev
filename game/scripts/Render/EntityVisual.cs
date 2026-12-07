using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>The 3D representation of one simulation entity. Reads the entity, never writes it.</summary>
public sealed class EntityVisual
{
    public int Id { get; }
    public EntityKind Kind { get; }
    public string Key { get; }
    public int Owner { get; }
    public Node3D Root { get; }
    public float Height { get; }
    /// <summary>Selection ring and footprint radius, in metres.</summary>
    public float Radius { get; }
    public bool Flying { get; }
    public Vector3 WorldPosition => Root.Position;
    /// <summary>Units are drawn larger than their collision size so they read well from the RTS camera.</summary>
    public const float UnitScale = 1.35f;
    public const float FlyHeight = 1.5f * UnitScale;

    private readonly Node3D _model;
    private readonly MeshInstance3D _ring;
    private readonly Node3D? _body, _rotors, _wheel, _turret, _cargo;
    private readonly MeshInstance3D? _scaffold;
    private float _yaw;
    private float _walkPhase;
    private Vector3 _lastPos;
    private bool _wasComplete = true;

    public EntityVisual(Simulation sim, Entity e)
    {
        Id = e.Id;
        Kind = e.Kind;
        Owner = e.Owner;
        Root = new Node3D { Name = $"E{e.Id}" };
        switch (e.Kind)
        {
            case EntityKind.Unit:
                var ud = sim.UnitDef(e);
                Key = ud.Key;
                Flying = ud.Flying;
                Radius = Mathf.Max(0.32f, SimBridge.ToFloat(ud.Radius) * 1.15f);
                _model = ModelFactory.Unit(Key, Owner);
                _model.Scale = Vector3.One * UnitScale;
                break;
            case EntityKind.Building:
                var bd = sim.BuildingDef(e);
                Key = bd.Key;
                Radius = bd.Size * 0.72f;
                _model = ModelFactory.Building(Key, Owner);
                break;
            default:
                Key = sim.NodeDef(e).Key;
                Radius = 0.45f;
                _model = ModelFactory.Node(Key, e.Id);
                break;
        }
        Height = ModelFactory.HeightOf(Key) * (Kind == EntityKind.Unit ? UnitScale : 1f);
        Root.AddChild(_model);
        _body = _model.GetNodeOrNull<Node3D>("Body");
        _rotors = _model.FindChild("Rotors", true, false) as Node3D;
        _wheel = _model.GetNodeOrNull<Node3D>("Wheel");
        _turret = _model.GetNodeOrNull<Node3D>("Turret");
        _cargo = _model.FindChild("Cargo", true, false) as Node3D;

        _ring = new MeshInstance3D
        {
            Mesh = ModelFactory.CachedTorus(Radius * 0.9f, Radius),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, 0.06f, 0),
            Visible = false,
        };
        Root.AddChild(_ring);

        if (e.Kind == EntityKind.Building)
        {
            float size = sim.BuildingDef(e).Size - 0.1f;
            var sm = Palette.Unshaded(new Color(Palette.TeamColor(Owner), 0.12f));
            _scaffold = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(size, Height, size) },
                MaterialOverride = sm,
                Position = new Vector3(0, Height / 2, 0),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            Root.AddChild(_scaffold);
            _wasComplete = true;
        }

        var f = e.Facing;
        _yaw = Mathf.Atan2(-SimBridge.ToFloat(f.Y), SimBridge.ToFloat(f.X));
        _lastPos = SimBridge.ToWorld(e.Position);
        Root.Position = _lastPos;
        if (Kind == EntityKind.Unit) Root.Rotation = new Vector3(0, _yaw, 0);
    }

    public void SetSelected(bool selected, Color color)
    {
        _ring.Visible = selected;
        if (selected) _ring.MaterialOverride = RingMaterial(color);
    }

    private static readonly System.Collections.Generic.Dictionary<Color, Material> RingMats = new();

    private static Material RingMaterial(Color c)
    {
        if (!RingMats.TryGetValue(c, out var m))
        {
            var sm = Palette.Unshaded(c, transparent: true);
            sm.AlbedoColor = new Color(c, 0.9f);
            RingMats[c] = m = sm;
        }
        return m;
    }

    public void Update(Simulation sim, MatchDriver driver, Entity e, float dt, float time)
    {
        switch (Kind)
        {
            case EntityKind.Unit: UpdateUnit(sim, driver, e, dt, time); break;
            case EntityKind.Building: UpdateBuilding(sim, e, dt); break;
            default: UpdateNode(sim, e); break;
        }
    }

    private void UpdateUnit(Simulation sim, MatchDriver driver, Entity e, float dt, float time)
    {
        var (x, y) = driver.DisplayPosition(e);
        var pos = new Vector3(x, 0, y);
        float moved = pos.DistanceTo(_lastPos);
        _lastPos = pos;
        Root.Position = pos;

        float targetYaw = Mathf.Atan2(-SimBridge.ToFloat(e.Facing.Y), SimBridge.ToFloat(e.Facing.X));
        _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-dt * 10f));
        Root.Rotation = new Vector3(0, _yaw, 0);

        bool walking = moved > 0.002f;
        if (_body != null && !Flying)
        {
            if (walking) _walkPhase += dt * 16f;
            bool working = !walking && (e.Order == OrderKind.Gather || e.Order == OrderKind.Build) && sim.Get(e.TargetId) is { } t
                           && (t.Position - e.Position).LengthSquared() < Kardashev.Sim.Math.Fix.FromInt(9);
            if (working) _walkPhase += dt * 9f;
            float bob = walking ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f : 0f;
            _body.Position = new Vector3(0, bob, 0);
            _body.Rotation = working ? new Vector3(0, 0, -0.25f + Mathf.Sin(_walkPhase) * 0.25f) : Vector3.Zero;
        }
        if (Flying && _body != null)
        {
            _body.Position = new Vector3(0, 1.5f + Mathf.Sin(time * 2.2f + Id) * 0.08f, 0);
            _body.Rotation = new Vector3(0, 0, walking ? -0.18f : 0f);
        }
        if (_rotors != null) _rotors.RotateY(dt * 30f);
        if (_cargo != null)
        {
            bool carrying = e.CarryAmount > Kardashev.Sim.Math.Fix.Zero;
            _cargo.Visible = carrying;
            if (carrying && _cargo is MeshInstance3D mi)
                mi.MaterialOverride = Palette.Mat(e.CarryKind == ResourceKind.Food ? new Color(0.55f, 0.75f, 0.25f) : Palette.Wood);
        }
        if (_turret != null)
        {
            float aim = 0f;
            if (sim.Tick - e.LastAttackTick < 40 && sim.Get(e.LastAttackTargetId) is { } target)
            {
                var d = target.Position - e.Position;
                float worldYaw = Mathf.Atan2(-SimBridge.ToFloat(d.Y), SimBridge.ToFloat(d.X));
                aim = Mathf.AngleDifference(_yaw, worldYaw);
            }
            _turret.Rotation = new Vector3(0, Mathf.LerpAngle(_turret.Rotation.Y, aim, 1f - Mathf.Exp(-dt * 8f)), 0);
        }
    }

    private void UpdateBuilding(Simulation sim, Entity e, float dt)
    {
        Root.Position = SimBridge.ToWorld(e.Position);
        var def = sim.BuildingDef(e);
        if (!e.IsComplete)
        {
            float p = Mathf.Clamp(SimBridge.ToFloat(e.BuildProgress) / def.BuildTicks, 0f, 1f);
            _model.Scale = new Vector3(1f, Mathf.Max(0.04f, p), 1f);
            if (_scaffold != null) _scaffold.Visible = true;
            if (_wasComplete) SetSmoke(false);
            _wasComplete = false;
        }
        else if (!_wasComplete)
        {
            _model.Scale = Vector3.One;
            if (_scaffold != null) _scaffold.Visible = false;
            SetSmoke(true);
            _wasComplete = true;
        }
        if (_wheel != null && e.IsComplete) _wheel.RotateZ(dt * 2.5f);
    }

    private void SetSmoke(bool on)
    {
        foreach (var n in _model.FindChildren("Smoke*", "CPUParticles3D", true, false))
            ((CpuParticles3D)n).Emitting = on;
    }

    private void UpdateNode(Simulation sim, Entity e)
    {
        if (Key != "ore") return;
        float frac = Mathf.Clamp((float)e.Amount / sim.NodeDef(e).Amount, 0f, 1f);
        _model.Scale = Vector3.One * (0.55f + 0.45f * frac);
    }

    /// <summary>Point where shots leave and hit.</summary>
    public Vector3 MuzzlePoint => Root.Position + new Vector3(0, Flying ? FlyHeight - 0.05f : Mathf.Min(Height * 0.6f, 1.2f), 0);
}
