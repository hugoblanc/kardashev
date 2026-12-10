using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>
/// --guideshots DOSSIER: raw pictures for the "Comment jouer" guide that no other mode frames, taken without the HUD
/// once the match has run a while (use with --theatre orbit --autoplay --fast 12 --reveal). game/tools/guide_images.py
/// crops and annotates them into game/assets/guide/.
/// </summary>
public sealed partial class GuideShots : Node
{
    private const double WarmUpSeconds = 210;

    private readonly MatchScene _match;
    private readonly string _dir;

    public GuideShots(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"GUIDESHOTS ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        while (_match.Sim.Tick < WarmUpSeconds * Sim.Simulation.TicksPerSecond && !_match.Sim.IsOver)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _match.Driver.Speed = 1;
        _match.Hud.Visible = false;
        var cam = _match.Camera;
        var size = cam.MapSize;
        _match.StopDirector();
        var dock = _match.Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Kind == Kardashev.Sim.Entities.EntityKind.Building
            && _match.Sim.BuildingDef(e).Key == Kardashev.Sim.Content.GameContent.OrbitalDockKey);
        var home = dock != null ? SimBridge.ToWorld(dock.Position) : cam.Focus;
        cam.MaxDistance = Mathf.Max(cam.MaxDistance, 200);
        await Shot("orbite-carte.png", new Vector3(size.X * 0.5f, 0, size.Y * 0.5f), 175);
        var petal = _match.Sim.PetalSite(MatchScene.LocalPlayer);
        await Shot("orbite-l1.png", petal is { } l1 ? new Vector3(l1.TileX + l1.Size / 2f, 0, l1.TileY + l1.Size / 2f) : home, 42);
        await Shot("orbite-dock.png", home, 30);
        GD.Print("GUIDESHOTS OK");
        GetTree().Quit();
    }

    private async Task Shot(string name, Vector3 focus, float distance)
    {
        _match.Camera.SetZoom(distance);
        _match.Camera.LookAtPoint(focus);
        for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        string path = System.IO.Path.Combine(_dir, name);
        // Without a window no frame is ever drawn: the signal below would never come.
        if (NoWindow.Skips(path)) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"capture : {path} (focus {_match.Camera.Focus}, distance {_match.Camera.Distance})");
    }
}
