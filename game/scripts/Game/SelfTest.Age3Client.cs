using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Net.Replays;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Game;

/// <summary>
/// The client follows three maps (lot 5b of plan-technique-age3.md), from the real "systeme" start: the top bar of the
/// system (Flux, the player's share of the Sun, only the stocks spent there), the guide's system chain from every map, an
/// alert from a hidden map named first, F5 then F9 on three maps, the way back to a lost system and to the orbit from
/// the system alone, and the end screen with three maps. Captures age3-client-*.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age3SystemStart()
    {
        const int earth = Kardashev.Sim.Simulation.Ground;
        await Restart(_match.Options with { Theatre = null, MaxAge = 3, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.SolarSystem.Key });
        int orbit = Sim.TheatreIndex(GameContent.OrbitTheatre), solar = Sim.TheatreIndex(GameContent.SolarTheatre);
        var views = _match.Views;
        var tabs = Hud.Tabs;
        Check(solar == 2 && tabs != null && views.Views.Count == 3 && Sim.Players.All(p => p.PetalDone && p.InTheatre(earth) && p.InTheatre(orbit) && p.InTheatre(solar)),
              "départ « systeme » : trois cartes, trois onglets, chaque joueur tient la Terre, l'orbite et sa Forge");
        if (tabs == null || solar < 0) return;
        Check(Ui.MatchSetupPanel.MaxAgeTip(3).Contains("Grand Faisceau") && !Ui.GovernmentPanel.PlanetaryStatus(Sim, MatchScene.LocalPlayer).Contains("Pétale, à L1, ouvre")
              && Ui.Guide.BriefingScreen.WinLine(_match.Options).Contains("Grand Faisceau") && !Ui.Guide.BriefingScreen.WinLine(_match.Options).Contains("vous ouvre"),
              "âge 3 : bulle de l'âge maximal, statut du gouvernement et briefing parlent du Grand Faisceau, pas du Pétale à venir");

        // On the Earth: only the stocks spent there, then the state of the civilisation, the others behind one box (lot E3).
        var items = Hud.TopBarItems().ToList();
        Check(items.Take(4).SequenceEqual(["Nourriture", "Matériaux", "Crédits", "Mat. avancés"]) && items.Contains("Énergie") && items.Contains("Population")
              && items.TakeLast(3).SequenceEqual(["Kardashev", "Soleil capté", "Autres stocks (4)"]) && items.Count == 11
              && Hud.OthersBox.Name == "Autres stocks (4)" && new[] { "Calcul", "Masse orbitale", "Hélium-3", "Flux" }.All(Hud.OthersBox.Tip.Contains),
              $"Terre, âge 3 : les quatre stocks de la Terre, les quatre autres derrière « Autres stocks » ({string.Join(", ", items)} ; {Hud.OthersBox})");
        // The capture disk still black (lot E2): no Segment can be placed there, the guide asks for a scout first.
        Check(Hud.GuideShown is { Map: var m, Action: Ui.GuideAction.SelectBuilding, Key: GameContent.StellarForgeKey } gs && m == solar && gs.Text.StartsWith("Explorez le disque de captage"),
              $"Terre, âge 3 : disque de captage inexploré, le guide demande d'abord une Sonde solaire, dans le système ({Hud.GuideShown?.Text})");
        LayoutCheck("âge 3, Terre");
        Save(Shot("age3-client-terre"));

        // The orbit: what its ships and buildings cost, in the same places; the Earth's stocks behind "Autres stocks".
        Click(tabs.TabButton(orbit).GetGlobalRect().GetCenter());
        await Until(() => views.Current == orbit, 20, "onglet de l'orbite");
        await Settled();
        items = Hud.TopBarItems().ToList();
        Check(items.Take(4).SequenceEqual(["Mat. avancés", "Masse orbitale", "Hélium-3", "Calcul"]) && items.Count == 11 && items[4] == "Population"
              && Hud.OthersBox.Name == "Autres stocks (4)" && new[] { "Nourriture", "Matériaux", "Crédits", "Flux" }.All(Hud.OthersBox.Tip.Contains),
              $"orbite : ses quatre stocks en tête, ceux de la Terre et le Flux derrière « Autres stocks » ({string.Join(", ", items)})");
        LayoutCheck("âge 3, orbite");
        Save(Shot("e3-barre-orbite"));

        // The system: its stocks first, then the Sun's share; only what serves there, the energy box shows the Earth's grid.
        Click(tabs.TabButton(solar).GetGlobalRect().GetCenter());
        await Until(() => views.Current == solar, 20, "onglet du système");
        await Settled();
        items = Hud.TopBarItems().ToList();
        Check(items.Take(4).SequenceEqual(["Flux", "Mat. avancés", "Hélium-3", "Calcul"]) && items.Count == 11
              && new[] { "Population", "Soleil capté", "Cohésion", "Kardashev", "Énergie" }.All(items.Contains)
              && !new[] { "Nourriture", "Matériaux", "Crédits", "Masse orbitale" }.Any(items.Contains) && items[^1] == "Autres stocks (4)",
              $"système : Flux, Matériaux avancés, Hélium-3 et Calcul en tête, rien des stocks de la Terre ({string.Join(", ", items)})");
        float barHeight = Hud.LayoutBoxes().First(b => b.Name == "barre du haut").Box.Size.Y;
        Check(barHeight < 86, $"système : barre du haut sur trois rangées ({barHeight} px)");
        var grid = Me.EconomyIn(earth);
        Check(Hud.EnergyText == $"{grid.EnergyProduced} / {grid.EnergyConsumed} MW", $"système : la case Énergie montre le réseau de la Terre ({Hud.EnergyText})");
        await Until(() => Hud.StockTip(ResourceKind.Flux).Contains("Bilan :"), 60, "bulle du Flux : bilan en direct (lot 6a)");
        Check(Hud.StockText(ResourceKind.Flux) == Me.Flux.ToIntFloor().ToString() && Hud.SunShareText == "0 %",
              $"système : le Flux du joueur ({Hud.StockText(ResourceKind.Flux)}) et sa part du Soleil ({Hud.SunShareText})");
        Check(Hud.GuideShown is { Action: Ui.GuideAction.SelectBuilding } ge && ge.Text.StartsWith("Explorez le disque de captage"),
              $"système : disque inexploré, le guide demande d'explorer avant le premier Segment ({Hud.GuideShown?.Text})");
        LayoutCheck("âge 3, système");
        Save(Shot("e2-guide-exploration"));
        await ExploreCaptureDisk(solar);
        Check(Hud.GuideShown is { Action: Ui.GuideAction.Build, Key: GameContent.SwarmSegmentKey } g && g.Text.StartsWith("Posez un Segment"),
              $"système : disque exploré, le guide demande un Segment ({Hud.GuideShown?.Text})");
        Save(Shot("age3-client-systeme"));
        // The Forge selected: its blurb and its grid fit the bottom panel.
        In.Select(Own(e => e.Theatre == solar && e.Kind == EntityKind.Building).Select(e => e.Id).Take(1));
        await Frames(3);
        LayoutCheck("âge 3, Forge sélectionnée");
        Save(Shot("age3-client-forge"));
        In.Select([]);

        await FirstSegment(solar);
        await HiddenAlert(earth, solar, tabs);
        await ThreeMapSaveRoundTrip(solar);
        await SystemAloneAndEnd(earth, orbit, solar);
    }

    /// <summary>The Essaims sent toward the Sun until the guide finds a spot of the capture disk explored, then called back.</summary>
    private async Task ExploreCaptureDisk(int solar)
    {
        var swarms = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).ToList();
        var hub = Sim.Theatres[solar].Hub;
        var back = swarms.Select(s => s.Position).ToList();
        Submit(Command.Move(MatchScene.LocalPlayer, swarms.Select(s => s.Id).ToArray(), Kardashev.Sim.Math.FixVec2.TileCenter(hub.X, hub.Y)));
        _match.Driver.Speed = 20;
        await Until(() => Hud.GuideShown is { Key: GameContent.SwarmSegmentKey }, 3000, "Essaims vers le Soleil : le disque de captage s'explore");
        _match.Driver.Speed = 1;
        for (int i = 0; i < swarms.Count; i++) Submit(Command.Move(MatchScene.LocalPlayer, [swarms[i].Id], back[i]));
        await Frames(5);
    }

    /// <summary>A Segment in the capture disk, on our side: once up, 1 % of the Sun in the top bar and the guide moves on.</summary>
    private async Task FirstSegment(int solar)
    {
        int segment = Sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey);
        var slot = CaptureSpot(solar, MatchScene.LocalPlayer, GameContent.SwarmSegmentKey);
        var swarms = Own(e => e.Theatre == solar && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ConstructionSwarmKey).Select(e => e.Id).ToArray();
        Submit(Command.Build(MatchScene.LocalPlayer, swarms, segment, slot.X, slot.Y));
        _match.Driver.Speed = 20;
        await Until(() => Own(e => e.Kind == EntityKind.Building && e.DefIndex == segment && e.IsComplete).Any(), 3000, "Segment achevé");
        _match.Driver.Speed = 1;
        await Frames(5);
        Check(Hud.SunShareText == "1 %" && Hud.GuideShown is { } g && (g.Text.StartsWith("Mettez vos Essaims au travail") || g.Text.StartsWith("Construisez : Substrat de calcul")),
              $"Segment achevé : Soleil capté {Hud.SunShareText}, le guide passe à la suite ({Hud.GuideShown?.Text})");

        // Every Swarm lost: the guide sends to the Forge, which trains them, not to a Segment nobody can build.
        Submit(Command.Delete(MatchScene.LocalPlayer, swarms));
        await Ticks(2);
        await Frames(3);
        Check(Hud.GuideShown is { Action: Ui.GuideAction.SelectBuilding, Key: GameContent.StellarForgeKey } s && s.Text.StartsWith("Formez un Essaim de construction"),
              $"plus d'Essaim : le guide mène à la Forge stellaire ({Hud.GuideShown?.Text})");
    }

    /// <summary>An attack on the hidden Earth while the system is shown: the alert names the Earth first and leads there.</summary>
    private async Task HiddenAlert(int earth, int solar, Ui.TheatreTabs tabs)
    {
        const int foe = 1;
        var hq = Own(e => e.Theatre == earth && e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters).First();
        var army = Sim.Entities.Where(e => e.Alive && e.Owner == foe && e.Theatre == earth && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Damage > 0).Select(e => e.Id).ToArray();
        Check(army.Length > 0, $"départ « systeme » : une armée adverse sur Terre ({army.Length})");
        if (army.Length == 0) return;
        Submit(Command.Interact(foe, army, hq.Id));
        _match.Driver.Speed = 8;
        await Until(() => tabs.UnderAttack(earth), 3000, "attaque adverse sur la Terre cachée");
        _match.Driver.Speed = 1;
        Submit(Command.Delete(foe, army));
        await Until(() => Message("Terre : nous sommes attaqués") != null, 120, "alerte de la Terre cachée");
        var alert = Message("Terre : nous sommes attaqués");
        Check(_match.Views.Current == solar && alert != null && tabs.StateOf(earth) == "attaquée !",
              "système affiché, Terre attaquée : l'alerte commence par le nom de la carte, l'onglet s'allume");
        int attackMessages = FindControls(Hud, c => c is Label l && l.Text.Contains("nous sommes attaqués") && !l.GetParent().IsQueuedForDeletion()).Count;
        Check(attackMessages == 1, $"une seule alerte d'attaque à l'écran, pas deux formulations empilées ({attackMessages})");
        LayoutCheck("âge 3, alerte");
        Save(Shot("age3-client-alerte"));
    }

    /// <summary>F5 then F9 on a match on three maps: same state, three views and tabs, the system's top bar again.</summary>
    private async Task ThreeMapSaveRoundTrip(int solar)
    {
        UseTestQuickSave();
        _match.Driver.Paused = true;
        if (System.IO.File.Exists(QuickSave.QuickPath)) System.IO.File.Delete(QuickSave.QuickPath);
        Key(Godot.Key.F5);
        await Until(() => System.IO.File.Exists(QuickSave.QuickPath), 30, "sauvegarde d'une partie à trois cartes");
        if (System.IO.File.Exists(QuickSave.QuickPath))
        {
            var restored = SaveGame.Load(QuickSave.QuickPath).Restore(Sim.Content);
            Check(restored.Theatres.Count == 3 && restored.Tick == Sim.Tick && restored.ComputeHash() == Sim.ComputeHash(),
                  $"F5 à trois cartes rejoué : {restored.Theatres.Count} cartes, tick {restored.Tick}, même empreinte");
        }
        _match.Driver.Paused = false;

        int savedTick = Sim.Tick;
        var before = _match;
        var main = (Main)_match.GetParent();
        Reparent(main);
        Key(Godot.Key.F9);
        await Until(() => main.CurrentMatch is { } m && m != before, 120, "reprise de la partie à trois cartes");
        if (main.CurrentMatch is { } reloaded && reloaded != before) _match = reloaded;
        _match.Driver.Submitted += _sent.Add;
        await Frames(5);
        _match.Camera.EdgeScroll = false;
        var tabs = Hud.Tabs;
        Check(_match != before && Sim.Tick >= savedTick && Sim.Theatres.Count == 3 && _match.Views.Views.Count == 3 && tabs != null
              && Enumerable.Range(0, 3).All(t => !tabs.TabButton(t).Disabled)
              && Sim.Entities.Count(e => e.Alive && e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey) == Sim.Players.Count,
              $"F9 : partie à trois cartes reprise au tick {savedTick}, une vue et un onglet par carte, les Forges en place");
        if (tabs == null) return;
        Click(tabs.TabButton(solar).GetGlobalRect().GetCenter());
        await Until(() => _match.Views.Current == solar, 20, "système après F9");
        await Settled();
        Check(Hud.TopBarItems().FirstOrDefault() == "Flux" && Hud.SunShareText == "1 %", $"F9 : le système garde sa barre du haut ({Hud.SunShareText} du Soleil)");
        Save(Shot("age3-client-rechargee"));
    }

    /// <summary>
    /// F5 and F9 of a test write next to the captures, never over the player's own quick save: a run limited to one
    /// part (--theatre, --selftest-only) skips <see cref="QuickSaveRoundTrip"/>. One file per process: two selftests
    /// writing their captures to the same folder must not read each other's save.
    /// </summary>
    private void UseTestQuickSave() =>
        QuickSave.QuickPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(_screenshot))!, $"selftest-{OS.GetProcessId()}.kdsave");

    /// <summary>
    /// The system lost: the guide asks for a Swarm seed at the Dock, which brings it back. Then the Earth and the orbit
    /// lost: the player holds the system alone, and both the message and the guide go through a Return shuttle first.
    /// The opponent resigns: the end screen tells the three maps and the Sun's share.
    /// </summary>
    private async Task SystemAloneAndEnd(int earth, int orbit, int solar)
    {
        int me = MatchScene.LocalPlayer;
        Submit(Command.Delete(me, Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).Select(e => e.Id).ToArray()));
        await Until(() => !Me.InTheatre(solar), 60, "perte du système");
        // The tabs refresh five times a second: the capture waits for theirs, which agrees with « Système solaire ».
        await Until(() => Hud.Tabs?.StateOf(solar) == "perdu, affiché", 60, "onglet du système perdu, au masculin");
        // StateOf refreshes the label at once; the capture reads the last frame drawn.
        await Frames(2);
        Check(!Me.Defeated && Hud.GuideShown is { Action: Ui.GuideAction.SelectBuilding, Key: GameContent.OrbitalDockKey } g && g.Map == orbit && g.Text.Contains("Graine d'essaim"),
              $"système perdu : le guide mène à la Graine d'essaim, au Dock ({Hud.GuideShown?.Text})");
        Save(Shot("age3-client-systeme-perdu"));
        var dock = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.OrbitalDockKey).First();
        Submit(Command.Train(me, dock.Id, Sim.Content.Units[GameContent.SwarmSeedKey].Index));
        _match.Driver.Speed = 30;
        await Until(() => Me.InTheatre(solar), 3000, "retour dans le système par la Graine");
        _match.Driver.Speed = 1;
        await Until(() => Message("Retour dans le système solaire") != null, 120, "message du retour dans le système");
        Check(Me.InTheatre(solar) && Message("Retour dans le système solaire") != null, "Graine d'essaim : retour dans le système, le message le dit");

        // Earth and orbit lost together: the system alone keeps the player in.
        Submit(Command.Delete(me, Own(e => e.Kind == EntityKind.Building && ((e.Theatre == earth && Sim.BuildingDef(e).IsHeadquarters)
            || (e.Theatre == orbit && Sim.BuildingDef(e).Key == GameContent.OrbitalDockKey))).Select(e => e.Id).ToArray()));
        await Until(() => !Me.InTheatre(earth) && !Me.InTheatre(orbit), 60, "perte de la Terre et de l'orbite");
        await Until(() => Message("« Terre » perdue") != null, 120, "message de la Terre perdue");
        var earthLost = Message("« Terre » perdue");
        string earthText = (earthLost?.GetChild(0) as Label)?.Text ?? "";
        Check(!Me.Defeated && earthText.Contains("Navette de retour") && earthText.Contains("Capsule de retour"),
              $"Terre perdue, système seul : le message passe par la Navette puis la Capsule ({earthText})");
        Check(Hud.GuideShown is { Action: Ui.GuideAction.SelectBuilding, Key: GameContent.StellarForgeKey } back && back.Map == solar && back.Text.Contains("Navette de retour"),
              $"système seul : le guide mène à la Navette de retour, à la Forge ({Hud.GuideShown?.Text})");
        await Until(() => Hud.Tabs?.StateOf(earth) == "perdue" && Hud.Tabs.StateOf(orbit) == "perdue" && Hud.Tabs.StateOf(solar) == "affiché", 60,
            "onglets : Terre et orbite perdues, système tenu");
        await Frames(2);
        LayoutCheck("âge 3, système seul");
        Save(Shot("age3-client-systeme-seul"));

        Submit(Command.Resign(1));
        await Until(() => _match.EndScreen != null, 600, "écran de fin");
        await Frames(10);
        var end = _match.EndScreen;
        Check(end != null && FindControl(end, c => c is Label { Text: "Part du Soleil captée (maximum)" }) != null
              && FindControl(end, c => c is Label { Text: "Système" }) != null,
              "écran de fin à trois cartes : part du Soleil captée, cartes tenues en noms courts (Système)");
        Save(Shot("age3-client-fin"));
        if (end == null) return;
        end.ShowTab(3);
        await Frames(5);
        Check(end.Pages[3] is GridContainer { Columns: 3 } page && page.GetChildCount() == 6, "écran de fin, énergie : six courbes, dont la part du Soleil et le Flux");
        Save(Shot("age3-client-fin-energie"));
    }
}
