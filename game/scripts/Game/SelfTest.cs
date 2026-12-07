using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Plays the controls through synthetic mouse and keyboard events (--selftest), checks the resulting
/// selection and simulation state, prints a report, saves a screenshot and quits. Lets the client be
/// verified end to end without a human at the keyboard.
/// </summary>
public sealed partial class SelfTest : Node
{
    private readonly MatchScene _match;
    private readonly string _screenshot;
    private readonly List<string> _failures = new();
    private int _checks;

    public SelfTest(MatchScene match, string screenshot)
    {
        _match = match;
        _screenshot = screenshot;
    }

    public override void _Ready() => _ = Run();

    private PlayerInput In => _match.PlayerInput;
    private Kardashev.Sim.Simulation Sim => _match.Sim;

    private async Task Run()
    {
        await Frames(30);
        var workers = Own(e => e.Kind == EntityKind.Unit).ToList();
        var hq = Own(e => e.Kind == EntityKind.Building).First();

        Click(Screen(workers[0]));
        await Frames(3);
        Check(In.Selection.SequenceEqual(new[] { workers[0].Id }), "clic gauche : sélectionne un ouvrier");

        Click(Screen(workers[1]), shift: true);
        await Frames(3);
        Check(In.Selection.Count == 2, "Maj + clic : ajoute à la sélection");

        Click(Screen(workers[0]));
        await Frames(2);
        Click(Screen(workers[0]));
        await Frames(3);
        Check(In.Selection.Count == workers.Count, $"double-clic : tous les ouvriers à l'écran ({In.Selection.Count}/{workers.Count})");

        Key(Godot.Key.Escape);
        await Frames(2);
        Check(In.Selection.Count == 0, "Échap : vide la sélection");

        var pts = workers.Select(Screen).ToList();
        var a = new Vector2(pts.Min(p => p.X), pts.Min(p => p.Y)) - new Vector2(25, 25);
        var b = new Vector2(pts.Max(p => p.X), pts.Max(p => p.Y)) + new Vector2(25, 25);
        Press(a);
        Move(a + (b - a) * 0.5f);
        Move(b);
        await Frames(2);
        Release(b);
        await Frames(3);
        Check(In.Selection.Count == workers.Count, $"rectangle : sélectionne les ouvriers ({In.Selection.Count})");
        await Frames(5);
        Save(_screenshot.Replace(".png", "-ouvriers.png"));

        Key(Godot.Key.Key1, ctrl: true);
        Key(Godot.Key.Escape);
        await Frames(2);
        Key(Godot.Key.Key1);
        await Frames(2);
        Check(In.Selection.Count == workers.Count, "Ctrl + 1 puis 1 : rappelle le groupe");

        // A resource in plain view (not under the HUD): the ore field east of the HQ.
        float hudTop = GetViewport().GetVisibleRect().Size.Y - Kardashev.Client.Ui.Hud.BottomHeight - 30;
        var node = Sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && Screen(e).Y < hudTop && Screen(e).Y > 60)
            .OrderBy(e => (e.Position - hq.Position).LengthSquared().Raw).First();
        RightClick(Screen(node));
        await Ticks(3);
        Check(workers.Any(w => w.Order == OrderKind.Gather), "clic droit sur une ressource : les ouvriers récoltent");

        Click(Screen(workers[2]));
        await Frames(2);
        Key(Godot.Key.H);
        await Frames(2);
        Check(In.Mode == InputMode.Build, "H : mode construction (logement)");
        var spot = FreeSpot(hq, 2);
        var spotScreen = _match.Camera.Camera.UnprojectPosition(new Vector3(spot.X + 1, 0, spot.Y + 1));
        Move(spotScreen);
        await Frames(10);
        Save(_screenshot.Replace(".png", "-placement.png"));
        Click(spotScreen);
        await Ticks(2);
        bool site = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == "housing").Any();
        Check(site, "clic : pose le chantier du logement");

        Click(Screen(workers[3]));
        await Frames(2);
        Key(Godot.Key.A);
        await Frames(2);
        Check(In.Mode == InputMode.AttackMove, "A : mode attaque-déplacement");
        Click(spotScreen + new Vector2(80, 60));
        await Ticks(2);
        Check(workers[3].Order == OrderKind.AttackMove, "A + clic : ordre d'attaque-déplacement");
        Key(Godot.Key.S);
        await Ticks(2);
        Check(workers[3].Order == OrderKind.Idle, "S : stop");

        Click(Screen(hq));
        await Frames(3);
        Check(In.Selection.SequenceEqual(new[] { hq.Id }), "clic sur le Centre de gouvernement");
        Key(Godot.Key.O);
        Key(Godot.Key.O);
        await Ticks(2);
        Check(hq.ProductionQueue.Count == 2, $"O : met deux ouvriers en production ({hq.ProductionQueue.Count})");
        var rally = spotScreen + new Vector2(-120, 40);
        RightClick(rally);
        await Ticks(2);
        Check(hq.RallyPoint.HasValue, "clic droit avec un bâtiment : point de ralliement");

        // Leave the HQ selected with its queue: that is the screenshot.
        Move(spotScreen + new Vector2(40, -30));
        await Frames(40);
        string report = $"AUTOTEST {_checks - _failures.Count}/{_checks} OK" + (_failures.Count > 0 ? "\nÉCHECS :\n - " + string.Join("\n - ", _failures) : "");
        GD.Print(report);
        Save(_screenshot);
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private void Save(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        GetViewport().GetTexture().GetImage().SavePng(full);
        GD.Print($"capture : {full}");
    }

    private IEnumerable<Entity> Own(System.Func<Entity, bool> filter) =>
        Sim.Entities.Where(e => e.Alive && e.Owner == MatchScene.LocalPlayer && filter(e));

    private Vector2 Screen(Entity e)
    {
        var v = _match.World.Visuals[e.Id];
        float h = e.Kind == EntityKind.Building ? v.Height * 0.5f : v.Height * 0.45f;
        return _match.Camera.Camera.UnprojectPosition(v.Root.Position + new Vector3(0, h, 0));
    }

    private (int X, int Y) FreeSpot(Entity hq, int size)
    {
        for (int r = 5; r < 12; r++)
            for (int dy = 0; dy <= r; dy++)
                for (int dx = 0; dx <= r; dx++)
                {
                    int x = hq.TileX + dx, y = hq.TileY + dy + 2;
                    if (Sim.Map.CanPlace(x - 1, y - 1, size + 2) && _match.World.Fog.IsExplored(x, y)) return (x, y);
                }
        return (hq.TileX + 6, hq.TileY + 6);
    }

    private void Check(bool ok, string what)
    {
        _checks++;
        GD.Print($"{(ok ? "  ok " : "  ÉCHEC ")} {what}");
        if (!ok) _failures.Add(what);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Commands run on the next simulation tick, not the next frame.</summary>
    private async Task Ticks(int n)
    {
        int target = Sim.Tick + n;
        while (Sim.Tick < target) await Frames(1);
    }

    private static void Send(InputEvent e) => Input.ParseInputEvent(e);

    private static void Move(Vector2 p) => Send(new InputEventMouseMotion { Position = p, GlobalPosition = p });

    private static void Press(Vector2 p, MouseButton button = MouseButton.Left, bool shift = false)
    {
        Move(p);
        Send(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = button, Pressed = true, ShiftPressed = shift });
    }

    private static void Release(Vector2 p, MouseButton button = MouseButton.Left, bool shift = false) =>
        Send(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = button, Pressed = false, ShiftPressed = shift });

    private static void Click(Vector2 p, bool shift = false)
    {
        Press(p, MouseButton.Left, shift);
        Release(p, MouseButton.Left, shift);
    }

    private static void RightClick(Vector2 p)
    {
        Press(p, MouseButton.Right);
        Release(p, MouseButton.Right);
    }

    private static void Key(Godot.Key key, bool ctrl = false)
    {
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true, CtrlPressed = ctrl });
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false, CtrlPressed = ctrl });
    }
}
