using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render.Models;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Render;

/// <summary>
/// The neutral objectives of the Earth (M18): a ring on the ground the size of the zone, in the colour of its holder, and a
/// landmark in the middle (a mine's headframe over the Gisement, a mast for the Antenne relais, containers for the Dépôt).
/// Like an enemy building, an objective out of sight keeps the state the player last saw: its ring changes colour only when
/// the player looks, or when the player's own team gains or loses it (its alert says so anyway).
/// </summary>
public sealed partial class ObjectiveView : Node3D
{
    /// <summary>What the player knows of an objective: its holder as last seen (-1 no one), searched, and the capture seen.</summary>
    public readonly record struct Seen(int Holder, bool Emptied, int CapturingTeam, int Progress, bool Contested, bool Visible, bool Explored);

    private sealed class Piece
    {
        public required Objective Objective;
        public required Node3D Root;
        public required MeshInstance3D Ring;
        public required MeshInstance3D Disc;
        public Node3D? Model;
        public Seen Seen;
        public int ModelHolder = -2;
        public bool ModelEmptied;
    }

    private Simulation _sim = null!;
    private FogOfWar _fog = null!;
    private int _player;
    private readonly List<Piece> _pieces = new();

    public static ObjectiveView Create(Simulation sim, int player, FogOfWar fog)
    {
        var view = new ObjectiveView { Name = "Objectives", _sim = sim, _player = player, _fog = fog };
        var map = sim.Theatres[Simulation.Ground].Map;
        float radius = sim.Content.ObjectiveZoneTiles + 0.5f;
        foreach (var o in sim.Objectives)
        {
            var at = SimBridge.ToWorld(o.Centre);
            var root = new Node3D { Name = $"Objective{o.Index}", Position = new Vector3(at.X, GroundHeight.At(map, at.X, at.Z), at.Z) };
            var ring = new MeshInstance3D { Name = "Ring", Mesh = ModelKit.CachedTorus(radius - 0.09f, radius + 0.09f), Position = new Vector3(0, 0.12f, 0),
                Scale = new Vector3(1f, 0.25f, 1f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            var disc = new MeshInstance3D { Name = "Disc", Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = 0.02f, RadialSegments = 40, Rings = 1 },
                Position = new Vector3(0, 0.1f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            root.AddChild(disc);
            root.AddChild(ring);
            view.AddChild(root);
            view._pieces.Add(new Piece { Objective = o, Root = root, Ring = ring, Disc = disc, Seen = new Seen(-1, false, -1, 0, false, false, false) });
        }
        return view;
    }

    /// <summary>What the player knows of the objective of this index.</summary>
    public Seen SeenOf(int index) => _pieces[index].Seen;

    /// <summary>Objectives drawn this frame (explored), for the self-test.</summary>
    public int Shown { get; private set; }

    /// <summary>The colour of a holder as seen by the player: its seat's, or a pale sand for no one.</summary>
    public static Color HolderColor(int holder) => holder >= 0 ? Palette.TeamColor(holder) : new Color(0.93f, 0.86f, 0.62f);

    public override void _Process(double delta)
    {
        Shown = 0;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 4f);
        foreach (var p in _pieces)
        {
            var o = p.Objective;
            bool visible = _fog.IsVisible(o.TileX, o.TileY);
            bool explored = _fog.IsExplored(o.TileX, o.TileY);
            bool friendNow = o.Holder >= 0 && !_sim.AreEnemies(_player, o.Holder);
            bool friendSeen = p.Seen.Holder >= 0 && !_sim.AreEnemies(_player, p.Seen.Holder);
            if (visible || friendNow || friendSeen)
                p.Seen = new Seen(o.Holder, o.Emptied, o.CapturingTeam, o.Progress, o.Contested, visible, explored);
            else p.Seen = p.Seen with { Visible = false, Explored = explored };
            p.Root.Visible = explored;
            if (!explored) continue;
            Shown++;
            if (p.ModelHolder != p.Seen.Holder || p.ModelEmptied != p.Seen.Emptied) Rebuild(p);
            var color = HolderColor(p.Seen.Holder);
            bool taking = p.Seen.Visible && (p.Seen.Contested || p.Seen.CapturingTeam >= 0 && p.Seen.Progress > 0);
            float ringAlpha = taking ? 0.45f + 0.5f * pulse : 0.85f;
            ((StandardMaterial3D)p.Ring.MaterialOverride).AlbedoColor = new Color(color, ringAlpha);
            ((StandardMaterial3D)p.Disc.MaterialOverride).AlbedoColor = new Color(color, p.Seen.Holder >= 0 ? 0.07f : 0.035f);
        }
    }

    private void Rebuild(Piece p)
    {
        p.ModelHolder = p.Seen.Holder;
        p.ModelEmptied = p.Seen.Emptied;
        p.Ring.MaterialOverride ??= Palette.Unshaded(Colors.White);
        p.Disc.MaterialOverride ??= Palette.Unshaded(Colors.White);
        p.Model?.QueueFree();
        p.Model = Landmark(p.Objective.Kind, p.Seen.Holder, p.Seen.Emptied);
        p.Root.AddChild(p.Model);
    }

    /// <summary>The landmark of a kind, its painted parts and its flag in the holder's colour (grey for no one).</summary>
    public static Node3D Landmark(ObjectiveKind kind, int holder, bool emptied)
    {
        var root = new Node3D { Name = "Landmark" };
        switch (kind)
        {
            case ObjectiveKind.Deposit: Deposit(root, holder); break;
            case ObjectiveKind.Relay: Relay(root, holder); break;
            default: Depot(root, emptied); break;
        }
        if (holder >= 0) Flag(root, holder, kind == ObjectiveKind.Relay ? new Vector3(-1.4f, 0, 1.2f) : new Vector3(-1.6f, 0, -1.4f));
        return root;
    }

    /// <summary>The Mine's headframe (its model, in the holder's colour) over an open pit, with pale lithium ore heaped beside it.</summary>
    private static void Deposit(Node3D root, int holder)
    {
        var mine = ModelRegistry.Create("mine", ModelKind.Building, holder, 0).Root;
        mine.Position = new Vector3(0.2f, 0, 0.1f);
        root.AddChild(mine);
        // Spodumene, the ore of lithium: pale greenish grey stones heaped on darker rock.
        var ore = Palette.Mat(new Color(0.66f, 0.76f, 0.72f), 0.45f, 0.1f);
        var rock = Palette.Mat(Palette.Rock.Darkened(0.15f));
        ModelKit.Hemisphere(root, 0.55f, new Vector3(1.6f, 0f, 1.2f), rock);
        ModelKit.Prism(root, new Vector3(0.32f, 0.36f, 0.28f), new Vector3(1.5f, 0.42f, 1.15f), ore).RotationDegrees = new Vector3(0, 25, 0);
        ModelKit.Prism(root, new Vector3(0.26f, 0.3f, 0.22f), new Vector3(1.8f, 0.36f, 1.35f), ore).RotationDegrees = new Vector3(8, -30, 0);
        ModelKit.Prism(root, new Vector3(0.22f, 0.26f, 0.2f), new Vector3(1.65f, 0.4f, 1.5f), ore).RotationDegrees = new Vector3(-6, 70, 0);
        ModelKit.Hemisphere(root, 0.35f, new Vector3(-1.5f, 0f, 1.3f), rock);
        ModelKit.Prism(root, new Vector3(0.24f, 0.28f, 0.2f), new Vector3(-1.45f, 0.28f, 1.3f), ore).RotationDegrees = new Vector3(0, -15, 0);
    }

    /// <summary>A telephone mast: a lattice tower with bands in the holder's colour, panels and dishes, a cabin at its foot.</summary>
    private static void Relay(Node3D root, int holder)
    {
        var metal = Palette.Mat(Palette.MetalLight, 0.5f, 0.6f);
        var band = ModelKit.Team(holder);
        const float height = 4.2f;
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Pi / 4 + i * Mathf.Pi / 2;
            var leg = ModelKit.Cyl(root, 0.04f, 0.06f, height, new Vector3(Mathf.Cos(a) * 0.3f, height / 2, Mathf.Sin(a) * 0.3f), metal, 6);
            leg.RotationDegrees = new Vector3(Mathf.Sin(a) * -3f, 0, Mathf.Cos(a) * 3f);
        }
        for (int i = 1; i <= 5; i++) ModelKit.Box(root, new Vector3(0.5f, 0.05f, 0.5f), new Vector3(0, i * 0.75f, 0), metal);
        ModelKit.Cyl(root, 0.22f, 0.24f, 0.3f, new Vector3(0, 1.6f, 0), band, 10);
        ModelKit.Cyl(root, 0.18f, 0.2f, 0.3f, new Vector3(0, 3.1f, 0), band, 10);
        var panel = Palette.Mat(Palette.Concrete);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            var pos = new Vector3(Mathf.Cos(a) * 0.3f, height - 0.35f, Mathf.Sin(a) * 0.3f);
            ModelKit.Box(root, new Vector3(0.12f, 0.6f, 0.22f), pos, panel).Rotation = new Vector3(0, -a, 0);
        }
        var dish = ModelKit.Hemisphere(root, 0.32f, new Vector3(0.32f, 2.4f, 0), panel);
        dish.RotationDegrees = new Vector3(0, 0, 90);
        ModelKit.Sphere(root, 0.08f, new Vector3(0, height + 0.12f, 0), Palette.TeamGlow(holder), 8, 4);
        ModelKit.Box(root, new Vector3(1.1f, 0.7f, 0.8f), new Vector3(1.2f, 0.35f, -0.6f), Palette.Mat(Palette.ConcreteDark));
        ModelKit.Box(root, new Vector3(0.2f, 0.2f, 0.05f), new Vector3(1.2f, 0.4f, -0.18f), Palette.Mat(Palette.Metal));
    }

    /// <summary>Two weathered containers and a heap of crates; the crates are gone once the Dépôt is searched.</summary>
    private static void Depot(Node3D root, bool emptied)
    {
        var rust = Palette.Mat(new Color(0.55f, 0.27f, 0.17f));
        var blue = Palette.Mat(new Color(0.2f, 0.33f, 0.45f));
        var steel = Palette.Mat(Palette.Metal, 0.6f, 0.4f);
        ModelKit.Box(root, new Vector3(2.4f, 1f, 1f), new Vector3(0, 0.5f, -0.4f), rust).RotationDegrees = new Vector3(0, 8, 0);
        ModelKit.Box(root, new Vector3(2.2f, 0.95f, 0.95f), new Vector3(0.3f, 1.48f, -0.35f), blue).RotationDegrees = new Vector3(0, -6, 0);
        // Doors: shut and padlocked while full, flung open once searched.
        var door = ModelKit.Box(root, new Vector3(0.05f, 0.9f, 0.45f), new Vector3(1.22f, 0.5f, emptied ? 0.35f : -0.15f), steel);
        if (emptied) door.RotationDegrees = new Vector3(0, 70, 0);
        if (emptied) return;
        var wood = Palette.Mat(Palette.Wood);
        var tarp = Palette.Mat(Palette.Olive);
        ModelKit.Box(root, new Vector3(0.55f, 0.45f, 0.55f), new Vector3(-0.6f, 0.23f, 0.9f), wood);
        ModelKit.Box(root, new Vector3(0.55f, 0.45f, 0.55f), new Vector3(0.05f, 0.23f, 1.0f), wood).RotationDegrees = new Vector3(0, 12, 0);
        ModelKit.Box(root, new Vector3(0.5f, 0.4f, 0.5f), new Vector3(-0.3f, 0.66f, 0.95f), wood).RotationDegrees = new Vector3(0, -10, 0);
        ModelKit.Box(root, new Vector3(0.9f, 0.5f, 0.7f), new Vector3(0.9f, 0.25f, 1.1f), tarp);
    }

    private static void Flag(Node3D root, int holder, Vector3 at)
    {
        ModelKit.Cyl(root, 0.03f, 0.035f, 2.2f, at + new Vector3(0, 1.1f, 0), Palette.Mat(Palette.MetalLight), 6);
        ModelKit.Box(root, new Vector3(0.7f, 0.42f, 0.03f), at + new Vector3(0.36f, 1.95f, 0), ModelKit.TeamGlow(holder));
    }
}
