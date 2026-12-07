using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Plays the controls through synthetic mouse and keyboard events (--selftest), checks the resulting
/// selection and simulation state, prints a report, saves screenshots and quits. Lets the client be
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

    /// <summary>Canvas (1600 x 900 virtual) to window pixels: synthetic events are read in window pixels, like a real mouse.</summary>
    private static Transform2D _toWindow = Transform2D.Identity;

    public override void _Ready()
    {
        _toWindow = GetViewport().GetFinalTransform();
        _ = Run();
    }

    private PlayerInput In => _match.PlayerInput;
    private Kardashev.Sim.Simulation Sim => _match.Sim;
    private Hud Hud => _match.Hud;

    private async Task Run()
    {
        await Frames(30);
        var workers = Own(e => e.Kind == EntityKind.Unit).ToList();
        var hq = Own(e => e.Kind == EntityKind.Building).First();

        await Selection(workers);
        await Groups(workers);

        // A resource in plain view (not under the HUD): the ore field east of the HQ.
        float hudTop = GetViewport().GetVisibleRect().Size.Y - Hud.BottomHeight - 30;
        var node = Sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && Screen(e).Y < hudTop && Screen(e).Y > 60)
            .OrderBy(e => (e.Position - hq.Position).LengthSquared().Raw).First();
        Key(Godot.Key.Key1);
        await Frames(2);
        RightClick(Screen(node));
        await Ticks(3);
        Check(workers.Count(w => w.Order == OrderKind.Gather) >= 4, "clic droit sur une ressource : les ouvriers récoltent");

        var walker = await OrderQueue(workers[4], hq);
        await IdleWorkers(walker);
        await Construction(workers, hq);
        await UnitCommands(workers[1], hq);
        await Production(hq, node);
        await CameraAndTime(workers[4], hq);

        // Leave the HQ selected with its queue: that is the main screenshot.
        Key(Godot.Key.H);
        Move(new Vector2(700, 300));
        await Frames(40);
        string report = $"AUTOTEST {_checks - _failures.Count}/{_checks} OK" + (_failures.Count > 0 ? "\nÉCHECS :\n - " + string.Join("\n - ", _failures) : "");
        GD.Print(report);
        Save(_screenshot);
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private async Task Selection(List<Entity> workers)
    {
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

        await Frames(12); // past the double-click window
        Click(Screen(workers[2]), ctrl: true);
        await Frames(3);
        Check(In.Selection.Count == workers.Count, $"Ctrl + clic : tous les ouvriers de la carte ({In.Selection.Count})");
        Key(Godot.Key.Escape);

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
        Save(Shot("ouvriers"));
    }

    private async Task Groups(List<Entity> workers)
    {
        Key(Godot.Key.Key1, ctrl: true);
        Key(Godot.Key.Escape);
        await Frames(2);
        Key(Godot.Key.Key1);
        await Frames(2);
        Check(In.Selection.Count == workers.Count, "Ctrl + 1 puis 1 : rappelle le groupe");

        Click(Screen(workers[0]));
        await Frames(2);
        Key(Godot.Key.Key2, ctrl: true);
        await Frames(12);
        Click(Screen(workers[1]));
        await Frames(2);
        Key(Godot.Key.Key2, shift: true);
        await Frames(2);
        Check(In.Groups.TryGetValue(2, out var g2) && g2.Count == 2 && In.Selection.Count == 2, "Maj + 2 : ajoute la sélection au groupe 2");

        Key(Godot.Key.Escape);
        _match.Camera.LookAtPoint(_match.Camera.Focus + new Vector3(14, 0, 8));
        var before = _match.Camera.Focus;
        Key(Godot.Key.Key2);
        Key(Godot.Key.Key2);
        await Frames(2);
        Check(_match.Camera.Focus.DistanceTo(before) > 4f, "2 deux fois : centre la caméra sur le groupe");
        Key(Godot.Key.Backspace);
        await Frames(2);
        Check(_match.Camera.Focus.DistanceTo(before) < 0.5f, "Retour arrière : revient à la vue précédente");
        Key(Godot.Key.H);
        await Frames(2);
    }

    /// <summary>Returns the worker that got the orders (the click may pick a neighbour in the crowd).</summary>
    private async Task<Entity> OrderQueue(Entity w, Entity hq)
    {
        Click(Screen(w));
        await Frames(2);
        w = Sim.Get(In.Selection.FirstOrDefault()) ?? w;
        var origin = Screen(hq);
        var p1 = origin + new Vector2(-260, 40);
        var p2 = origin + new Vector2(-220, 170);
        var p3 = origin + new Vector2(-60, 200);
        RightClick(p1);
        RightClick(p2, shift: true);
        RightClick(p3, shift: true);
        await Ticks(2);
        Check(w.Order == OrderKind.Move && w.OrderQueue.Count == 2, $"Maj + clic droit : points de passage en file ({w.Order}, {w.OrderQueue.Count} en file)");
        Move(origin + new Vector2(160, 160));
        await Frames(25);
        Save(Shot("file-ordres"));

        Key(CommandGrid.PhysicalKeys[CommandGrid.StopSlot]);
        await Ticks(2);
        Check(w.Order == OrderKind.Idle && w.OrderQueue.Count == 0, "Stop (touche de grille) : arrête et vide la file");
        return w;
    }

    private async Task IdleWorkers(Entity idle)
    {
        Key(Godot.Key.Escape);
        await Frames(3);
        Check(Hud.IdleWorkersShown == 1, $"compteur d'ouvriers inactifs ({Hud.IdleWorkersShown})");
        Key(Godot.Key.Period);
        await Frames(2);
        Check(In.Selection.SequenceEqual(new[] { idle.Id }), "point : sélectionne l'ouvrier inactif");
        Key(Godot.Key.Escape);
        await Frames(2);
        var btn = Hud.IdleWorkersButton;
        Click(btn.GetGlobalRect().GetCenter());
        await Frames(3);
        Check(In.Selection.SequenceEqual(new[] { idle.Id }), "clic sur le compteur : sélectionne l'ouvrier inactif");
    }

    private async Task Construction(List<Entity> workers, Entity hq)
    {
        Click(Screen(workers[2]));
        await Frames(3);
        var housing = Hud.Buttons.FirstOrDefault(b => b.Slot == 0);
        Check(housing != null && housing.GetIndex() == 0, "grille : le logement est sur la première touche");
        Save(Shot("grille"));
        Key(CommandGrid.PhysicalKeys[0]);
        await Frames(2);
        Check(In.Mode == InputMode.Build, $"{CommandGrid.Label(0)} : mode construction (logement)");
        var spot = FreeSpot(hq, 2);
        var spotScreen = Ground(spot.X + 1, spot.Y + 1);
        Move(spotScreen);
        await Frames(10);
        Save(Shot("placement"));
        Click(spotScreen);
        await Ticks(2);
        var firstSite = Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == "housing").FirstOrDefault();
        Check(firstSite != null && In.Mode == InputMode.Normal, "clic : pose le chantier du logement");

        // Shift: two sites in a row for the same worker.
        var w = workers[4];
        Click(Screen(w));
        await Frames(2);
        w = Sim.Get(In.Selection.FirstOrDefault()) ?? w;
        Key(CommandGrid.PhysicalKeys[0]);
        await Frames(2);
        int sitesBefore = Own(e => e.Kind == EntityKind.Building && !e.IsComplete).Count();
        for (int i = 0; i < 2; i++)
        {
            var s = FreeSpot(hq, 2);
            var at = Ground(s.X + 1, s.Y + 1);
            Move(at);
            await Frames(3);
            Click(at, shift: true);
            await Ticks(2);
        }
        int sites = Own(e => e.Kind == EntityKind.Building && !e.IsComplete).Count() - sitesBefore;
        Check(sites == 2 && In.Mode == InputMode.Build && w.OrderQueue.Count == 1, $"Maj + pose : deux chantiers enchaînés ({sites}, file {w.OrderQueue.Count})");
        Move(Screen(hq) + new Vector2(150, 120));
        await Frames(20);
        Save(Shot("chantiers"));
        Key(Godot.Key.Escape);
        await Frames(2);

        if (firstSite != null)
        {
            Click(Screen(workers[3]));
            await Frames(2);
            var helper = Sim.Get(In.Selection.FirstOrDefault()) ?? workers[3];
            RightClick(Screen(firstSite));
            await Ticks(2);
            Check(helper.Order == OrderKind.Build && helper.TargetId == firstSite.Id, "clic droit sur un chantier : l'ouvrier aide à construire");
        }
    }

    private async Task UnitCommands(Entity w, Entity hq)
    {
        Click(Screen(w));
        await Frames(2);
        w = Sim.Get(In.Selection.FirstOrDefault()) ?? w;
        Key(CommandGrid.PhysicalKeys[CommandGrid.AttackMoveSlot]);
        await Frames(2);
        Check(In.Mode == InputMode.AttackMove, $"{CommandGrid.Label(CommandGrid.AttackMoveSlot)} : mode attaque-déplacement");
        var target = Screen(hq) + new Vector2(-200, 120);
        Click(target);
        await Ticks(2);
        Check(w.Order == OrderKind.AttackMove, "clic : ordre d'attaque-déplacement");
        Key(Godot.Key.P);
        await Frames(2);
        Check(In.Mode == InputMode.Patrol, "P : mode patrouille");
        Click(target + new Vector2(-40, 60));
        await Ticks(2);
        Check(w.Order == OrderKind.Patrol, "clic : ordre de patrouille");
    }

    private async Task Production(Entity hq, Entity ore)
    {
        Key(Godot.Key.Escape);
        Key(Godot.Key.H);
        await Frames(3);
        Check(In.Selection.SequenceEqual(new[] { hq.Id }), "H : sélectionne le Centre de gouvernement");
        Key(CommandGrid.PhysicalKeys[0]);
        Key(CommandGrid.PhysicalKeys[0]);
        await Ticks(2);
        Check(hq.ProductionQueue.Count == 2, $"{CommandGrid.Label(0)} : met deux ouvriers en production ({hq.ProductionQueue.Count})");
        Key(CommandGrid.PhysicalKeys[0], shift: true);
        await Ticks(2);
        Check(hq.ProductionQueue.Count == 5, $"Maj + {CommandGrid.Label(0)} : file remplie d'un coup ({hq.ProductionQueue.Count})");
        await Frames(4);
        var food = Sim.Players[MatchScene.LocalPlayer].Food;
        var slot = FindButton(Hud, b => b.TooltipText.Contains("annuler (remboursé)"), 2);
        if (slot != null) Click(slot.GetGlobalRect().GetCenter());
        await Ticks(2);
        Check(hq.ProductionQueue.Count == 4 && Sim.Players[MatchScene.LocalPlayer].Food > food, $"clic sur le 3e de la file : annulé et remboursé ({hq.ProductionQueue.Count})");

        RightClick(Screen(ore));
        await Ticks(2);
        Check(hq.RallyPoint is { } r && r.TileX == ore.TileX && r.TileY == ore.TileY, "clic droit sur une ressource : point de ralliement dessus");
        Move(Screen(hq) + new Vector2(60, -40));
        await Frames(30);
        Save(_screenshot.Replace(".png", "-production.png"));

        int known = Sim.Entities.Count == 0 ? 0 : Sim.Entities.Max(e => e.Id);
        _match.Driver.Speed = 12;
        Entity? fresh = null;
        for (int i = 0; i < 600 && fresh == null; i++)
        {
            await Frames(1);
            fresh = Own(e => e.Kind == EntityKind.Unit && e.Id > known).FirstOrDefault();
        }
        await Ticks(2);
        _match.Driver.Speed = 1;
        Check(fresh is { Order: OrderKind.Gather }, $"ouvrier formé : va récolter la ressource du ralliement ({fresh?.Order})");

        Key(Godot.Key.Escape);
        Key(Godot.Key.Tab);
        await Frames(2);
        Check(In.Selection.SequenceEqual(new[] { hq.Id }), "Tab : bâtiment de production suivant");
    }

    private async Task CameraAndTime(Entity w, Entity hq)
    {
        Key(Godot.Key.F3);
        await Frames(2);
        int tick = Sim.Tick;
        await Frames(15);
        Check(_match.Driver.Paused && Sim.Tick == tick && Hud.PauseBannerVisible, "F3 : pause (la simulation ne bouge plus)");
        Save(Shot("pause"));
        Key(Godot.Key.F3);
        await Frames(5);
        Check(!_match.Driver.Paused && Sim.Tick > tick, "F3 : reprise");

        Key(Godot.Key.Equal);
        await Frames(2);
        Check(System.Math.Abs(_match.Driver.Speed - 1.5) < 1e-6, $"+ : accélère ({_match.Driver.Speed})");
        Key(Godot.Key.Minus);
        await Frames(2);
        Check(System.Math.Abs(_match.Driver.Speed - 1) < 1e-6, "- : ralentit");

        var home = SimBridge.ToWorld(hq.Position);
        var far = home + (new Vector3(Sim.Map.Width / 2f, 0, Sim.Map.Height / 2f) - home) * 0.5f;
        Hud.RaiseAlert(far);
        await Frames(2);
        Check(Hud.MinimapControl.ActivePings > 0, "alerte : signal sur la minicarte");
        Key(Godot.Key.Home);
        await Frames(2);
        Check(new Vector2(_match.Camera.Focus.X - far.X, _match.Camera.Focus.Z - far.Z).Length() < 2f, "Origine : la caméra saute à l'alerte");
        Key(Godot.Key.Backspace);
        await Frames(2);

        Click(Screen(w));
        await Frames(2);
        w = Sim.Get(In.Selection.FirstOrDefault()) ?? w;
        var mini = Hud.MinimapControl;
        float scale = Mathf.Min(mini.Size.X / Sim.Map.Width, mini.Size.Y / Sim.Map.Height);
        var dest = new Vector2(hq.TileX - 3, hq.TileY + 9);
        RightClick(mini.GetGlobalRect().Position + dest * scale);
        await Ticks(2);
        Check(w.Order == OrderKind.Move && (w.TargetPos.TileX - (int)dest.X) is >= -1 and <= 1, "clic droit sur la minicarte : déplacement");

        var focus = _match.Camera.Focus;
        var m0 = _toWindow * new Vector2(800, 380);
        var m1 = _toWindow * new Vector2(680, 380);
        Send(new InputEventMouseButton { Position = m0, GlobalPosition = m0, ButtonIndex = MouseButton.Middle, Pressed = true });
        Send(new InputEventMouseMotion { Position = m1, GlobalPosition = m1, Relative = m1 - m0, ButtonMask = MouseButtonMask.Middle });
        await Frames(1);
        Send(new InputEventMouseButton { Position = m1, GlobalPosition = m1, ButtonIndex = MouseButton.Middle, Pressed = false });
        await Frames(2);
        Check(_match.Camera.Focus.X > focus.X + 2f, "clic molette glissé : fait défiler la carte");

        await Tooltips(w);

        Key(Godot.Key.F1);
        await Frames(10);
        Check(Hud.HelpVisible, "F1 : aide des raccourcis");
        Save(Shot("aide"));
        Key(Godot.Key.F1);
        await Frames(2);
        Check(!Hud.HelpVisible, "F1 : referme l'aide");
    }

    /// <summary>Hover texts: the credits breakdown in the top bar and the fusion plant's build button.</summary>
    private async Task Tooltips(Entity worker)
    {
        await Frames(35); // tooltips refresh twice a second
        var credits = FindControl(Hud, c => c.TooltipText.StartsWith("Crédits"));
        Check(credits != null && credits.TooltipText.Contains("Impôt de base") && credits.TooltipText.Contains("Centres d'affaires")
              && credits.TooltipText.Contains("Fiscalité") && credits.TooltipText.Contains("Combustible"), "infobulle Crédits : sources, décret et combustible");
        Check(FindControl(Hud, c => c.TooltipText.StartsWith("Nourriture")) != null && FindControl(Hud, c => c.TooltipText.StartsWith("Énergie")) != null,
              "infobulles des autres ressources");
        if (credits != null)
        {
            var at = credits.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("infobulle-credits"));
        }

        Click(Screen(worker));
        await Frames(3);
        var fusion = Hud.Buttons.FirstOrDefault(b => b.Slot == Kardashev.Client.Ui.CommandGrid.SlotOf["fusion"]);
        Check(fusion != null && fusion.TooltipText.Contains("Centrale à fusion") && fusion.TooltipText.Contains("Fusion compacte") && fusion.Disabled,
              "bouton de la centrale à fusion : nom, prérequis technologique, grisé");
        if (fusion != null)
        {
            var at = fusion.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("infobulle-fusion"));
            Move(new Vector2(700, 300));
        }
    }

    private static Control? FindControl(Node root, System.Func<Control, bool> match)
    {
        if (root is Control c && match(c)) return c;
        foreach (var child in root.GetChildren())
            if (FindControl(child, match) is { } found) return found;
        return null;
    }

    private static Button? FindButton(Node root, System.Func<Button, bool> match, int index)
    {
        var found = new List<Button>();
        void Walk(Node n)
        {
            if (n is Button b && match(b)) found.Add(b);
            foreach (var c in n.GetChildren()) Walk(c);
        }
        Walk(root);
        return index < found.Count ? found[index] : null;
    }

    private string Shot(string name) => _screenshot.Replace(".png", $"-{name}.png");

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

    private Vector2 Ground(float x, float z) => _match.Camera.Camera.UnprojectPosition(new Vector3(x, 0, z));

    private (int X, int Y) FreeSpot(Entity hq, int size)
    {
        float hudTop = GetViewport().GetVisibleRect().Size.Y - Hud.BottomHeight - 40;
        for (int r = 5; r < 14; r++)
            for (int dy = 0; dy <= r; dy++)
                for (int dx = 0; dx <= r; dx++)
                {
                    int x = hq.TileX + dx, y = hq.TileY + dy + 2;
                    if (Sim.Map.CanPlace(x - 1, y - 1, size + 2) && _match.World.Fog.IsExplored(x, y) && _match.World.Fog.IsExplored(x + size, y + size)
                        && Ground(x + 1, y + 1).Y < hudTop)
                        return (x, y);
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

    private static void Move(Vector2 p)
    {
        p = _toWindow * p;
        Send(new InputEventMouseMotion { Position = p, GlobalPosition = p });
    }

    private static void Press(Vector2 p, MouseButton button = MouseButton.Left, bool shift = false, bool ctrl = false)
    {
        Move(p);
        p = _toWindow * p;
        Send(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = button, Pressed = true, ShiftPressed = shift, CtrlPressed = ctrl });
    }

    private static void Release(Vector2 p, MouseButton button = MouseButton.Left, bool shift = false, bool ctrl = false)
    {
        p = _toWindow * p;
        Send(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = button, Pressed = false, ShiftPressed = shift, CtrlPressed = ctrl });
    }

    private static void Click(Vector2 p, bool shift = false, bool ctrl = false)
    {
        Press(p, MouseButton.Left, shift, ctrl);
        Release(p, MouseButton.Left, shift, ctrl);
    }

    private static void RightClick(Vector2 p, bool shift = false)
    {
        Press(p, MouseButton.Right, shift);
        Release(p, MouseButton.Right, shift);
    }

    /// <summary>A key press. Letters are sent by physical position, like a real keyboard does.</summary>
    private static void Key(Godot.Key key, bool ctrl = false, bool shift = false)
    {
        var logical = CommandGrid.IsSlotKey(key) ? DisplayServer.KeyboardGetKeycodeFromPhysical(key) : key;
        if (logical == Godot.Key.None) logical = key;
        Send(new InputEventKey { Keycode = logical, PhysicalKeycode = key, Pressed = true, CtrlPressed = ctrl, ShiftPressed = shift });
        Send(new InputEventKey { Keycode = logical, PhysicalKeycode = key, Pressed = false, CtrlPressed = ctrl, ShiftPressed = shift });
    }
}
