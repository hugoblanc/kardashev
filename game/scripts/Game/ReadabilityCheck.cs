using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// --readcheck DOSSIER: the readability of a fight (manques-genre.md, element 7), in the sandbox of --theatre test. Two
/// mixed armies face each other on the Earth; captures and checks the range ring of one type, every type and their sight
/// with the show-all key, the ring of the type under the pointer in the panel, the unit sheet, the verdict over an enemy,
/// the production tooltip, the ring of a defence being placed, then the armies clash and the fight is captured with and
/// without a selection. Prints READCHECK OK or the failures, then quits.
/// </summary>
public sealed partial class ReadabilityCheck : Node
{
    private static readonly (string Key, int Count)[] Army =
    [
        ("infantry", 14), (GameContent.SniperKey, 6), (GameContent.MedicKey, 3), ("tank", 6),
        ("drone", 5), (GameContent.ReconKey, 4), (GameContent.AntiAirKey, 3), ("artillery", 4),
    ];

    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly SelfTestIsolation _isolation = new();
    private readonly List<string> _failures = new();
    private int _checks;
    private Transform2D _toWindow = Transform2D.Identity;

    public ReadabilityCheck(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    private Simulation Sim => _match.Sim;
    private PlayerInput In => _match.PlayerInput;
    private Hud Hud => _match.Hud;
    private Render.RangeRings Rings => Hud.Rings;

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _toWindow = GetViewport().GetFinalTransform();
        _match.Camera.EdgeScroll = false;
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, _isolation);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"READCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(30);
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        _match.Driver.Speed = 0;
        int me = MatchScene.LocalPlayer;
        var own = Spawn(me, 42, 48, +1);
        var foe = Spawn(1, 47, 48, -1);
        var barracks = Sim.SandboxSpawnBuilding("barracks", me, 30, 38)!;
        var worker = Sim.SandboxSpawnUnit("worker", me, FixVec2.TileCenter(33, 42));
        var middle = SimBridge.ToWorld(new FixVec2(Fix.FromInt(44), Fix.FromInt(48)));
        _match.SwitchTheatre(Simulation.Ground, middle);
        await Frames(60);
        _match.Camera.SetZoom(18);
        _match.Camera.LookAtPoint(middle);
        Move(new Vector2(800, 120));
        await Frames(20);

        // One type: its ring alone, labelled with its range.
        var snipers = own.Where(id => Key(id) == GameContent.SniperKey).ToList();
        In.Select(snipers);
        await Frames(6);
        var sniper = Sim.Content.Units[GameContent.SniperKey];
        Check(Rings.Drawn.Any(d => d.Kind == "attaque" && d.Key == sniper.Key && Mathf.IsEqualApprox(d.Radius, Reach(sniper))),
              $"un type sélectionné : cercle de portée du {sniper.Name} ({Reach(sniper):0.#} cases)");
        await Shot("1-cercle-un-type.png");

        // Several types: nothing by default, every type and its sight with the key held.
        In.Select(own);
        await Frames(6);
        Check(Rings.Drawn.All(d => d.Kind != "attaque"), "plusieurs types : aucun cercle sans survol ni touche");
        Rings.ForceShowAll = true;
        await Frames(4);
        int types = own.Select(Key).Where(k => !Sim.Content.Units[k].CanGather).Distinct().Count();
        Check(Rings.Drawn.Count(d => d.Kind == "attaque") == types && Rings.Drawn.Count(d => d.Kind == "vision") == types,
              $"touche Alt : {types} cercles de portée et {types} de vision ({Rings.Drawn.Count} tracés)");
        await Shot("2-cercles-touche-alt.png");
        Rings.ForceShowAll = null;

        // The type under the pointer in the panel.
        Check(Hud.TypeChips.Count >= 2, $"groupe mixte : un résumé par type ({Hud.TypeChips.Count} pastilles)");
        if (Hud.TypeChips.FirstOrDefault(c => c.Text.StartsWith(Sim.Content.Units["artillery"].Name)) is { } chip)
        {
            await Hover(chip.GetGlobalRect().GetCenter());
            Check(Rings.Drawn.Any(d => d.Kind == "attaque" && d.Key == "artillery") && Rings.Drawn.Count(d => d.Kind == "attaque") == 1,
                  "survol de la pastille Artillerie : son seul cercle");
            await Shot("3-survol-type.png");
        }
        else Check(false, "pastille de l'Artillerie dans le résumé par type");
        Move(new Vector2(800, 120));
        await Frames(4);
        await InfoFits("groupe mixte");

        // The sheet of one unit.
        var tank = own.First(id => Key(id) == "tank");
        In.Select([tank]);
        await Frames(6);
        var tdef = Sim.Content.Units["tank"];
        string sheet = Hud.UnitSheetText;
        Check(sheet.Contains($"PV {tdef.Hp}") && sheet.Contains($"Dégâts {tdef.Damage}") && sheet.Contains($"Portée {Texts.Number(UnitSheet.Range(tdef))}")
              && sheet.Contains($"Vision {tdef.SightTiles}") && sheet.Contains($"Armure {UnitSheet.ArmorName(tdef.Armor)}"),
              $"fiche du Blindé lue dans le contenu : « {sheet} »");
        await InfoFits("fiche d'unité");
        await Shot("4-fiche-unite.png");

        // The verdict over an enemy.
        In.Select(own);
        await Frames(4);
        var near = foe.Select(id => Sim.Get(id)!).Where(e => Sim.UnitDef(e).Key == "infantry").OrderBy(e => System.Math.Abs(e.Position.Y.ToIntFloor() - 48)).First();
        In.Select(own.Where(id => Key(id) == "infantry"));
        await Hover(Screen(near));
        Check(Rings.TargetVerdict == Render.RangeRings.OutOfRangeText, $"survol d'un ennemi hors de portée des fantassins : « {Rings.TargetVerdict} »");
        await Shot("5-cible-hors-de-portee.png");
        In.Select(own.Where(id => Key(id) == "artillery"));
        await Hover(Screen(near));
        Check(Rings.TargetVerdict?.StartsWith(Render.RangeRings.InRangeText) == true, $"survol d'un ennemi proche avec l'artillerie : « {Rings.TargetVerdict} »");
        await Shot("5-cible-a-portee.png");
        Move(new Vector2(800, 120));

        // The production tooltip.
        In.Select([barracks.Id]);
        await Frames(6);
        if (Hud.Buttons.FirstOrDefault(b => b.Slot == CommandGrid.SlotOf[GameContent.SniperKey]) is { } button)
        {
            string tip = button.CurrentTooltip;
            var strong = sniper.Bonuses.Where(b => b.Percent > 0).Select(b => Matchups.Targets(Sim.Content, b.Against, sniper.Theatre, sniper)).Where(t => t.Length > 0).ToList();
            Check(tip.Contains("Fort contre") && strong.All(tip.Contains) && tip.Contains($"Portée {Texts.Number(UnitSheet.Range(sniper))}") && tip.Contains("Cadence"),
                  "infobulle du Tireur d'élite : fiche et « Fort contre » lus dans les bonus");
            var at = button.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
            await Shot("6-infobulle-production.png");
        }
        else Check(false, "bouton du Tireur d'élite à la Base militaire");
        Move(new Vector2(800, 120));

        // A defence being placed: its range around the ghost.
        In.Select([worker.Id]);
        await Frames(4);
        In.StartBuild(Sim.Content.Buildings.IndexOf("hq"));
        await Hover(new Vector2(560, 300));
        await Frames(4);
        Check(Rings.Drawn.Any(d => d.Kind == "pose" && d.Key == "hq"), "pose du Centre de gouvernement : sa portée autour de l'emprise");
        await Shot("7-pose-defense.png");
        In.CancelMode();
        Move(new Vector2(800, 120));

        // No selection, no ring.
        In.Select([]);
        await Frames(4);
        Check(Rings.Drawn.Count == 0, "sans sélection : aucun cercle");

        // The clash.
        _match.Driver.Submit(Command.AttackMove(me, own.ToArray(), FixVec2.TileCenter(62, 48)));
        _match.Driver.Submit(Command.AttackMove(1, foe.ToArray(), FixVec2.TileCenter(36, 48)));
        _match.Driver.Speed = 1;
        await SimSeconds(7);
        _match.Camera.SetZoom(22);
        _match.Camera.LookAtPoint(middle + new Vector3(2, 0, 0));
        await Frames(6);
        await Shot("8-combat-sans-selection.png");
        In.Select(own.Where(id => Sim.Get(id) != null));
        await Frames(4);
        await Shot("9-combat-selection.png");

        GD.Print($"READCHECK {_checks - _failures.Count}/{_checks}" + (_failures.Count == 0 ? " OK" : " ÉCHEC :\n - " + string.Join("\n - ", _failures)));
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private float Reach(UnitDef u) => SimBridge.ToFloat(u.Radius) + UnitSheet.Range(u);

    private string Key(int id) => Sim.Get(id) is { } e ? Sim.UnitDef(e).Key : "";

    /// <summary>The selection panel holds its content: nothing pushed below the bottom of the screen.</summary>
    private async Task InfoFits(string what)
    {
        await Frames(3);
        var (content, panel) = Hud.InfoFit();
        Check(content <= panel + 0.5f, $"{what} : le panneau tient ({content:0} px de contenu pour {panel:0})");
    }

    private void Check(bool ok, string what)
    {
        _checks++;
        GD.Print($"  [{(ok ? "OK" : "ÉCHEC")}] {what}");
        if (!ok) _failures.Add(what);
    }

    private int[] Spawn(int owner, int x, int y, int toward)
    {
        var ids = new List<int>();
        int row = 0;
        foreach (var (key, count) in Army)
        {
            int depth = key is "artillery" or GameContent.MedicKey ? -4 : key is GameContent.SniperKey or GameContent.AntiAirKey ? -2 : 0;
            for (int i = 0; i < count; i++)
            {
                int line = (row + i) % 15, rank = (row + i) / 15;
                ids.Add(Sim.SandboxSpawnUnit(key, owner, FixVec2.TileCenter(x + toward * (depth - rank), y - 7 + line)).Id);
            }
            row += count;
        }
        return ids.ToArray();
    }

    private Vector2 Screen(Entity e)
    {
        var v = _match.Views.View.Visuals[e.Id];
        return _match.Camera.Camera.UnprojectPosition(v.Root.Position + new Vector3(0, v.Height * 0.45f, 0));
    }

    private async Task Hover(Vector2 p)
    {
        Move(p + new Vector2(-2, 0));
        Move(p);
        await Frames(4);
    }

    private void Move(Vector2 p)
    {
        p = _toWindow * p;
        var e = new InputEventMouseMotion { Position = p, GlobalPosition = p, Device = SelfTestIsolation.SyntheticDevice };
        Input.ParseInputEvent(e);
    }

    private async Task SimSeconds(int seconds)
    {
        int end = Sim.Tick + seconds * Simulation.TicksPerSecond;
        while (Sim.Tick < end) await Frames(1);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        string path = System.IO.Path.Combine(_dir, name);
        if (NoWindow.Capture(GetViewport(), path) is not { } img) return;
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path}" : $"échec de la capture {name} : {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
