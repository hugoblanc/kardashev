using System.Collections.Generic;
using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Render;

/// <summary>
/// The debris fields of one map (Simulation.Debris): a cloud of tumbling metal shards over a faint warning disc the
/// size of the field, which shrinks and fades as the field thins out. Provisional look until the lot 9 models.
/// A field is drawn once the player has seen it in sight, then kept like a ruin: a field laid by a battle out of
/// sight stays hidden, so it never reveals a fight the player did not witness.
/// </summary>
public sealed partial class DebrisView : Node3D
{
    private const int MaxShards = 18;
    private const float ShardHeight = 0.5f;

    private Simulation _sim = null!;
    private FogOfWar _fog = null!;
    private int _theatre;
    private readonly Dictionary<int, Field> _fields = new();
    private readonly HashSet<int> _alive = new();
    private readonly HashSet<int> _seen = new();
    private readonly List<int> _gone = new();
    private float _time;

    private static readonly StandardMaterial3D ShardMat = Palette.Mat(new Color(0.42f, 0.40f, 0.38f), 0.6f, 0.4f);
    private static readonly StandardMaterial3D HotMat = Palette.Mat(new Color(1f, 0.55f, 0.2f), 0.5f, 0f, 1.6f);
    private static readonly BoxMesh ShardMesh = new() { Size = new Vector3(0.36f, 0.09f, 0.22f) };
    private static readonly StandardMaterial3D EdgeMat = Palette.Unshaded(new Color(1f, 0.6f, 0.3f, 0.45f));
    private static readonly CylinderMesh DiscMesh = new() { TopRadius = 1f, BottomRadius = 1f, Height = 0.02f, RadialSegments = 32 };

    private sealed class Field
    {
        public required Node3D Root;
        public required MeshInstance3D Disc;
        public required StandardMaterial3D DiscMat;
        public required List<(Node3D Node, Vector3 Dir, float Spin)> Shards;
    }

    public void Init(Simulation sim, FogOfWar fog, int theatre)
    {
        _sim = sim;
        _fog = fog;
        _theatre = theatre;
        Name = "Debris";
    }

    /// <summary>Whether the player has seen this field in sight (the minimap draws only those).</summary>
    public bool Seen(int id) => _seen.Contains(id);

    /// <summary>Fields drawn now (selftest).</summary>
    public int Shown
    {
        get
        {
            int n = 0;
            foreach (var f in _fields.Values) if (f.Root.Visible) n++;
            return n;
        }
    }

    public override void _Process(double delta)
    {
        if (_sim == null || !IsVisibleInTree()) return;
        _time += (float)delta;
        _alive.Clear();
        foreach (var d in _sim.Debris)
        {
            if (d.Theatre != _theatre || d.ExpiresTick <= _sim.Tick) continue;
            _alive.Add(d.Id);
            if (!_fields.TryGetValue(d.Id, out var f)) _fields[d.Id] = f = Create(d.Id);
            Place(f, d);
        }
        _gone.Clear();
        foreach (var id in _fields.Keys) if (!_alive.Contains(id)) _gone.Add(id);
        foreach (var id in _gone)
        {
            _fields[id].Root.QueueFree();
            _fields.Remove(id);
            _seen.Remove(id);
        }
    }

    private void Place(Field f, DebrisField d)
    {
        var at = SimBridge.ToWorld(d.Position);
        f.Root.Position = at;
        if (_fog.IsVisible(d.Position.TileX, d.Position.TileY)) _seen.Add(d.Id);
        f.Root.Visible = _seen.Contains(d.Id);
        if (!f.Root.Visible) return;
        float radius = SimBridge.ToFloat(d.RadiusAt(_sim.Tick));
        float density = Mathf.Clamp((float)d.MassAt(_sim.Tick) / _sim.Content.DebrisFieldMaxMass, 0.1f, 1f);
        f.Disc.Scale = new Vector3(radius, 1, radius);
        f.DiscMat.AlbedoColor = new Color(1f, 0.55f, 0.25f, 0.05f + 0.07f * density);
        int shown = Mathf.Clamp(Mathf.CeilToInt(MaxShards * Mathf.Max(density, 0.35f)), 3, MaxShards);
        for (int i = 0; i < f.Shards.Count; i++)
        {
            var (node, dir, spin) = f.Shards[i];
            node.Visible = i < shown;
            if (!node.Visible) continue;
            // Each shard drifts slowly round the centre of its field and tumbles.
            float a = _time * 0.08f * spin;
            var p = dir.Rotated(Vector3.Up, a) * radius;
            node.Position = new Vector3(p.X, ShardHeight + dir.Y, p.Z);
            node.Rotation = new Vector3(_time * spin, _time * 0.7f * spin, _time * 0.4f);
        }
    }

    private Field Create(int id)
    {
        var root = new Node3D { Name = $"Debris{id}" };
        AddChild(root);
        var discMat = Palette.Unshaded(new Color(1f, 0.55f, 0.25f, 0.15f));
        var disc = new MeshInstance3D { Mesh = DiscMesh, MaterialOverride = discMat, Position = new Vector3(0, 0.05f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(disc);
        // A thin bright edge: where the danger starts reads at a glance, without hiding what is inside.
        disc.AddChild(new MeshInstance3D { Mesh = Kardashev.Client.Render.Models.ModelKit.CachedTorus(0.96f, 1f), MaterialOverride = EdgeMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var rng = new RandomNumberGenerator { Seed = (ulong)id * 2654435761UL };
        var shards = new List<(Node3D, Vector3, float)>();
        for (int i = 0; i < MaxShards; i++)
        {
            float angle = rng.RandfRange(0, Mathf.Tau), dist = Mathf.Sqrt(rng.Randf()) * 0.9f;
            var shard = new MeshInstance3D
            {
                Mesh = ShardMesh,
                MaterialOverride = i % 5 == 0 ? HotMat : ShardMat,
                Scale = Vector3.One * rng.RandfRange(0.7f, 1.8f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            root.AddChild(shard);
            shards.Add((shard, new Vector3(Mathf.Cos(angle) * dist, rng.RandfRange(-0.2f, 0.35f), Mathf.Sin(angle) * dist), rng.RandfRange(-1.2f, 1.2f)));
        }
        return new Field { Root = root, Disc = disc, DiscMat = discMat, Shards = shards };
    }
}
