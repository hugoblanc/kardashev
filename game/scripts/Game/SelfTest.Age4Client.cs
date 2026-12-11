using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Net.Replays;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The client follows four maps (lot 5b of plan-technique-age4.md), from the real "galaxie" start: the galaxy's top bar
/// (Flux, Exotic matter, « Étoiles tenues : n / seuil » with the index in its tooltip, no Kardashev box), the menu's bubble
/// of age 4 still out of reach, the galaxy's guide from every map, a star held then lost announced with the galaxy's name,
/// F5 then F9 on four maps, the ways back the guide gives when the system then the galaxy are lost, and the end screen's
/// galaxy tab (arrivals, civilisation record, stars held). Captures age4-client-*.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4ClientFollows()
    {
        await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), solar = Sim.TheatreIndex(GameContent.SolarTheatre);
        if (galaxy < 0 || solar < 0 || Hud.Tabs == null) { Check(false, "départ « galaxie » : quatre cartes et leurs onglets"); return; }
        await ShowMap(galaxy);
        await Settled();
        MenuBubbleOfAge4();
        Check(Message("étoile") == null, "départ « galaxie » : aucune alerte d'étoile pour la position de départ");
        GalaxyTopBar();
        Check(Hud.GuideShown is { Action: Ui.GuideAction.Build, Key: GameContent.StellarCollectorKey } g && g.Map == galaxy && g.Text.StartsWith("Posez un Collecteur stellaire"),
              $"galaxie : le guide demande un premier Collecteur stellaire près de notre étoile ({Hud.GuideShown?.Text})");
        LayoutCheck("âge 4, galaxie");
        Save(Shot("age4-client-barre"));

        await ShowMap(Kardashev.Sim.Simulation.Ground);
        var items = Hud.TopBarItems().ToList();
        Check(Hud.GuideShown is { Map: var m } && m == galaxy && items.Contains("Kardashev") && !items.Contains(Ui.Hud.StarsTitle),
              $"Terre, âge 4 : le guide mène à la galaxie, la barre garde la case Kardashev ({Hud.GuideShown?.Text} ; {string.Join(", ", items)})");
        await StarHeldThenLost(galaxy);
        await FourMapSaveRoundTrip(galaxy);
        await WaysBackFromGalaxy(galaxy, solar);
        await Age4EndScreen();
    }

    /// <summary>The menu keeps age 4 out of reach (lot 10a opens it), but its bubble already tells the victories and the duration.</summary>
    private void MenuBubbleOfAge4()
    {
        string tip = Ui.MatchSetupPanel.MaxAgeTip(4);
        Check(Ui.MatchSetupPanel.ClientMaxAge == 3 && tip.Contains("bras galactique") && tip.Contains("Type III") && tip.Contains("Transcendance")
              && tip.Contains("1 h 30") && Ui.MatchSetupPanel.MaxAgeTip(3).Contains("Durée estimée"),
              "menu : âge 4 toujours grisé, sa bulle dit les trois victoires et la durée, chaque âge dit la sienne");
    }

    /// <summary>The galaxy's two stocks, the stars held instead of the index, the rest behind « Autres stocks », on two rows.</summary>
    private void GalaxyTopBar()
    {
        var items = Hud.TopBarItems().ToList();
        string flux = Ui.StockStyle.Title(ResourceKind.Flux), exotic = Ui.StockStyle.Title(ResourceKind.ExoticMatter);
        Check(items.Take(3).SequenceEqual([flux, exotic, Ui.Hud.StarsTitle]) && items[3].StartsWith("Autres stocks") && items[4] == "Population"
              && !items.Contains("Kardashev") && !items.Contains("Soleil capté") && items.Count == 8,
              $"galaxie : Flux, Matière exotique, Étoiles tenues en tête, ni Kardashev ni Soleil capté ({string.Join(", ", items)})");
        Check(Hud.StarsText == $"{Sim.StarsHeld(MatchScene.LocalPlayer)} / {Sim.TypeIIIThreshold}" && Hud.StarsText.StartsWith("0 /"),
              $"galaxie : « Étoiles tenues : n / seuil » ({Hud.StarsText})");
        float barHeight = Hud.LayoutBoxes().First(b => b.Name == "barre du haut").Box.Size.Y;
        var grid = Me.EconomyIn(Kardashev.Sim.Simulation.Ground);
        Check(barHeight < 64 && Hud.EnergyText == $"{grid.EnergyProduced} / {grid.EnergyConsumed} MW",
              $"galaxie : barre sur deux rangées ({barHeight} px), la case Énergie montre le réseau de la Terre ({Hud.EnergyText})");
    }

    /// <summary>
    /// A Collector by our home star, raised while the Earth is shown: the alert names the galaxy and leads there, the bar
    /// counts the star, the tooltip tells the index. Then it is pulled down with the galaxy shown: « Étoile perdue », without
    /// the name of the map on screen.
    /// </summary>
    private async Task StarHeldThenLost(int galaxy)
    {
        int me = MatchScene.LocalPlayer;
        var t = Sim.Theatres[galaxy];
        int def = Sim.Content.Buildings.IndexOf(GameContent.StellarCollectorKey), size = Sim.Content.Buildings[def].Size;
        var star = t.Stars.First(s => s.Seat == me && s.Kind == Kardashev.Sim.World.StarKind.YellowDwarf);
        var fog = _match.Views.Views[galaxy].Fog;
        int cx = star.Centre.TileX, cy = star.Centre.TileY, r = star.Outer;
        var spots = Enumerable.Range(0, (2 * r + 1) * (2 * r + 1)).Select(i => (X: cx - r + i % (2 * r + 1), Y: cy - r + i / (2 * r + 1)))
            .Where(p => fog.IsExplored(p.X, p.Y) && fog.IsExplored(p.X + size - 1, p.Y + size - 1) && Sim.CanBuildAt(me, galaxy, def, p.X, p.Y)).ToList();
        var replicators = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ReplicatorKey).Select(e => e.Id).ToArray();
        Check(spots.Count > 0 && replicators.Length > 0, $"galaxie : une place explorée dans le disque de notre étoile ({spots.Count}) et des Réplicateurs ({replicators.Length})");
        if (spots.Count == 0 || replicators.Length == 0) return;
        Submit(Command.Build(me, replicators, def, spots[0].X, spots[0].Y));
        _match.Driver.Speed = 20;
        await Until(() => Sim.StarsHeld(me) >= 1, 3000, "Collecteur achevé, étoile tenue");
        _match.Driver.Speed = 1;
        await Until(() => Message("étoile tenue") != null, 60, "alerte de l'étoile tenue");
        string held = (Message("étoile tenue")?.GetChild(0) as Label)?.Text ?? "";
        Check(_match.Views.Current == Kardashev.Sim.Simulation.Ground && held.StartsWith("Bras galactique : étoile tenue, 1 /") && held.Contains("Clic : y aller"),
              $"Terre affichée, étoile tenue : l'alerte commence par le nom de la galaxie et y mène ({held})");
        LayoutCheck("âge 4, alerte");
        Save(Shot("age4-client-alerte"));
        if (Message("étoile tenue") is not { } alert) return;
        Click(alert.GetGlobalRect().GetCenter());
        await Until(() => _match.Views.Current == galaxy, 30, "clic sur l'alerte : la galaxie");
        await Settled();
        await Until(() => Hud.StarsTip.StartsWith("Étoiles tenues par votre camp : 1 "), 120, "infobulle des étoiles tenues à jour");
        Check(Hud.StarsText == $"1 / {Sim.TypeIIIThreshold}" && Hud.StarsTip.Contains("Indice Kardashev") && Hud.StarsTip.Contains($"1 sur les {Sim.GalaxyStars} étoiles"),
              $"clic sur l'alerte : la galaxie, une étoile tenue dans la barre, l'indice et le total dans l'infobulle ({Hud.StarsText})");
        Check(Hud.GuideShown is { } next && !next.Text.StartsWith("Posez un Collecteur"), $"étoile tenue : le guide passe à la suite ({Hud.GuideShown?.Text})");
        Save(Shot("age4-client-etoile"));

        Submit(Command.Delete(me, Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Building && e.DefIndex == def).Select(e => e.Id).ToArray()));
        await Until(() => Message("Étoile perdue") != null, 120, "alerte de l'étoile perdue");
        string lost = (Message("Étoile perdue")?.GetChild(0) as Label)?.Text ?? "";
        Check(lost.StartsWith("Étoile perdue, nos Collecteurs") && Sim.StarsHeld(me) == 0,
              $"Collecteur détruit, galaxie affichée : « Étoile perdue », sans le nom de la carte affichée ({lost})");
        // The next build must not find a capture of this one.
        await Until(() => Message("étoile") == null && Message("Étoile") == null, 600, "messages d'étoile effacés");
    }

    /// <summary>F5 then F9 on a match on four maps: same state, four views and tabs, the galaxy's top bar again.</summary>
    private async Task FourMapSaveRoundTrip(int galaxy)
    {
        UseTestQuickSave();
        _match.Driver.Paused = true;
        if (System.IO.File.Exists(QuickSave.QuickPath)) System.IO.File.Delete(QuickSave.QuickPath);
        Key(Godot.Key.F5);
        await Until(() => System.IO.File.Exists(QuickSave.QuickPath), 30, "sauvegarde d'une partie à quatre cartes");
        if (System.IO.File.Exists(QuickSave.QuickPath))
        {
            var restored = SaveGame.Load(QuickSave.QuickPath).Restore(Sim.Content);
            Check(restored.Theatres.Count == 4 && restored.Tick == Sim.Tick && restored.ComputeHash() == Sim.ComputeHash(),
                  $"F5 à quatre cartes rejoué : {restored.Theatres.Count} cartes, tick {restored.Tick}, même empreinte");
        }
        _match.Driver.Paused = false;

        int savedTick = Sim.Tick;
        var before = _match;
        var main = (Main)_match.GetParent();
        Reparent(main);
        Key(Godot.Key.F9);
        await Until(() => main.CurrentMatch is { } m && m != before, 120, "reprise de la partie à quatre cartes");
        if (main.CurrentMatch is { } reloaded && reloaded != before) _match = reloaded;
        _match.Driver.Submitted += _sent.Add;
        await Frames(5);
        _match.Camera.EdgeScroll = false;
        var tabs = Hud.Tabs;
        Check(_match != before && Sim.Tick >= savedTick && Sim.Theatres.Count == 4 && _match.Views.Views.Count == 4 && tabs != null
              && Enumerable.Range(0, 4).All(t => !tabs.TabButton(t).Disabled)
              && Sim.Entities.Count(e => e.Alive && e.Theatre == galaxy && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.CitadelKey) == Sim.Players.Count,
              $"F9 : partie à quatre cartes reprise au tick {savedTick}, une vue et un onglet par carte, les Citadelles en place");
        if (tabs == null) return;
        await ShowMap(galaxy);
        Check(Hud.TopBarItems().Skip(2).FirstOrDefault() == Ui.Hud.StarsTitle && Hud.StarsText == $"0 / {Sim.TypeIIIThreshold}" && Hud.GuideShown?.Map == galaxy,
              $"F9 : la galaxie garde sa barre ({Hud.StarsText}) et son guide ({Hud.GuideShown?.Text})");
        Check(Message("étoile") == null, "F9 : la partie reprise n'annonce aucune étoile");
        Save(Shot("age4-client-rechargee"));
    }

    /// <summary>
    /// The system lost while the galaxy is held: the guide sends to the Citadel's Vaisseau de retour, which brings it back.
    /// Then the galaxy lost: the guide sends to the Forge's Graine galactique.
    /// </summary>
    private async Task WaysBackFromGalaxy(int galaxy, int solar)
    {
        int me = MatchScene.LocalPlayer;
        Submit(Command.Delete(me, Own(e => e.Theatre == solar && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.StellarForgeKey).Select(e => e.Id).ToArray()));
        await Until(() => !Me.InTheatre(solar), 60, "perte du système");
        await Frames(3);
        Check(Hud.GuideShown is { Action: Ui.GuideAction.SelectBuilding, Key: GameContent.CitadelKey } g && g.Map == galaxy && g.Text.Contains("Vaisseau de retour"),
              $"système perdu, galaxie tenue : le guide mène au Vaisseau de retour, à la Citadelle ({Hud.GuideShown?.Text})");
        var citadel = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.CitadelKey).First();
        Submit(Command.Train(me, citadel.Id, Sim.Content.Units[GameContent.GalacticReturnKey].Index));
        _match.Driver.Speed = 30;
        await Until(() => Me.InTheatre(solar), 3000, "retour dans le système par le Vaisseau");
        _match.Driver.Speed = 1;

        Submit(Command.Delete(me, Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.CitadelKey).Select(e => e.Id).ToArray()));
        await Until(() => !Me.InTheatre(galaxy), 60, "perte de la galaxie");
        await Until(() => Hud.Tabs?.StateOf(galaxy) == "perdu, affiché", 60, "onglet de la galaxie perdu");
        // What stood there dies with the Citadel and is removed a tick later: the bar's population follows.
        await Until(() => Me.EconomyIn(galaxy).PopUsed == 0, 60, "population de la galaxie perdue à zéro");
        await Frames(2);
        Check(!Me.Defeated && Hud.GuideShown is { Action: Ui.GuideAction.SelectBuilding, Key: GameContent.StellarForgeKey } s && s.Map == solar && s.Text.Contains("Graine galactique"),
              $"galaxie perdue : le guide mène à la Graine galactique, à la Forge ({Hud.GuideShown?.Text})");
        LayoutCheck("âge 4, galaxie perdue");
        Save(Shot("age4-client-galaxie-perdue"));
    }

    /// <summary>The opponent resigns: the end screen has the galaxy's tab, with each arrival, the civilisation record and the stars held.</summary>
    private async Task Age4EndScreen()
    {
        Submit(Command.Resign(1));
        await Until(() => _match.EndScreen != null, 600, "écran de fin");
        await Frames(10);
        var end = _match.EndScreen;
        if (end == null) return;
        Check(FindControl(end, c => c is Label { Text: "Cartes tenues à la fin" }) != null, "écran de fin à quatre cartes : cartes tenues à la fin");
        LayoutCheck("âge 4, écran de fin");
        Save(Shot("age4-client-fin"));
        int tab = end.Tabs.Count - 1;
        end.ShowTab(tab);
        await Frames(5);
        var page = end.Pages[tab];
        Check(end.Tabs.Count == Ui.EndScreen.TabNames.Length + 1 && end.Tabs[tab] == Ui.EndScreen.GalaxyTabName && page.Visible
              && FindControl(page, c => c is Label { Text: "Arrivée dans la galaxie" }) != null && FindControl(page, c => c is Label { Text: "départ" }) != null
              && FindControl(page, c => c is Label { Text: "Bilan de civilisation" }) != null && FindControl(page, c => c is Label { Text: "Étoiles tenues (maximum)" }) != null
              // The curve shows once a star was held at a sample (every few seconds); the short hold of this test may fall between two.
              && (FindControl(page, c => c is Ui.StatChart) != null) == Sim.Players.Any(p => _match.Stats.Of(p.Index) is { } s && s.Any(x => x.Stars > 0)),
              "écran de fin, onglet Galaxie : arrivées (« départ »), bilan de civilisation, courbe des étoiles tenues dès qu'une étoile a été tenue");
        var need = page.GetCombinedMinimumSize();
        Check(need.Y <= page.Size.Y + 1 && need.X <= page.Size.X + 1, $"écran de fin, onglet Galaxie : la page tient dans son cadre ({need} dans {page.Size})");
        var small = Ui.UiTheme.TextsTooSmall(end);
        Check(small.Count == 0, $"écran de fin, onglet Galaxie : aucun texte sous {Ui.UiTheme.MinTextSize}" + (small.Count > 0 ? " - " + string.Join(" ; ", small.Take(6)) : ""));
        Save(Shot("age4-client-fin-galaxie"));
    }
}
