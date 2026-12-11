using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Game;

/// <summary>
/// The minimap's buttons: each display mode keeps what it should, the colour scheme switches, the allied signal is
/// dropped on the ground and on the minimap, travels as a command, and expires; nothing bites into the minimap; and
/// captures of every mode, of a signal and of the scenery past the map edge.
/// </summary>
public sealed partial class SelfTest
{
    private async Task MinimapTools()
    {
        var bar = Hud.MinimapButtons;
        var mini = Hud.MinimapControl;
        MinimapLayout(bar, mini);

        // The whole map revealed, for captures that show every kind of mark.
        Reveal(true);
        string[] names = ["tout", "militaire", "economie", "terrain"];
        for (int i = 0; i < 4; i++)
        {
            Click(bar.ModeButtons[i].GetGlobalRect().GetCenter());
            await Frames(3);
            var mode = (MinimapMode)i;
            var d = mini.LastDrawn;
            bool filtered = mode switch
            {
                MinimapMode.All => d.Drawn > 0 && d.Drawn > d.Economy && d.Drawn >= d.Military,
                MinimapMode.Military => d.Drawn == d.Military,
                MinimapMode.Economy => d.Drawn == d.Economy && d.Drawn > 0,
                _ => d.Drawn == 0,
            };
            Check(mini.Filter.Mode == mode && bar.ModeButtons[i].ButtonPressed && filtered,
                  $"minicarte, bouton {names[i]} : le mode filtre ({d.Drawn} dessinés, {d.Military} militaires, {d.Economy} économiques)");
            SaveCrop($"minicarte-{names[i]}", MinimapArea(bar, mini));
        }
        AltKey(Godot.Key.Key2);
        await Frames(3);
        Check(mini.Filter.Mode == MinimapMode.Military && bar.ModeButtons[1].ButtonPressed, "Alt + 2 : minicarte militaire, son bouton s'allume");
        Key(Godot.Key.Escape);
        await Frames(2);
        AltKey(Godot.Key.Key1);
        await Frames(2);
        Check(mini.Filter.Mode == MinimapMode.All && In.Selection.Count == 0, "Alt + 1 : retour à tout, sans rappeler le groupe 1");

        Click(bar.ColorsButton.GetGlobalRect().GetCenter());
        await Frames(3);
        const int foe = 1;
        bool relations = mini.Filter.Relations && mini.Filter.ColorOf(MatchScene.LocalPlayer, MatchScene.LocalPlayer) == MinimapFilter.Me
                         && mini.Filter.ColorOf(foe, MatchScene.LocalPlayer) == MinimapFilter.Enemy;
        Check(relations, "bouton couleurs : moi en vert, l'ennemi en rouge");
        SaveCrop("minicarte-relations", MinimapArea(bar, mini));
        Reveal(false);
        AltKey(Godot.Key.C);
        await Frames(2);
        Check(!mini.Filter.Relations && mini.Filter.ColorOf(foe, MatchScene.LocalPlayer) == Render.Palette.TeamColor(foe), "Alt + C : retour aux couleurs des joueurs");

        await SignalChecks(bar, mini);
        await EdgeShots();
    }

    /// <summary>
    /// On another map: each mode filters there too (the choice holds across maps), and a signal lands on the map shown,
    /// on its minimap. The fog stays as it is: lifting it would leave enemies remembered for the checks that follow.
    /// </summary>
    private async Task MinimapOnThisMap(string name)
    {
        var bar = Hud.MinimapButtons;
        var mini = Hud.MinimapControl;
        var seen = new System.Collections.Generic.List<string>();
        bool ok = true;
        var all = mini.LastDrawn;
        for (int i = 0; i < 4; i++)
        {
            bar.SetMode((MinimapMode)i);
            await Frames(2);
            var d = mini.LastDrawn;
            if (i == 0) all = d;
            // Military and economy draw exactly what "all" counted of their role (a moving unit can change by one).
            ok &= (MinimapMode)i switch
            {
                MinimapMode.All => d.Drawn > 0 && d.Drawn >= d.Military && d.Drawn >= d.Economy,
                MinimapMode.Military => d.Drawn == d.Military && System.Math.Abs(d.Drawn - all.Military) <= 1,
                MinimapMode.Economy => d.Drawn == d.Economy && System.Math.Abs(d.Drawn - all.Economy) <= 1,
                _ => d.Drawn == 0,
            };
            seen.Add($"{d.Drawn}/{d.Military}/{d.Economy}");
        }
        bar.SetMode(MinimapMode.All);
        var signals = Hud.Signals;
        signals.Place(_match.Camera.Focus);
        await Frames(2);
        var last = signals.Active.LastOrDefault();
        Check(ok && last.Theatre == _match.Views.Current && last.At.DistanceTo(new Vector3(_match.Camera.Focus.X, 0, _match.Camera.Focus.Z)) < 1f,
              $"{name} : les quatre modes de la minicarte filtrent ({string.Join(", ", seen)}), un signal se pose sur cette carte");
    }

    /// <summary>The buttons sit beside the minimap, inside its panel, and no other control of the interface covers it.</summary>
    private void MinimapLayout(MinimapBar bar, Minimap mini)
    {
        var map = mini.GetGlobalRect();
        var panel = (Control)mini.GetParent().GetParent();
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        var buttons = bar.ModeButtons.Append(bar.ColorsButton).Append(bar.SignalButton).ToList();
        bool beside = buttons.All(b => !b.GetGlobalRect().Intersects(map) && panel.GetGlobalRect().Encloses(b.GetGlobalRect()) && screen.Encloses(b.GetGlobalRect()));
        var covering = FindControls(Hud, c => c.IsVisibleInTree() && c.MouseFilter != Control.MouseFilterEnum.Ignore && c != mini
                                              && !panel.IsAncestorOf(c) && c != panel && c.GetGlobalRect().Intersects(map.Grow(-1)))
            .Select(c => $"{c.GetType().Name} {c.GetGlobalRect()}").ToList();
        Check(beside && covering.Count == 0 && Mathf.Abs(map.Size.X - map.Size.Y) < 1 && screen.Encloses(map),
              $"minicarte carrée, {buttons.Count} boutons à côté sans la mordre, rien d'autre dessus ({screen.Size.X:0} x {screen.Size.Y:0})"
              + (covering.Count > 0 ? " - " + string.Join(" ; ", covering) : ""));
    }

    private async Task SignalChecks(MinimapBar bar, Minimap mini)
    {
        var signals = Hud.Signals;
        int submitted = 0;
        void Count(int tick, System.Collections.Generic.IReadOnlyList<Command> cmds) => submitted += cmds.Count(c => c.Type == CommandType.Signal && c.Player == MatchScene.LocalPlayer);
        _match.Driver.TickExecuted += Count;

        Key(Godot.Key.Escape);
        await Frames(2);
        Click(bar.SignalButton.GetGlobalRect().GetCenter());
        await Frames(2);
        Check(signals.Armed && bar.SignalButton.ButtonPressed, "bouton signal : arme le prochain clic");
        var spot = new Vector2(760, 330);
        var ground = _match.Camera.GroundPoint(spot) ?? Vector3.Zero;
        Click(spot);
        await Frames(2);
        var placed = signals.Active.LastOrDefault();
        Check(!signals.Armed && !bar.SignalButton.ButtonPressed && signals.Active.Count == 1 && placed.At.DistanceTo(ground) < 1f && In.Selection.Count == 0,
              $"signal : posé sous le clic sur le terrain, sans sélectionner ({signals.Active.Count} actif)");
        await Frames(20);
        Save(Shot("signal"));
        SaveCrop("signal-minicarte", MinimapArea(bar, mini));

        // Alt + click on the minimap: a second spot, which replaces the first (one signal per player and map).
        // Past the minimum interval between two signals, which a frame count does not guarantee without a window.
        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        var mapPoint = new Vector2(30, 40);
        var onMini = mini.GetGlobalRect().Position + mapPoint * (mini.Size.X / Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width);
        Move(onMini);
        var at = _toWindow * onMini;
        Send(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true, AltPressed = true });
        Send(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false, AltPressed = true });
        await Ticks(2);
        var second = signals.Active.LastOrDefault();
        Check(signals.Active.Count == 1 && new Vector2(second.At.X - mapPoint.X, second.At.Z - mapPoint.Y).Length() < 1.5f && !mini.Dragging,
              $"Alt + clic sur la minicarte : signal à cet endroit, il remplace le précédent, la caméra ne suit pas ({second.At})");
        Check(submitted >= 1, $"signal : envoyé comme ordre aux autres machines ({submitted} ordres Signal exécutés)");

        // An enemy's signal is not shown.
        int received = signals.Received;
        _match.Driver.Submit(Command.Signal(1, Kardashev.Sim.Simulation.Ground, SimBridge.ToFix(new Vector3(40, 0, 40))));
        await Ticks(3);
        Check(signals.Received == received, "signal d'un ennemi : ignoré");

        await ToSignal(GetTree().CreateTimer(AllySignals.Seconds + 0.3), SceneTreeTimer.SignalName.Timeout);
        await Frames(2);
        Check(signals.Active.Count == 0, $"signal : disparaît après {AllySignals.Seconds:0} s");
        _match.Driver.TickExecuted -= Count;
    }

    /// <summary>The scenery past the map edge, seen from above (widest zoom) and at a slant (closer), fog lifted for the shot.</summary>
    private async Task EdgeShots()
    {
        var cam = _match.Camera;
        var map = Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map;
        var before = (cam.Focus, cam.Distance);
        Move(new Vector2(800, 300));
        // First as the player sees it now, fog included: past the explored stretches only.
        cam.LookAtPoint(new Vector3(4, 0, 6));
        cam.SetZoom(cam.MaxDistance);
        await Frames(10);
        Save(Shot("bords-brouillard"));
        Reveal(true);
        (string Name, Vector3 At, float Zoom)[] views =
        [
            ("bords-coin-haut", new Vector3(4, 0, 6), cam.MaxDistance),
            ("bords-nord-biais", new Vector3(map.Width / 2f, 0, 10), 30f),
            ("bords-ouest-biais", new Vector3(4, 0, map.Height / 2f), 30f),
            ("bords-sud-haut", new Vector3(map.Width * 0.7f, 0, map.Height + 2), cam.MaxDistance),
        ];
        foreach (var (name, at, zoom) in views)
        {
            cam.LookAtPoint(at);
            cam.SetZoom(zoom);
            await Frames(8);
            Save(Shot(name));
        }
        Reveal(false);
        cam.LookAtPoint(before.Focus);
        cam.SetZoom(before.Distance);
        await Frames(3);
    }

    private void Reveal(bool on)
    {
        _match.World.Fog.Disabled = on;
        _match.World.Fog.Refresh();
    }

    private static Rect2 MinimapArea(MinimapBar bar, Minimap mini) => mini.GetGlobalRect().Merge(bar.GetGlobalRect()).Grow(8);

    /// <summary>A part of the screen, for a close look at a small control.</summary>
    private void SaveCrop(string name, Rect2 canvas)
    {
        string full = System.IO.Path.GetFullPath(Shot(name));
        if (NoWindow.Capture(GetViewport(), full) is not { } img) return;
        var a = _toWindow * canvas.Position;
        var b = _toWindow * canvas.End;
        var rect = new Rect2I((int)a.X, (int)a.Y, (int)(b.X - a.X), (int)(b.Y - a.Y)).Intersection(new Rect2I(0, 0, img.GetWidth(), img.GetHeight()));
        img.GetRegion(rect).SavePng(full);
        GD.Print($"capture : {full}");
    }

    private static void AltKey(Godot.Key key)
    {
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true, AltPressed = true });
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false, AltPressed = true });
    }
}
