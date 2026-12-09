using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Net.Replays;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Finitions de l'âge 2: the direct "orbite" start, a save and reload of a match on two maps, and a match played to a
/// victory by the First Petal, from the guide's click to the end screen.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age2OrbitStart()
    {
        const int earth = Kardashev.Sim.Simulation.Ground;
        int me = MatchScene.LocalPlayer;
        await Restart(_match.Options with { Theatre = null, MaxAge = 2, Scenario = Kardashev.Sim.Scenarios.ScenarioCatalog.Orbit.Key });
        int orbit = Sim.TheatreIndex(MatchScene.OrbitTheatre);
        var tabs = Hud.Tabs;
        Check(orbit >= 0 && _match.Views.Several && tabs != null && !tabs.TabButton(orbit).Disabled && Sim.Players.All(p => p.InTheatre(orbit) && p.InTheatre(earth)),
              "départ « orbite » : deux cartes, l'onglet de l'orbite ouvert, chaque joueur tient la Terre et son Dock");
        Check(Hud.GuideShown is { } g && g.Text.Contains("Premier Pétale") && g.Map == orbit, $"départ « orbite » : sur Terre, le guide mène au Premier Pétale ({Hud.GuideShown?.Text})");
        LayoutCheck("départ orbite");
        Save(Shot("age2-depart-orbite"));

        await Age2PageButton();
        await TwoMapSaveRoundTrip(orbit);
        await PetalVictory(orbit, me);
    }

    /// <summary>F5 then F9 on a match that holds two maps: the reload has both, the same state, and a view for each.</summary>
    private async Task TwoMapSaveRoundTrip(int orbit)
    {
        UseTestQuickSave();
        _match.Driver.Speed = 4;
        await Ticks(Kardashev.Sim.Simulation.TicksPerSecond * 5);
        _match.Driver.Speed = 1;
        _match.Driver.Paused = true;
        if (System.IO.File.Exists(QuickSave.QuickPath)) System.IO.File.Delete(QuickSave.QuickPath);
        Key(Godot.Key.F5);
        await Until(() => System.IO.File.Exists(QuickSave.QuickPath), 30, "sauvegarde d'une partie à deux cartes");
        if (System.IO.File.Exists(QuickSave.QuickPath))
        {
            var restored = SaveGame.Load(QuickSave.QuickPath).Restore(Sim.Content);
            Check(restored.Theatres.Count == 2 && restored.Tick == Sim.Tick && restored.ComputeHash() == Sim.ComputeHash(),
                  $"sauvegarde à deux cartes rejouée : {restored.Theatres.Count} cartes, tick {restored.Tick}, même empreinte");
        }
        _match.Driver.Paused = false;

        int savedTick = Sim.Tick;
        var before = _match;
        var main = (Main)_match.GetParent();
        Reparent(main);
        Key(Godot.Key.F9);
        await Until(() => main.CurrentMatch is { } m && m != before, 120, "reprise de la partie à deux cartes");
        if (main.CurrentMatch is { } reloaded && reloaded != before) _match = reloaded;
        await Frames(5);
        _match.Camera.EdgeScroll = false;
        Check(_match != before && Sim.Tick >= savedTick && Sim.Theatres.Count == 2 && _match.Views.Several && Hud.Tabs is { } t && !t.TabButton(orbit).Disabled
              && Sim.Entities.Count(e => e.Alive && e.Theatre == orbit && e.Kind == EntityKind.Building && Sim.BuildingDef(e).Key == GameContent.OrbitalDockKey) == Sim.Players.Count,
              $"F9 : partie à deux cartes reprise au tick {savedTick}, une vue et un onglet par carte, les Docks en place");
    }

    /// <summary>
    /// The guide sends the idle Cargos to the L1 slot; the Petal goes up, counts down under the guide's eye, and wins:
    /// the end screen says so. The opponent is passive in the selftest, so nothing comes to destroy it.
    /// </summary>
    private async Task PetalVictory(int orbit, int me)
    {
        var views = _match.Views;
        var cargos = Own(e => e.Theatre == orbit && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.CargoKey).Select(e => e.Id).ToArray();
        Check(Hud.GuideShown is { Action: Ui.GuideAction.Build, Key: GameContent.PetalKey } g && g.Map == orbit, $"guide sur Terre : bâtir le Premier Pétale, sur l'orbite ({Hud.GuideShown?.Text})");
        // On the orbit too, the affordable Petal comes before the idle Cargos and the fleet.
        Key(MatchScene.SwitchKey);
        await Until(() => views.Current == orbit, 60, "F6 vers l'orbite");
        await Settled();
        Check(Hud.GuideShown is { Action: Ui.GuideAction.Build, Key: GameContent.PetalKey }, $"guide sur l'orbite : le Premier Pétale passe avant les Cargos inactifs ({Hud.GuideShown?.Text})");
        Click(Hud.GuideCard.GetGlobalRect().GetCenter());
        await Until(() => views.Current == orbit && Sim.FindPetal(me) != null, 120, "clic sur le guide : chantier du Pétale");
        var site = Sim.PetalSite(me)!.Value;
        var petal = Sim.FindPetal(me);
        Check(views.Current == orbit && petal != null && petal.TileX == site.TileX && petal.TileY == site.TileY && cargos.All(id => Sim.Get(id)?.Order == OrderKind.Build),
              "clic sur le guide : l'orbite affichée, les Cargos inactifs partent bâtir le Pétale sur notre emplacement de L1");
        if (petal == null) return;

        _match.Driver.Speed = 30;
        await Until(() => Me.PetalActive, 20000, "Pétale achevé");
        _match.Driver.Speed = 1;
        await Until(() => Hud.GuideShown?.Text.StartsWith("Défendez votre Premier Pétale") == true && Hud.PetalBannersShown.Contains(me), 120, "décompte du Pétale affiché");
        Check(Me.PetalActive && Hud.PetalBannersShown.Contains(me) && Hud.GuideShown?.Text.StartsWith("Défendez votre Premier Pétale") == true,
              $"Pétale achevé : décompte en haut, le guide dit de le défendre ({Hud.GuideShown?.Text})");
        In.Select([petal.Id]);
        _match.Camera.JumpTo(SimBridge.ToWorld(petal.Position));
        await Frames(20);
        LayoutCheck("Pétale en décompte");
        Save(Shot("age2-petale-decompte"));

        _match.Driver.Speed = 30;
        await Until(() => _match.EndScreen != null, 20000, "victoire par le Pétale");
        _match.Driver.Speed = 1;
        await Frames(10);
        var end = _match.EndScreen;
        Check(Sim.IsOver && Sim.Victory == Kardashev.Sim.VictoryKind.Petal && Sim.WinningTeam == Me.Team && end != null
              && FindControl(end, c => c is Label l && l.Text == "Votre Premier Pétale a tenu : l'essaim de Dyson est lancé.") != null,
              "victoire par le Pétale : l'écran de fin dit que l'essaim de Dyson est lancé");
        Save(Shot("age2-fin-petale"));
    }
}
