using System.Collections.Generic;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// Age 1 as it is today: the real simulation, played by two bots, drawn by the game's <see cref="WorldView"/>, with
/// the same <see cref="RtsCamera"/> settings as a match. It keeps running while another map is shown.
/// </summary>
public sealed partial class GroundBoard : Board
{
    private readonly ProtoBase _base;
    private float _sinceMinimap = 9f;

    public GroundBoard(ProtoBase protoBase) => _base = protoBase;

    public Vector3 Home => _base.Home;
    public override int Age => 1;
    public override string MapName => "Terre - Amérique du Nord";
    public override Vector2 Size => new(ProtoBase.MapTiles, ProtoBase.MapTiles);
    public override float MinZoom => 11f;
    public override float MaxZoom => 52f;
    public override (string Name, Color Colour)[] Resources =>
        [("Nourriture", UiTheme.Food), ("Matériaux", UiTheme.Materials), ("Crédits", UiTheme.Credits)];
    public override IEnumerable<int> Presence => [0, 1];
    protected override bool InSpace => false;

    protected override void Build()
    {
        SceneLighting.AddTo(this);
        AddChild(_base);
        Cam.Camera.Far = 400f;
        Cam.LookAtPoint(Home);
    }

    protected override void Animate(float dt)
    {
        if (IsInsideTree()) _base.Tick(dt);
        else
        {
            // Out of sight the match goes on; its visual events are only for the screen.
            _base.Driver.Advance(dt);
            _base.Driver.PendingEvents.Clear();
        }
        var me = _base.Sim.Players[0];
        Stock["Nourriture"] = me.Food.ToIntFloor();
        Stock["Matériaux"] = me.Materials.ToIntFloor();
        Stock["Crédits"] = me.Credits.ToIntFloor();
        if ((_sinceMinimap += dt) > 0.5f) FillMinimap();
    }

    /// <summary>The minimap of this board reads the real simulation: buildings and units of both sides.</summary>
    private void FillMinimap()
    {
        _sinceMinimap = 0;
        Landmarks.Clear();
        foreach (var e in _base.Sim.Entities)
        {
            if (!e.Alive || e.Owner < 0) continue;
            bool building = e.Kind == EntityKind.Building;
            Landmarks.Add((SimBridge.ToWorld(e.Position), Palette.TeamColor(e.Owner), building ? 1.6f : 0.5f));
        }
    }
}
