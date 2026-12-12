using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Client.Render.Models;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// The 3D representation of one simulation entity. Reads the entity, never writes it: it places the model,
/// draws the selection ring and the scaffold, and turns the entity into a <see cref="ModelState"/> for the model.
/// </summary>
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
    /// <summary>Building side in tiles (1 otherwise): the minimap draws remembered buildings without their entity.</summary>
    public int Footprint { get; } = 1;
    public bool Forest { get; }
    public Vector3 WorldPosition => Root.Position;
    /// <summary>The model alone, without the selection ring and the scaffold (precise picking).</summary>
    public Node3D ModelRoot => _model.Root;
    public Model Model => _model;
    /// <summary>Units are drawn larger than their collision size so they read well from the RTS camera.</summary>
    public const float UnitScale = 1.35f;
    public const float FlyHeight = 1.5f * UnitScale;

    private readonly Model _model;
    private readonly MeshInstance3D _ring;
    private readonly Node3D? _scaffold;
    private float _yaw;
    private Vector3 _lastPos;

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
                string model = ModelFactory.ModelKey(Key, ModelFactory.NationOf(sim, Owner));
                // A unit only this match's content knows (a test probe) is drawn with its family's model, not a box.
                if (ModelRegistry.Find(model) == null && ud.BaseUnit is { } family) model = ModelFactory.ModelKey(family, ModelFactory.NationOf(sim, Owner));
                _model = ModelRegistry.Create(model, ModelKind.Unit, Owner, e.Id);
                _model.Root.Scale = Vector3.One * UnitScale * ModelFactory.StandInScale(Key);
                break;
            case EntityKind.Building:
                var bd = sim.BuildingDef(e);
                Key = bd.Key;
                Radius = bd.Size * 0.72f;
                Footprint = bd.Size;
                // A building in its owner's regional style (rendering only: the simulation knows one model per key).
                _model = ModelRegistry.Create(ModelFactory.ModelKey(Key, ModelFactory.NationOf(sim, Owner)), ModelKind.Building, Owner, e.Id);
                break;
            default:
                Key = sim.NodeDef(e).Key;
                Forest = sim.NodeDef(e).Kind == NodeKind.Forest;
                Radius = 0.45f;
                var map = sim.Theatres[e.Theatre].Map;
                _model = ModelRegistry.Create(BiomeModels.For(ModelFactory.ModelKey(Key), map.BiomeAt(e.TileX, e.TileY)), ModelKind.Node, Owner, e.Id);
                break;
        }
        Height = ModelFactory.HeightOf(Key) * (Kind == EntityKind.Unit ? UnitScale * ModelFactory.StandInScale(Key) : 1f);
        Root.AddChild(_model.Root);

        _ring = new MeshInstance3D
        {
            Mesh = ModelKit.CachedTorus(Radius * 0.9f, Radius),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, 0.06f, 0),
            Visible = false,
        };
        Root.AddChild(_ring);

        if (e.Kind == EntityKind.Building)
        {
            _scaffold = ModelKit.Scaffold(sim.BuildingDef(e).Size, Mathf.Min(Height, 2.2f));
            _scaffold.Visible = false;
            Root.AddChild(_scaffold);
        }

        var f = e.Facing;
        _yaw = Mathf.Atan2(-SimBridge.ToFloat(f.Y), SimBridge.ToFloat(f.X));
        _map = sim.Theatres[e.Theatre].Map;
        _lastPos = OnGround(SimBridge.ToWorld(e.Position));
        Root.Position = _lastPos;
        if (Kind == EntityKind.Unit) Root.Rotation = new Vector3(0, _yaw, 0);
    }

    private readonly Kardashev.Sim.World.Map _map;

    /// <summary>The point lifted onto the relief; a flying unit's model adds its own altitude.</summary>
    private Vector3 OnGround(Vector3 p) => new(p.X, GroundHeight.At(_map, p.X, p.Z), p.Z);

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

    /// <param name="wallLinks">A wall or gate: the sides with a neighbour of its owner (<see cref="ModelState.Links"/>).</param>
    public void Update(Simulation sim, MatchDriver driver, Entity e, float dt, float time, bool screening, int wallLinks = 0)
    {
        var s = ModelState.Default;
        s.Time = time;
        s.Dt = dt;
        s.Health = Mathf.Clamp((float)e.Hp / MaxHp(sim, e), 0f, 1f);
        s.Screening = screening;
        switch (Kind)
        {
            case EntityKind.Unit: UpdateUnit(sim, driver, e, dt, ref s); break;
            case EntityKind.Building:
                UpdateBuilding(sim, e, ref s);
                s.Links = wallLinks;
                s.Open = sim.IsGateOpen(e) ? 1f : 0f;
                break;
            default: s.Progress = Mathf.Clamp((float)e.Amount / sim.NodeDef(e).Amount, 0f, 1f); break;
        }
        _model.Update(s);
        _last = s;
    }

    /// <summary>The last state shown, so the remains keep their pose, construction stage and upgrades.</summary>
    private ModelState _last = ModelState.Default;

    private static int MaxHp(Simulation sim, Entity e) => e.Kind switch
    {
        EntityKind.Unit => sim.MaxHp(e),
        EntityKind.Building => sim.BuildingDef(e).Hp,
        _ => 1,
    };

    private void UpdateUnit(Simulation sim, MatchDriver driver, Entity e, float dt, ref ModelState s)
    {
        var (x, y) = driver.DisplayPosition(e);
        var pos = OnGround(new Vector3(x, 0, y));
        float moved = pos.DistanceTo(_lastPos);
        _lastPos = pos;
        Root.Position = pos;

        float targetYaw = Mathf.Atan2(-SimBridge.ToFloat(e.Facing.Y), SimBridge.ToFloat(e.Facing.X));
        _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-dt * 10f));
        Root.Rotation = new Vector3(0, _yaw, 0);

        bool walking = moved > 0.002f;
        s.Speed = walking && dt > 0 ? moved / dt : 0f;
        var target = sim.Get(e.TargetId);
        s.TargetKey = target != null ? KeyOf(sim, target) : null;
        bool atTarget = target != null && (target.Position - e.Position).LengthSquared() < Kardashev.Sim.Math.Fix.FromInt(9);
        if (!walking && atTarget && e.Order == OrderKind.Gather) s.Action = UnitAction.Gather;
        else if (!walking && atTarget && e.Order == OrderKind.Build) s.Action = UnitAction.Build;

        if (e.CarryAmount > Kardashev.Sim.Math.Fix.Zero)
            s.Cargo = e.CarryKind == ResourceKind.Food ? Cargo.Food
                    : sim.Get(e.GatherTargetId) is { } node && KeyOf(sim, node) == "ore" ? Cargo.Ore : Cargo.Wood;

        // Plus the fraction of the current tick, or recoils advance in 50 ms steps and stutter.
        s.SinceShot = (sim.Tick - e.LastAttackTick + driver.Alpha) / Simulation.TicksPerSecond;
        if (sim.Tick - e.LastAttackTick < 40 && sim.Get(e.LastAttackTargetId) is { } foe)
        {
            if (!walking) s.Action = UnitAction.Attack;
            var d = foe.Position - e.Position;
            s.Aiming = true;
            s.AimYaw = Mathf.AngleDifference(_yaw, Mathf.Atan2(-SimBridge.ToFloat(d.Y), SimBridge.ToFloat(d.X)));
        }
    }

    private void UpdateBuilding(Simulation sim, Entity e, ref ModelState s)
    {
        Root.Position = OnGround(SimBridge.ToWorld(e.Position));
        var def = sim.BuildingDef(e);
        s.Progress = e.IsComplete ? 1f : Mathf.Clamp(SimBridge.ToFloat(e.BuildProgress) / def.BuildTicks, 0f, 0.999f);
        s.Producing = e.ProductionQueue.Count > 0 || e.ResearchQueue.Count > 0;
        s.OnStrike = e.IsOnStrike(sim.Tick);
        if (e.Owner >= 0 && sim.Players[e.Owner] is { PlanetaryActive: true } owner && owner.PlanetarySpaceportId == e.Id)
        {
            s.Producing = true;
            s.TargetKey = Models.SpaceportModel.ProjectTarget;
        }
        // The First Petal turns during its countdown (lot 6c).
        if (e.Owner >= 0 && sim.Players[e.Owner].PetalId == e.Id) s.Producing = true;
        if (_scaffold != null) _scaffold.Visible = !e.IsComplete;
        s.Upgrades = UpgradesOf(sim, e.Owner, Key);
        if (def.Damage > 0) AimBuilding(sim, e, ref s);
    }

    /// <summary>A building that shoots (the orbit's defence platform) turns its turret toward its last target.</summary>
    private static void AimBuilding(Simulation sim, Entity e, ref ModelState s)
    {
        s.SinceShot = (float)(sim.Tick - e.LastAttackTick) / Simulation.TicksPerSecond;
        if (sim.Tick - e.LastAttackTick >= 40 || sim.Get(e.LastAttackTargetId) is not { } foe) return;
        var d = foe.Position - e.Position;
        s.Aiming = true;
        s.AimYaw = Mathf.Atan2(-SimBridge.ToFloat(d.Y), SimBridge.ToFloat(d.X));
    }

    private static readonly System.Collections.Generic.Dictionary<string, (int Tech, UpgradeMarks Mark)[]> UpgradeTechs = new();
    private static GameContent? _upgradeContent;

    /// <summary>Which of the building type's upgrades its owner has (they apply to every building of the type).</summary>
    private static UpgradeMarks UpgradesOf(Simulation sim, int owner, string key)
    {
        if (owner < 0) return UpgradeMarks.None;
        if (_upgradeContent != sim.Content)
        {
            UpgradeTechs.Clear();
            _upgradeContent = sim.Content;
        }
        if (!UpgradeTechs.TryGetValue(key, out var techs))
            UpgradeTechs[key] = techs = sim.Content.Techs.All.Where(t => t.IsUpgrade && t.Building == key)
                .Select(t => (t.Index, t.Tag switch { EthicsTag.Virtuous => UpgradeMarks.Virtuous, EthicsTag.Predatory => UpgradeMarks.Predatory, _ => UpgradeMarks.Neutral }))
                .ToArray();
        var marks = UpgradeMarks.None;
        foreach (var (tech, mark) in techs)
            if (sim.Players[owner].HasTech(tech)) marks |= mark;
        return marks;
    }

    private static string KeyOf(Simulation sim, Entity e) => e.Kind switch
    {
        EntityKind.Unit => sim.UnitDef(e).Key,
        EntityKind.Building => sim.BuildingDef(e).Key,
        _ => sim.NodeDef(e).Key,
    };

    /// <summary>The entity is gone: its remains keep their last pose, a wrecked machine or building burns.</summary>
    public void Wreck()
    {
        _ring.Visible = false;
        if (_scaffold != null) _scaffold.Visible = false;
        _model.Update(_last with { Health = 0.05f, Dt = 0f, Speed = 0f });
    }

    /// <summary>Advances the model's own death animation; false when it has none (see <see cref="Model.Die"/>).</summary>
    public bool PlayDeath(float dt) => _model.Die(dt);

    /// <summary>Point where shots leave and hit.</summary>
    public Vector3 MuzzlePoint => Root.Position + new Vector3(0, Flying ? FlyHeight - 0.05f : Mathf.Min(Height * 0.6f, 1.2f), 0);
}
