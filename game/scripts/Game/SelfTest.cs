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
    private MatchScene _match;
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

    private readonly SelfTestIsolation _isolation = new();
    private SceneTreeTimer _settled = null!;

    public override void _Ready()
    {
        _toWindow = GetViewport().GetFinalTransform();
        // From the first frame: while the window still has the focus, the real pointer outside it would scroll the map.
        _match.Camera.EdgeScroll = false;
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, _isolation);
        // BackgroundRun hands the focus back 0.6 s after launch: the checks start once that is over.
        _settled = GetTree().CreateTimer(1.0);
        _ = Run();
    }

    private PlayerInput In => _match.PlayerInput;
    private Kardashev.Sim.Simulation Sim => _match.Sim;
    private Hud Hud => _match.Hud;

    private async Task Run()
    {
        await Frames(30);
        if (_settled.TimeLeft > 0) await ToSignal(_settled, SceneTreeTimer.SignalName.Timeout);
        // --selftest --theatre test: the map switch checks only.
        if (_match.Options.Theatre != null) { await Theatres(); Finish(); return; }
        TestArchive();
        // The real pointer must not drift the camera under the checks; EdgeScrolling() turns it back on for its own.
        _match.Camera.EdgeScroll = false;
        if (Wants(Age1)) await Age1Checks();
        if (Wants(Age1)) await DisasterChecks();
        if (Wants(Age1)) await DonationChecks();
        if (Wants(Age1)) await ObjectiveChecks();
        if (Wants(Age1)) await AiDriftChecks();
        await Theatres();
        Section(null);
        if (!_saved) Save(_screenshot);
        Finish();
    }

    private async Task Age1Checks()
    {
        Section(Age1);
        var workers = Own(e => e.Kind == EntityKind.Unit).ToList();
        var hq = Own(e => e.Kind == EntityKind.Building).First();

        await IdleButtonAtStart(workers);

        await Selection(workers);
        await Groups(workers);

        // A resource in plain view (not under the HUD), that a click on its centre picks (not its neighbour in a block of
        // metal), metal rather than a tree: four workers would fell a tree before the later checks click it again. Where the
        // metal lies depends on the seed's start kit.
        float hudTop = GetViewport().GetVisibleRect().Size.Y - Hud.BottomHeight - 30;
        float width = GetViewport().GetVisibleRect().Size.X;
        var node = Sim.Entities.Where(e => e.Kind == EntityKind.ResourceNode && Screen(e).Y < hudTop && Screen(e).Y > 60 && Screen(e).X > 40 && Screen(e).X < width - 40
                && In.EntityAt(Screen(e), skipUnits: true)?.Id == e.Id)
            .OrderBy(e => Sim.NodeDef(e).Key == "ore" ? 0 : 1).ThenBy(e => (e.Position - hq.Position).LengthSquared().Raw).First();
        Key(Godot.Key.Key1);
        await Frames(2);
        RightClick(await ScreenNow(node));
        await Ticks(3);
        Check(workers.Count(w => w.Order == OrderKind.Gather) >= 4, "clic droit sur une ressource : les ouvriers récoltent");
        await Workforce();

        var walker = await OrderQueue(workers[4], hq);
        await IdleWorkers(walker);
        await Construction(workers, hq);
        await UnitCommands(workers[1], hq);
        await Production(hq, node);
        await ProductionFeedback(hq);
        await PickingThroughOverlays(hq, node);
        await RepairFlow(workers[3]);
        await CameraAndTime(workers[4], hq);
        await Research(hq);
        await Government();
        await Spaceport(hq);
        await Upgrades(hq);
        await MissingInRed();
        OrderLinesClipped();
        await GroundUnits();
        await Stances();
        await Characters();
        await Architecture();
        await Readability(hq);
        await Recycling(hq);
        await Market();
        await AiProgramme(hq);
        await EdgeScrolling();
        await MinimapDrag(workers[0], hq);
        await MinimapTools();
        await ProductionLoopChecks(hq);
        await DeleteKey(workers[0]);
        // After every check that holds on to a worker: a sheltered worker comes out as a new unit.
        await Defenses(hq);
        await Walls(hq);
        await ArmyTiers(hq);
        await GuideButton();
        await MapPickerChecks();
        await MenuChecks();
        await NationPickerChecks();

        // Leave the HQ selected with its queues: that is the main screenshot.
        Key(Godot.Key.H);
        Move(new Vector2(700, 300));
        await Frames(40);
        LayoutCheck("en partie");
        Save(_screenshot);
        _saved = true;

        await QuickSaveRoundTrip();
        await SwitchToScenario("spatial");
        await RememberedRuins();
        await PlanetaryRace();
        await AudioChecks();
        await UpdateOffer();
        await Slowdowns();
        await SurplusChecks();
        await NationChecks();
    }

    private void Finish()
    {
        GD.Print($"entrées réelles ignorées : {_isolation.Report()}");
        string report = $"AUTOTEST {_checks - _failures.Count}/{_checks} OK{PartialNote}" + (_failures.Count > 0 ? "\nÉCHECS :\n - " + string.Join("\n - ", _failures) : "");
        GD.Print(report);
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private PlayerState Me => Sim.Players[MatchScene.LocalPlayer];

    private CommandButton? Slot(int slot) => Hud.Buttons.FirstOrDefault(b => b.Slot == slot);

    /// <summary>Research at the headquarters: key, greyed while running, a click on the queue cancels that one only.</summary>
    private async Task Research(Entity hq)
    {
        Key(Godot.Key.Escape);
        Key(Godot.Key.H);
        await Frames(3);
        var solar = Sim.Content.Techs["solar_learning"];
        var agro = Sim.Content.Techs["agroecology"];
        int solarSlot = CommandGrid.TechSlotOf[solar.Key], agroSlot = CommandGrid.TechSlotOf[agro.Key];
        var button = Slot(solarSlot);
        Check(button != null && !button.Disabled && button.CurrentTooltip.Contains(solar.Name) && button.CurrentTooltip.Contains("Vertueux") && button.CurrentTooltip.Contains("Durée : 45 s"),
              $"Centre de gouvernement : bouton de recherche « {solar.Name} » (nom, tag, durée)");
        Key(CommandGrid.PhysicalKeys[solarSlot]);
        await Ticks(2);
        await Frames(2);
        Check(hq.ResearchQueue.FirstOrDefault(-1) == solar.Index, $"{CommandGrid.Label(solarSlot)} : lance la recherche");
        button = Slot(solarSlot);
        Check(button != null && button.Disabled && button.CurrentTooltip.Contains("déjà en cours"), "bouton grisé pendant la recherche, raison en infobulle");
        Check(Slot(CommandGrid.CancelResearchSlot) != null, "bouton d'annulation de la recherche");

        Key(CommandGrid.PhysicalKeys[agroSlot]);
        await Ticks(2);
        await Frames(3);
        Check(hq.ResearchQueue.SequenceEqual(new[] { solar.Index, agro.Index }), "deuxième recherche en file");
        var credits = Me.Credits;
        var first = FindButton(Hud, b => b.TooltipText.StartsWith(solar.Name) && b.TooltipText.Contains("annuler"), 0);
        if (first != null) Click(first.GetGlobalRect().GetCenter());
        await Ticks(2);
        Check(hq.ResearchQueue.SequenceEqual(new[] { agro.Index }) && Me.Credits >= credits + Kardashev.Sim.Math.Fix.FromInt(Sim.TechCost(MatchScene.LocalPlayer, solar).Credits), $"clic sur la recherche en cours : annulée et remboursée, la suivante reste ({hq.ResearchQueue.Count})");
        Key(CommandGrid.PhysicalKeys[solarSlot]);
        await Frames(4);
        if (Slot(CommandGrid.TechSlotOf["fracking"]) is { } fracking)
        {
            var at = fracking.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        }
        Save(Shot("recherche"));
        Move(new Vector2(700, 300));
    }

    /// <summary>The Government panel: button and F4, a decree adopted by a click, its delay, Escape.</summary>
    private async Task Government()
    {
        Click(Hud.GovernmentButton.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(Hud.GovernmentVisible, "bouton Gouvernement : ouvre le panneau");
        int tax = Sim.Content.Decrees.IndexOf("tax");
        var progressive = Hud.Government.DecreeButtons[tax][1];
        Click(progressive.GetGlobalRect().GetCenter());
        await Ticks(2);
        await Frames(3);
        Check(Me.DecreeOption(tax) == 1, "clic sur Impôt progressif : décret adopté");
        Check(Hud.Government.DecreeButtons[tax][2].Disabled && Sim.DecreeCooldownRemaining(MatchScene.LocalPlayer, tax) > 0, "délai : les autres options de la Fiscalité sont grisées");
        Check(Hud.Government.HostButton.Visible && Hud.Government.HostButton.Disabled, "génie : bouton Accueillir grisé tant que la jauge n'est pas pleine");
        Move(new Vector2(800, 870));
        await Frames(10);
        LayoutCheck("Gouvernement ouvert");
        Save(Shot("gouvernement"));
        Key(Godot.Key.Escape);
        await Frames(2);
        Check(!Hud.GovernmentVisible, "Échap : ferme le Gouvernement");
        Key(Godot.Key.F4);
        await Frames(2);
        Check(Hud.GovernmentVisible, "F4 : ouvre le Gouvernement");
        Key(Godot.Key.F4);
        await Frames(2);
        Check(!Hud.GovernmentVisible && Hud.GuideShown is { } g && g.Text.Contains("Base militaire"), $"Prochaine étape : construire la Base militaire ({Hud.GuideShown?.Text})");
    }

    /// <summary>Builds the chain up to the spaceport (rich start), then checks the Planetary project button and the guide.</summary>
    private async Task Spaceport(Entity hq)
    {
        Key(Godot.Key.Escape);
        await Frames(2);
        _match.Driver.Speed = 20;
        foreach (var key in new[] { "barracks", "factory", "spaceport" })
        {
            var def = Sim.Content.Buildings[key];
            var builders = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).Select(e => e.Id).ToArray();
            var spot = OpenGround(hq, def.Size);
            _match.Driver.Submit(Kardashev.Sim.Commands.Command.Build(MatchScene.LocalPlayer, builders, def.Index, spot.X, spot.Y));
            await Until(() => Sim.HasCompletedBuilding(MatchScene.LocalPlayer, key), 3000, $"{def.Name} construit");
        }
        _match.Driver.Speed = 1;
        var port = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == "spaceport").FirstOrDefault();
        Check(port != null, "Centre spatial construit (départ riche)");
        if (port == null) return;
        In.Select(new[] { port.Id });
        In.CenterOnSelection();
        await Frames(4);
        var planet = Slot(CommandGrid.PlanetarySlot);
        string? blocker = Hud.PlanetaryButtonBlocker();
        Check(planet != null && planet.Disabled && blocker == "Lanceurs réutilisables requis" && planet.CurrentTooltip.Contains("✗ Lanceurs réutilisables"),
              $"Projet planétaire : grisé, bloqué par « {blocker} », checklist en infobulle");
        Check(Hud.GuideShown is { } g && g.Text.Contains("Lanceurs réutilisables") && g.Text.Contains("Centre spatial"), $"Prochaine étape : rechercher Lanceurs réutilisables ({Hud.GuideShown?.Text})");
        var launch = Slot(CommandGrid.TechSlotOf["launch"]);
        Check(launch != null && launch.CurrentTooltip.Contains("0/3") && launch.CurrentTooltip.Contains("Prochain lancement : 1/3 pour le Projet planétaire"), "Centre spatial : lancement de satellite, compteur 0/3, ce que le prochain apporte");
        if (planet != null)
        {
            var at = planet.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("projet-planetaire"));
        }
        int launchers = Sim.Content.Techs.IndexOf("reusable_launchers");
        Key(CommandGrid.PhysicalKeys[CommandGrid.TechSlotOf["reusable_launchers"]]);
        await Ticks(2);
        Check(port.ResearchQueue.FirstOrDefault(-1) == launchers, "Centre spatial : recherche Lanceurs réutilisables lancée");
        Move(new Vector2(700, 300));
        await Frames(10);
        Check(Hud.GuideShown is { } g2 && g2.Text.Contains("satellites"), $"Prochaine étape : pendant la recherche, les lancements ({Hud.GuideShown?.Text})");
        Key(Godot.Key.H);
        await Frames(3);
    }

    private async Task Selection(List<Entity> workers)
    {
        Click(await ScreenNow(workers[0]));
        await Frames(3);
        Check(In.Selection.SequenceEqual(new[] { workers[0].Id }), $"clic gauche : sélectionne un ouvrier ({Picked()})");

        Click(await ScreenNow(workers[1]), shift: true);
        await Frames(3);
        Check(In.Selection.Count == 2, $"Maj + clic : ajoute à la sélection ({Picked()})");

        // Both clicks in the same frame: the double-click window is real time, not frames.
        await PastDoubleClick();
        var first = await ScreenNow(workers[0]);
        Click(first);
        Click(first);
        await Frames(3);
        Check(In.Selection.Count == workers.Count, $"double-clic : tous les ouvriers à l'écran ({In.Selection.Count}/{workers.Count})");

        Key(Godot.Key.Escape);
        await Frames(2);
        Check(In.Selection.Count == 0, "Échap : vide la sélection");

        await PastDoubleClick();
        Click(await ScreenNow(workers[2]), ctrl: true);
        await Frames(3);
        Check(In.Selection.Count == workers.Count, $"Ctrl + clic : tous les ouvriers de la carte ({In.Selection.Count})");
        Key(Godot.Key.Escape);

        await FrameEnd();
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

        Click(await ScreenNow(workers[0]));
        await Frames(2);
        Key(Godot.Key.Key2, ctrl: true);
        await PastDoubleClick();
        Click(await ScreenNow(workers[1]));
        await Frames(2);
        Key(Godot.Key.Key2, shift: true);
        await Frames(2);
        Check(In.Groups.TryGetValue(2, out var g2) && g2.Count == 2 && In.Selection.Count == 2, $"Maj + 2 : ajoute la sélection au groupe 2 ({Picked()})");

        Key(Godot.Key.Escape);
        _match.Camera.LookAtPoint(_match.Camera.Focus + new Vector3(14, 0, 8));
        var before = _match.Camera.Focus;
        Key(Godot.Key.Key2);
        Key(Godot.Key.Key2);
        await Frames(2);
        Check(_match.Camera.Focus.DistanceTo(before) > 4f, "2 deux fois : centre la caméra sur le groupe");
        Key(Godot.Key.Backspace);
        Check(await Until(() => _match.Camera.Focus.DistanceTo(before) < 0.5f), "Retour arrière : revient à la vue précédente");
        Key(Godot.Key.H);
        await Frames(2);
    }

    /// <summary>Returns the worker that got the orders (the click may pick a neighbour in the crowd).</summary>
    private async Task<Entity> OrderQueue(Entity w, Entity hq)
    {
        Click(await ScreenNow(w));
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
        Click(await ScreenNow(workers[2]));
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
        Click(await ScreenNow(w));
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
            Click(await ScreenNow(workers[3]));
            await Frames(2);
            var helper = Sim.Get(In.Selection.FirstOrDefault()) ?? workers[3];
            RightClick(await ScreenNow(firstSite));
            await Ticks(2);
            Check(helper.Order == OrderKind.Build && helper.TargetId == firstSite.Id, "clic droit sur un chantier : l'ouvrier aide à construire");
        }
    }

    private async Task UnitCommands(Entity w, Entity hq)
    {
        Click(await ScreenNow(w));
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
        // At the end of the frame: a unit coming out during it would shift the queue under the click.
        await FrameEnd();
        var food = Sim.Players[MatchScene.LocalPlayer].Food;
        var slot = FindButton(Hud, b => !b.IsQueuedForDeletion() && b.TooltipText.Contains("annuler (remboursé)"), 2);
        if (slot != null) Click(slot.GetGlobalRect().GetCenter());
        await Ticks(2);
        Check(hq.ProductionQueue.Count == 4 && Sim.Players[MatchScene.LocalPlayer].Food > food, $"clic sur le 3e de la file : annulé et remboursé ({hq.ProductionQueue.Count})");

        RightClick(await ScreenNow(ore));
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
        var far = home + (new Vector3(Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width / 2f, 0, Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Height / 2f) - home) * 0.5f;
        Hud.RaiseAlert(far);
        await Frames(2);
        Check(Hud.MinimapControl.ActivePings > 0, "alerte : signal sur la minicarte");
        Key(Godot.Key.Home);
        await Frames(2);
        Check(new Vector2(_match.Camera.Focus.X - far.X, _match.Camera.Focus.Z - far.Z).Length() < 2f, "Origine : la caméra saute à l'alerte");
        Key(Godot.Key.Backspace);
        await Frames(2);

        Click(await ScreenNow(w));
        await Frames(2);
        w = Sim.Get(In.Selection.FirstOrDefault()) ?? w;
        var mini = Hud.MinimapControl;
        float scale = Mathf.Min(mini.Size.X / Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width, mini.Size.Y / Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Height);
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
        Check(await Until(() => _match.Camera.Focus.X > focus.X + 2f), "clic molette glissé : fait défiler la carte");

        await Tooltips(w);

        Key(Godot.Key.F1);
        await Frames(10);
        Check(Hud.HelpVisible, "F1 : aide des raccourcis");
        Check(!Hud.GuideCard.Visible, "aide ouverte : la carte Prochaine étape s'efface au lieu de dépasser dessous");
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

        Click(await ScreenNow(worker));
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
        if (NoWindow.Capture(GetViewport(), full) is not { } img) return;
        img.SavePng(full);
        GD.Print($"capture : {full}");
    }

    private IEnumerable<Entity> Own(System.Func<Entity, bool> filter) =>
        Sim.Entities.Where(e => e.Alive && e.Owner == MatchScene.LocalPlayer && filter(e));

    /// <summary>
    /// Where the entity's body is on screen. Its view may not exist yet when the render runs late (a busy machine):
    /// then its ground position, rather than a KeyNotFoundException that ends the whole part of the test.
    /// </summary>
    private Vector2 Screen(Entity e)
    {
        if (!_match.World.Visuals.TryGetValue(e.Id, out var v)) return _match.Camera.Camera.UnprojectPosition(SimBridge.ToWorld(e.Position));
        float h = e.Kind == EntityKind.Building ? v.Height * 0.5f : v.Height * 0.45f;
        return _match.Camera.Camera.UnprojectPosition(v.Root.Position + new Vector3(0, h, 0));
    }

    /// <summary>Waits until the view of this entity exists and is shown, so that a click on it lands on its body.</summary>
    private Task UntilShown(Entity e, string what) =>
        Until(() => _match.World.Visuals.TryGetValue(e.Id, out var v) && v.Root.Visible, 300, what);

    private Vector2 Ground(float x, float z) => _match.Camera.Camera.UnprojectPosition(new Vector3(x, 0, z));

    private (int X, int Y) FreeSpot(Entity hq, int size)
    {
        float hudTop = GetViewport().GetVisibleRect().Size.Y - Hud.BottomHeight - 40;
        for (int r = 5; r < 14; r++)
            for (int dy = 0; dy <= r; dy++)
                for (int dx = 0; dx <= r; dx++)
                {
                    int x = hq.TileX + dx, y = hq.TileY + dy + 2;
                    if (Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.CanPlace(x - 1, y - 1, size + 2) && _match.World.Fog.IsExplored(x, y) && _match.World.Fog.IsExplored(x + size, y + size)
                        && Ground(x + 1, y + 1).Y < hudTop)
                        return (x, y);
                }
        return (hq.TileX + 6, hq.TileY + 6);
    }

    /// <summary>
    /// From the "spatial" starting point, both players launch their satellites and race to the Planetary
    /// project with plain commands: the opponent's project must raise the red alert, ours the countdown,
    /// and ours, started first, must win the match.
    /// </summary>
    private async Task PlanetaryRace()
    {
        const int foe = 1;
        int me = MatchScene.LocalPlayer;
        _match.Driver.Speed = 30;
        var launchers = Sim.Content.Techs["reusable_launchers"];
        var launch = Sim.Content.Techs["launch"];
        foreach (int p in new[] { me, foe })
            if (Spaceport(p) is { } port)
                for (int i = 0; i < 3; i++) Submit(Kardashev.Sim.Commands.Command.Research(p, port.Id, launch.Index));
        var rules = Sim.Content.Rules;
        bool Ready(int p) => Sim.Players[p].Launches >= rules.RequiredLaunches && Sim.Players[p].HasTech(launchers.Index) && Sim.Players[p].EnergyProduced >= rules.RequiredMegawatts;
        await Until(() => Ready(me) && Ready(foe), 3000, "lancements, lanceurs et 400 MW des deux côtés");
        Check(Sim.Players[me].GeniusGauge.ToIntFloor() >= rules.GeniusGaugeMax && Sim.Players[foe].GeniusGauge.ToIntFloor() >= rules.GeniusGaugeMax, "scénario spatial : jauges de génie pleines");
        _match.Driver.Speed = 1;
        Check(Sim.PlanetaryBlocker(me) == "Un génie doit être accueilli", $"Projet planétaire : il ne manque plus que le génie ({Sim.PlanetaryBlocker(me)})");
        bool wasOpen = Hud.GovernmentVisible;
        Click(Hud.GovernmentButton.GetGlobalRect().GetCenter());
        Check(await Until(() => Hud.GovernmentVisible && !Hud.Government.HostButton.Disabled, 20),
              $"génie prêt : bouton Accueillir actif ({Hud.GovernmentVisible}, {Hud.Government.HostButton.TooltipText}, ouvert avant le clic : {wasOpen}, {Picked()})");
        // The panel has just appeared: its containers place the button during the frame, not at once.
        await Frames(2);
        await FrameEnd();
        Click(Hud.Government.HostButton.GetGlobalRect().GetCenter());
        Submit(Kardashev.Sim.Commands.Command.HostGenius(foe));
        await Ticks(2);
        Check(Sim.Players[me].GeniusHosted, $"clic sur Accueillir : le génie rejoint le pays ({Picked()})");
        Key(Godot.Key.F4);

        var ours = Spaceport(me);
        if (ours == null) { Check(false, "Centre spatial du joueur toujours debout"); return; }
        In.Select(new[] { ours.Id });
        await Frames(3);
        var planet = Slot(CommandGrid.PlanetarySlot);
        Check(planet != null && !planet.Disabled && Hud.GuideShown?.Text.Contains("Lancez le Projet planétaire") == true,
              $"Projet planétaire : bouton actif, la prochaine étape le dit ({Hud.GuideShown?.Text})");
        Key(CommandGrid.PhysicalKeys[CommandGrid.PlanetarySlot]);
        await Ticks(2);
        Check(Sim.Players[me].PlanetaryActive, "touche du Projet planétaire : projet lancé");
        await Ticks(60);
        if (Spaceport(foe) is { } theirs) Submit(Kardashev.Sim.Commands.Command.StartPlanetaryProject(foe, theirs.Id));
        await Ticks(3);
        await Frames(10);
        Check(Hud.CountdownsShown.Contains(me) && Hud.CountdownsShown.Contains(foe), $"comptes à rebours en haut : le nôtre et l'alerte adverse ({string.Join(",", Hud.CountdownsShown)})");
        In.CenterOnSelection();
        Move(new Vector2(700, 400));
        await Frames(20);
        LayoutCheck("compte à rebours");
        Save(Shot("compte-a-rebours"));

        _match.Driver.Speed = 30;
        await Until(() => Sim.IsOver, 6000, "fin de la partie");
        _match.Driver.Speed = 1;
        await Frames(20);
        Check(Sim.IsOver && Sim.Victory == Kardashev.Sim.VictoryKind.Planetary && Sim.WinningTeam == Me.Team, $"victoire planétaire ({Sim.Victory}, équipe {Sim.WinningTeam})");
        Save(Shot("victoire-planetaire"));
    }

    private Entity? Spaceport(int player) =>
        Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == "spaceport");

    private void Submit(Kardashev.Sim.Commands.Command c) => _match.Driver.Submit(c);

    /// <summary>Waits for <paramref name="done"/>; a timeout fails with <paramref name="what"/> instead of a later, misleading check.</summary>
    private async Task Until(System.Func<bool> done, int maxFrames, string what)
    {
        for (int i = 0; i < maxFrames && !done(); i++) await Frames(1);
        if (!done()) Check(false, $"délai dépassé : {what}");
    }

    /// <summary>A free explored spot near the HQ with a one-tile margin, on screen or not (big buildings of the systems test).</summary>
    private (int X, int Y) OpenGround(Entity hq, int size, bool explored = true, List<(int X, int Y)>? taken = null)
    {
        for (int r = 4; r < 30; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != r) continue;
                    int x = hq.TileX + dx, y = hq.TileY + dy;
                    if (taken != null && taken.Any(t => System.Math.Abs(t.X - x) <= size + 1 && System.Math.Abs(t.Y - y) <= size + 1)) continue;
                    if (Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.CanPlace(x - 1, y - 1, size + 2) && (!explored || _match.World.Fog.IsExplored(x, y) && _match.World.Fog.IsExplored(x + size - 1, y + size - 1)))
                        return (x, y);
                }
        return (hq.TileX + 8, hq.TileY + 8);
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

    /// <summary>
    /// Commands run on the next simulation tick, not the next frame. The events sent now are read at the start of the
    /// next frame: counting from here, a slow frame running several ticks would end the wait before they are read.
    /// </summary>
    private async Task Ticks(int n)
    {
        await Frames(1);
        int target = Sim.Tick + n;
        for (int i = 0; Sim.Tick < target; i++)
        {
            if (i == 3000) { Check(false, $"délai dépassé : {n} ticks de simulation"); return; }
            await Frames(1);
        }
    }

    /// <summary>After every _Process of this frame: what is on screen now is what the next frame's input will meet.</summary>
    private SignalAwaiter FrameEnd() => ToSignal(_isolation, SelfTestIsolation.SignalName.FrameEnded);

    /// <summary>
    /// Where the entity is when the next events are read: the simulation and the views move during the frame,
    /// so a position taken at its start misses a walking unit on a slow frame.
    /// </summary>
    private async Task<Vector2> ScreenNow(Entity e)
    {
        await FrameEnd();
        return Screen(e);
    }

    /// <summary>For failure messages: what the last pointer position points at, in the world and in the interface.</summary>
    private string Picked()
    {
        var p = In.MousePos;
        var ui = FindControls(Hud, c => c.IsVisibleInTree() && c.MouseFilter != Control.MouseFilterEnum.Ignore && c.GetGlobalRect().HasPoint(p)).LastOrDefault();
        return $"pointeur {p.X:0},{p.Y:0} : {In.EntityAt(p)?.Id.ToString() ?? "rien"}, sous l'interface : {ui?.GetType().Name ?? "rien"}, survol {GetViewport().GuiGetHoveredControl()?.GetType().Name ?? "rien"}, sélection [{string.Join(",", In.Selection)}]";
    }

    private static List<Control> FindControls(Node root, System.Func<Control, bool> match)
    {
        var found = new List<Control>();
        void Walk(Node n)
        {
            if (n is Control c && match(c)) found.Add(c);
            foreach (var child in n.GetChildren()) Walk(child);
        }
        Walk(root);
        return found;
    }

    /// <summary>The double-click window is in real time: a busy machine makes fewer frames in it.</summary>
    private async Task PastDoubleClick() =>
        await ToSignal(GetTree().CreateTimer(PlayerInput.DoubleClickSeconds + 0.1), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Only events marked this way get through <see cref="SelfTestIsolation"/>.</summary>
    private static void Send(InputEvent e)
    {
        e.Device = SelfTestIsolation.SyntheticDevice;
        Input.ParseInputEvent(e);
    }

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
        var logical = CommandGrid.IsSlotKey(key) ? NoWindow.Logical(key) : key;
        if (logical == Godot.Key.None) logical = key;
        Send(new InputEventKey { Keycode = logical, PhysicalKeycode = key, Pressed = true, CtrlPressed = ctrl, ShiftPressed = shift });
        Send(new InputEventKey { Keycode = logical, PhysicalKeycode = key, Pressed = false, CtrlPressed = ctrl, ShiftPressed = shift });
    }

    // Contrôles 2 : retours de partie de Hugo ----------------------------------------------------------

    /// <summary>Waits for a condition rather than a fixed number of frames: a loaded machine slows the frames, not the logic.</summary>
    private async Task<bool> Until(System.Func<bool> condition, int maxFrames = 60)
    {
        for (int i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await Frames(1);
        }
        return condition();
    }

    private async Task IdleButtonAtStart(List<Entity> workers)
    {
        var btn = Hud.IdleWorkersButton;
        await Until(() => btn.Count == workers.Count, 30);
        Check(btn.Count == workers.Count && btn.Rises > 0, $"bouton ouvriers inactifs : {btn.Count}, clignote quand le nombre monte");
        var bar = FindControl(Hud, c => c is PanelContainer && c.GetGlobalRect().Position.Y <= 1 && c.GetGlobalRect().Size.X > 600);
        Check(bar != null && btn.GetGlobalRect().Position.Y < 20 && btn.GetGlobalRect().End.X < bar.GetGlobalRect().Position.X - 8,
              "bouton ouvriers inactifs : en haut à gauche, sans toucher la barre du haut");
        var home = _match.Camera.Focus;
        Click(btn.GetGlobalRect().GetCenter());
        await Frames(3);
        var first = Sim.Get(In.Selection.FirstOrDefault());
        var at = first == null ? Vector3.Zero : SimBridge.ToWorld(first.Position);
        Check(In.Selection.Count == 1 && first != null && In.IsIdle(first) && new Vector2(_match.Camera.Focus.X - at.X, _match.Camera.Focus.Z - at.Z).Length() < 0.6f,
              "clic sur le bouton : ouvrier inactif suivant, caméra dessus");
        // A fresh pair in one frame: the double-click window is real time, a busy machine makes fewer frames in it.
        Key(Godot.Key.Escape);
        await PastDoubleClick();
        Click(btn.GetGlobalRect().GetCenter());
        Click(btn.GetGlobalRect().GetCenter());
        await Frames(3);
        Check(In.Selection.Count == workers.Count, $"double-clic sur le bouton : tous les ouvriers inactifs ({In.Selection.Count})");
        Save(Shot("inactifs"));
        Key(Godot.Key.Escape);
        await PastDoubleClick();
        Send(new InputEventKey { Keycode = Godot.Key.Shift, PhysicalKeycode = Godot.Key.Shift, Pressed = true });
        await Frames(2);
        Click(btn.GetGlobalRect().GetCenter(), shift: true);
        await Frames(2);
        Send(new InputEventKey { Keycode = Godot.Key.Shift, PhysicalKeycode = Godot.Key.Shift, Pressed = false });
        await Frames(2);
        Check(In.Selection.Count == workers.Count, $"Maj + clic sur le bouton : tous les ouvriers inactifs ({In.Selection.Count})");
        Check(Hud.Shortcuts().Any(k => k.Key == ". (point)") && Hud.Shortcuts().Any(k => k.What.Contains("Ouvrier inactif (double-clic")), "aide F1 : touche point et bouton des ouvriers inactifs");
        Key(Godot.Key.Escape);
        _match.Camera.LookAtPoint(home);
        await PastDoubleClick();
    }

    private async Task ProductionFeedback(Entity hq)
    {
        Check(PlayerInput.SpreadOrder([2, 0, 1], 4, 5).SequenceEqual([1, 1, 2, 0]) && PlayerInput.SpreadOrder([5, 5], 1, 5).Count == 0,
              "production sur plusieurs bâtiments : le moins chargé d'abord, files pleines sautées");
        Key(Godot.Key.Escape);
        Key(Godot.Key.H);
        await Frames(3);
        var btn = Hud.Buttons.FirstOrDefault(b => b.Slot == 0);
        var overlay = (WorldOverlay?)FindControl(Hud, c => c is WorldOverlay);
        if (btn == null || overlay == null) { Check(false, "retour visuel de production : bouton et calque trouvés"); return; }
        int uses = btn.Uses, queued = hq.ProductionQueue.Count;
        Key(CommandGrid.PhysicalKeys[0]);
        await Frames(2);
        Check(btn.Uses == uses + 1 && CommandButton.LastUsedSlot == 0, "touche de production : le bouton s'enfonce et s'allume");
        await Until(() => hq.ProductionQueue.Count > queued, 30);
        await Until(() => overlay.ActivePops > 0, 10);
        btn = Hud.Buttons.FirstOrDefault(b => b.Slot == 0) ?? btn; // the grid was rebuilt with the new queue
        Check(overlay.ActivePops > 0 && btn.Badge?.Invoke() == hq.ProductionQueue.Count(q => q == hq.ProductionQueue[0]).ToString(),
              $"production : « +1 » sur le bâtiment et compteur sur le bouton ({btn.Badge?.Invoke()})");
        Move(Screen(hq) + new Vector2(150, 80));
        await Frames(4);
        Save(Shot("production-retour"));
    }

    private async Task PickingThroughOverlays(Entity hq, Entity ore)
    {
        await UntilShown(hq, "vue du Centre de gouvernement");
        if (!_match.World.Visuals.TryGetValue(hq.Id, out var v)) return;
        float size = Sim.BuildingDef(hq).Size;
        var cam = _match.Camera.Camera;
        // Top corner of the Centre's box, far from its mast and dome: only air there.
        var air = cam.UnprojectPosition(v.Root.Position + new Vector3(-size * 0.45f, v.Height * 0.95f, -size * 0.45f));
        Check(In.EntityAt(air)?.Id != hq.Id && In.EntityAt(Screen(hq))?.Id == hq.Id, "clic dans l'air de la boîte du Centre (mât) : passe au travers, clic sur le bâtiment : le prend");
        Move(Screen(hq));
        await Frames(2);
        Check(GetViewport().GuiGetHoveredControl() == null, "aucun calque d'interface ne capte un clic sur le Centre");
        Key(Godot.Key.H);
        await Frames(2);
        Check(In.Selection.SequenceEqual(new[] { hq.Id }) && In.EntityAt(Screen(ore), skipUnits: true)?.Id == ore.Id, "point de ralliement affiché : la ressource dessous reste cliquable");
        Key(Godot.Key.Escape);
        await Frames(12);
    }

    private async Task RepairFlow(Entity w)
    {
        Click(await ScreenNow(w));
        await Frames(3);
        w = Sim.Get(In.Selection.FirstOrDefault()) ?? w;
        var repair = Hud.Buttons.FirstOrDefault(b => b.Slot == CommandGrid.RepairSlot);
        Check(repair != null && repair.TooltipText.StartsWith("Réparer"), "grille de l'ouvrier : bouton Réparer");
        // The site with the most work left, in plain view: one about to be finished would stop being a site during the check.
        await FrameEnd();
        float hudTop = GetViewport().GetVisibleRect().Size.Y - Hud.BottomHeight - 30;
        var site = Own(e => e.Kind == EntityKind.Building && !e.IsComplete && Screen(e).Y is var y && y > 60 && y < hudTop)
            .OrderByDescending(e => (Kardashev.Sim.Math.Fix.FromInt(Sim.BuildingDef(e).BuildTicks) - e.BuildProgress).Raw).FirstOrDefault();
        if (site == null) { Check(false, "réparation : un chantier visible pour l'essai"); return; }
        Move(await ScreenNow(site));
        Check(await Until(() => In.HoverHint == PlayerInput.BuildHint, 20), $"ouvrier sélectionné, survol d'un chantier : « {PlayerInput.BuildHint} » ({In.HoverHint}, {Picked()})");
        Key(CommandGrid.PhysicalKeys[CommandGrid.RepairSlot]);
        Check(await Until(() => In.Mode == InputMode.Repair && In.HoverHint == PlayerInput.RepairHint, 20),
              $"{CommandGrid.Label(CommandGrid.RepairSlot)} : mode réparation, « Réparer » au curseur ({In.Mode}, {In.HoverHint}, {Picked()})");
        Save(Shot("reparer"));
        Click(await ScreenNow(site));
        await Ticks(2);
        Check(w.Order == OrderKind.Build && w.TargetId == site.Id && In.Mode == InputMode.Normal, "mode réparation puis clic : l'ouvrier va travailler sur le bâtiment");
        Key(Godot.Key.Escape);
        Move(new Vector2(700, 300));
        await Frames(2);
    }

    private async Task EdgeScrolling()
    {
        var full = new Vector2(1600, 900);
        // Expected bands worked out by hand: 15 mm x dpi / 25.4 = physical pixels, x canvas / window = canvas pixels.
        float mm = RtsCamera.EdgeMillimetres;
        float band4K = RtsCamera.EdgeBand(full, new Vector2(3840, 2160), 163, mm);   // 96 px réels -> 40,1
        float band1080 = RtsCamera.EdgeBand(full, new Vector2(1920, 1080), 96, mm);  // 57 px réels -> 47,2
        float bandSmall = RtsCamera.EdgeBand(full, new Vector2(1600, 900), 254, mm); // 150 px réels, plafond 10 % de 900
        Check(Mathf.Abs(band4K - 40.1f) < 0.2f && Mathf.Abs(band1080 - 47.2f) < 0.2f && Mathf.Abs(bandSmall - 90f) < 0.01f,
              $"bord de l'écran : {mm:0} mm réels (4K plein écran {band4K:0.0}, 1080p {band1080:0.0}, petite fenêtre Retina plafonnée à {bandSmall:0} px de canevas ; avant : 25)");
        float band = band1080;
        var right = RtsCamera.OutsidePointer(new Vector2(100 + 3200 + 40, 700), new Vector2(100, 50), new Vector2(3200, 1800), full);
        var left = RtsCamera.OutsidePointer(new Vector2(-2600, 400), new Vector2(-1920, 0), new Vector2(1920, 1080), full);
        var over = RtsCamera.OutsidePointer(new Vector2(1800, 950), new Vector2(100, 50), new Vector2(3200, 1800), full);
        Check(right is { } r && RtsCamera.EdgeScrollVector(r, full, band) is { X: > 0.99f, Y: 0 }
              && left is { } l && RtsCamera.EdgeScrollVector(l, full, band).X < -0.99f && over == null,
              "souris sortie de la fenêtre (double écran, Retina, écran à gauche en position négative) : la carte défile de ce côté");
        var edge = RtsCamera.EdgeScrollVector(new Vector2(1, 450), full, band);
        var inner = RtsCamera.EdgeScrollVector(new Vector2(band - 1, 450), full, band);
        var outside = RtsCamera.EdgeScrollVector(new Vector2(band + 1, 450), full, band);
        var corner = RtsCamera.EdgeScrollVector(new Vector2(1599, 899), full, band);
        Check(edge.X < -0.95f && inner.X is < -0.25f and > -0.45f && outside == Vector2.Zero && corner.X > 0.95f && corner.Y > 0.95f,
              "bord de l'écran : la vitesse monte vers le bord, rien hors de la bande");
        if (!DisplayServer.WindowIsFocused()) { GD.Print("  (défilement réel aux bords non joué : la fenêtre n'a pas le focus)"); return; }
        _match.Camera.EdgeScroll = true;
        var focus = _match.Camera.Focus;
        Move(new Vector2(full.X - 3, 450));
        Check(await Until(() => _match.Camera.Focus.X > focus.X + 1f, 90), "souris au bord droit : la carte défile");
        var credits = FindControl(Hud, c => c.TooltipText.StartsWith("Crédits"));
        if (credits != null)
        {
            Move(credits.GetGlobalRect().GetCenter());
            await Frames(3);
            focus = _match.Camera.Focus;
            await Frames(20);
            Check(_match.Camera.Focus.DistanceTo(focus) < 0.05f, "survol de la barre du haut : la carte ne défile pas");
        }
        Move(new Vector2(800, 400));
        _match.Camera.EdgeScroll = false;
        await Frames(2);
    }

    private async Task MinimapDrag(Entity worker, Entity hq)
    {
        Click(await ScreenNow(worker));
        await Frames(3);
        var selected = In.Selection.ToList();
        var mini = Hud.MinimapControl;
        float scale = Mathf.Min(mini.Size.X / Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width, mini.Size.Y / Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Height);
        var origin = mini.GetGlobalRect().Position;
        var a = origin + new Vector2(hq.TileX + 10, hq.TileY + 6) * scale;
        var b = origin + new Vector2(hq.TileX + 22, hq.TileY + 14) * scale;
        Press(a);
        await Frames(2);
        Move(a + (b - a) * 0.5f);
        Move(b);
        await Frames(2);
        var target = (b - origin) / scale;
        Check(mini.Dragging && _match.Camera.EdgeScrollSuspended && new Vector2(_match.Camera.Focus.X - target.X, _match.Camera.Focus.Z - target.Y).Length() < 1f,
              "glisser sur la minicarte : la caméra suit, sans défilement aux bords");
        Release(b);
        await Frames(3);
        Check(In.Selection.SequenceEqual(selected) && !In.Dragging && !_match.Camera.EdgeScrollSuspended, "minicarte : clic et glisser ne touchent pas la sélection");
        Key(Godot.Key.Escape);
        await Frames(2);
    }

    private async Task DeleteKey(Entity worker)
    {
        Key(Godot.Key.H);
        await Frames(2);
        var hq = Sim.Get(In.Selection.FirstOrDefault());
        Key(PlayerInput.DeleteKey);
        await Frames(2);
        Check(hq is { Alive: true } && In.DeleteArmed && In.LastDelete == null, "Suppr sur un bâtiment : demande une confirmation");
        Key(Godot.Key.Escape);
        await Frames(2); // the key is read on the next frame: it would clear the selection made below
        In.Select(new[] { worker.Id }); // the minimap test moved the camera away from it
        await Frames(3);
        Key(PlayerInput.DeleteKey);
        Check(await Until(() => !worker.Alive || Sim.Get(worker.Id) == null, 30) && In.LastDelete != null && hq is { Alive: true },
              $"Suppr sur un seul ouvrier : supprimé tout de suite, le Centre (non confirmé) reste (ordre {In.LastDelete != null}, vivant {worker.Alive}, sélection {In.Selection.Count})");
        Key(Godot.Key.Escape);
        await Frames(2);
    }
}
