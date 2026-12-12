using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Net.Replays;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Hugo's first full match (retours-partie-hugo.md, lot A): what is missing is named in red, the age 2 page is found,
/// the orbit's sites are named, the launch says what it brings, and every solo match leaves a replay.
/// </summary>
public sealed partial class SelfTest
{
    private string RedHex => CommandButton.Lacking.ToHtml(false);

    /// <summary>
    /// A purchase the player cannot pay: the lacking amount in red on the button and in its rich tooltip, the others in
    /// their colour, and the sentence names it. Checked on a button of the real class, priced above the stock.
    /// </summary>
    private async Task MissingInRed()
    {
        var price = new Cost(1, 0, 0, Compute: Me.Compute.ToIntFloor() + 120);
        var button = new CommandButton(null, "?", -1, "", "Essai\nCoût : " + Texts.CostText(price), _ => { })
        {
            Price = () => price, Payer = Me, Blocker = () => SystemsInfo.Unaffordable(Me, price),
        };
        Hud.AddChild(button);
        button.Refresh();
        await Frames(1);
        string tip = button.CurrentTooltip, rich = CommandButton.TooltipBbcode(tip, price, Me);
        string foodHex = StockStyle.Color(ResourceKind.Food).ToHtml(false);
        Check(Me.Food.ToIntFloor() >= 1 && button.LackingKinds().SequenceEqual([ResourceKind.Compute])
              && button.CostBbcode.Contains($"[color=#{RedHex}]{price.Compute}[/color]") && button.CostBbcode.Contains($"[color=#{foodHex}]1[/color]")
              && tip.EndsWith("Il manque 120 calcul") && rich.Contains($"[color=#{RedHex}]{Texts.Count(price.Compute)} calcul[/color]")
              && rich.Contains("Coût : 1 nourriture, ") && rich.Contains($"[color=#{RedHex}]Il manque 120 calcul[/color]")
              && button.Blocker?.Invoke() == "Ressources insuffisantes : il manque 120 calcul",
              $"coût impayable : le calcul manquant en rouge sur le bouton et dans l'infobulle, le message le nomme ({tip.Split('\n').Last()})");
        var at = GetViewport().GetVisibleRect().GetCenter();
        button.Position = at - button.Size / 2;
        Move(at + new Vector2(-2, 0));
        Move(at);
        await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        Save(Shot("infobulle-manque"));
        Move(new Vector2(700, 300));
        Hud.RemoveChild(button);
        button.QueueFree();
    }

    /// <summary>
    /// An order near the camera plane projects millions of pixels away (Hugo's "triangulation failed"): its line is cut to
    /// the screen, a non-finite point draws nothing.
    /// </summary>
    private void OrderLinesClipped()
    {
        var screen = new Rect2(0, 0, 1600, 900);
        var cut = WorldOverlay.Clip(new Vector2(800, 450), new Vector2(3e7f, -2e7f), screen);
        Check(cut is { } c && screen.Grow(0.5f).HasPoint(c.B) && c.A == new Vector2(800, 450)
              && WorldOverlay.Clip(new Vector2(float.NaN, 0), new Vector2(10, 10), screen) == null
              && WorldOverlay.Clip(new Vector2(-5e6f, -10), new Vector2(5e6f, -10), screen) == null,
              "ligne d'ordre : coupée au bord de l'écran, rien pour un point infini ou hors champ");
    }

    /// <summary>The grid shown: each button lacking a resource draws that amount in red and names it in its tooltip.</summary>
    private void LackingButtonsShown(string where)
    {
        var lacking = Hud.Buttons.Where(b => b.LackingKinds().Count > 0).ToList();
        if (lacking.Count == 0) return;
        Check(lacking.All(b => b.CostBbcode.Contains($"[color=#{RedHex}]") && b.CurrentTooltip.Contains("l manque ")),
              $"{where} : {lacking.Count} bouton(s) impayable(s), chiffre manquant en rouge et nommé dans l'infobulle");
    }

    /// <summary>
    /// A match started at age 2: the page button of a worker's grid is named "Âge 2" and calls with a "!" until the page
    /// is seen; N opens it and brings back the first, the key never moves.
    /// </summary>
    private async Task Age2PageButton()
    {
        const int earth = Kardashev.Sim.Simulation.Ground;
        if (_match.Views.Current != earth) { Key(MatchScene.SwitchKey); await Until(() => _match.Views.Current == earth, 60, "retour sur Terre"); }
        var worker = Own(e => e.Theatre == earth && e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).First();
        In.Select([worker.Id]);
        await Frames(3);
        int slot = CommandGrid.Slots - 1;
        var page = Slot(slot);
        Check(!Hud.Age2PageShown && page != null && page.Badge?.Invoke() == "!" && page.CostBbcode.Contains("Âge 2") && page.CurrentTooltip.StartsWith("Bâtiments de l'âge 2")
              && page.CurrentTooltip.Contains("Centre de données") && Slot(CommandGrid.SlotOf["housing"]) != null,
              $"âge 2 : bouton « Âge 2 » nommé, avec sa pastille tant que la page n'a pas été vue ({page?.Badge?.Invoke()})");
        _match.Camera.JumpTo(SimBridge.ToWorld(worker.Position));
        await Frames(5);
        Save(Shot("age2-bouton-page"));
        Key(CommandGrid.PhysicalKeys[slot]);
        await Frames(3);
        page = Slot(slot);
        Check(Hud.Age2PageShown && Slot(CommandGrid.SlotOf[GameContent.DataCenterKey]) is { } dataCenter && dataCenter.CurrentTooltip.StartsWith("Centre de données")
              && page != null && page.Badge?.Invoke() == "" && page.CostBbcode.Contains("Âge 1"),
              "touche N : la page de l'âge 2 (Centre de données...), son bouton ramène à l'âge 1");
        LackingButtonsShown("page de l'âge 2");
        Save(Shot("age2-page-batiments"));
        Key(CommandGrid.PhysicalKeys[slot]);
        await Frames(3);
        Check(!Hud.Age2PageShown && Slot(slot) is { } back && back.Badge?.Invoke() == "" && Slot(CommandGrid.SlotOf["housing"]) != null,
              "touche N encore : retour à l'âge 1, plus de pastille une fois la page vue");
    }

    /// <summary>The orbit's sites are named: our Petal yard, the opponent's, and the eight geostationary slots.</summary>
    private void OrbitSiteLabels(int orbit)
    {
        var labels = _match.World.FindChildren("SiteLabel", "Label3D", true, false).OfType<Label3D>().Select(l => l.Text).ToList();
        int geo = Sim.Theatres[orbit].Sites.Count(s => s.Kind == Kardashev.Sim.World.SiteKind.Geostationary);
        Check(labels.Count(t => t == "Votre chantier du Pétale") == 1 && labels.Count(t => t.StartsWith("Chantier du Pétale (")) == Sim.Players.Count - 1
              && labels.Count(t => t == "Orbite géostationnaire") == geo && geo > 0,
              $"orbite : emplacements étiquetés ({string.Join(", ", labels.Distinct())})");
        // No capture here: the sites are still in the fog at the opening. The petale-chantier and petale-adverse captures show them.
    }

    /// <summary>The launch button, once the orbit is open: it tells the Earth sector the next satellite shows.</summary>
    private async Task LaunchAfterOrbit()
    {
        var port = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == Sim.Content.Rules.SpaceportKey).FirstOrDefault();
        if (port == null) { Check(false, "Centre spatial pour le lancement après l'orbite"); return; }
        In.Select([port.Id]);
        await Frames(3);
        var launch = Slot(CommandGrid.TechSlotOf["launch"]);
        var next = Sim.NextLaunchOutcome(MatchScene.LocalPlayer);
        Check(launch != null && next.Outcome == Kardashev.Sim.LaunchOutcome.RevealsSector
              && launch.CurrentTooltip.Contains($"révèle un nouveau secteur de la Terre ({next.Done + 1}/6)") && launch.Badge?.Invoke() == $"{next.Done}/6",
              $"orbite ouverte : le lancement dit le secteur de la Terre qu'il révèle ({launch?.Badge?.Invoke()})");
        In.Select([]);
        await Frames(2);
    }

    /// <summary>The replays of the run go to the capture folder, never among the player's matches; removed at the end.</summary>
    private string TestArchive() =>
        MatchArchive.Folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(_screenshot))!, $"selftest-replays-{OS.GetProcessId()}");

    /// <summary>The match left (F9 swaps it): its whole replay is in the archive, and replays to the tick it was left at.</summary>
    private void ReplayOfLeftMatch(int leftAtLeast)
    {
        string latest = System.IO.Path.Combine(MatchArchive.Folder!, MatchArchive.LatestName);
        if (!System.IO.File.Exists(latest)) { Check(false, $"partie quittée : {MatchArchive.LatestName} écrit"); return; }
        var bytes = System.IO.File.ReadAllBytes(latest);
        bool copied = System.IO.Directory.GetFiles(MatchArchive.Folder!, MatchArchive.DatedPrefix + "*")
            .Any(f => System.IO.File.ReadAllBytes(f).SequenceEqual(bytes));
        // Restore replays every recorded order and checks the hash of the state it reaches against the saved one.
        var restored = SaveGame.Load(latest).Restore(Sim.Content);
        Check(restored.Tick >= leftAtLeast && !restored.IsOver && copied,
              $"partie quittée : replay complet dans {MatchArchive.LatestName} (tick {restored.Tick}), et sa copie datée");
    }

    /// <summary>The end screen: the finished match is in the archive, and replays to its end.</summary>
    private void ReplayOfFinishedMatch()
    {
        var restored = _match.ArchivedReplay is { } path && System.IO.File.Exists(path) ? SaveGame.Load(path).Restore(Sim.Content) : null;
        Check(restored != null && restored.IsOver && restored.Tick <= Sim.Tick,
              $"fin de partie : replay de toute la partie enregistré, rejoué jusqu'à la fin (tick {restored?.Tick})");
    }

    /// <summary>The last match must not write it again when the run quits.</summary>
    private void RemoveTestArchive()
    {
        if (MatchArchive.Folder is { } folder && System.IO.Path.GetFileName(folder).StartsWith("selftest-replays-") && System.IO.Directory.Exists(folder))
            System.IO.Directory.Delete(folder, recursive: true);
        MatchArchive.Folder = null;
    }
}
