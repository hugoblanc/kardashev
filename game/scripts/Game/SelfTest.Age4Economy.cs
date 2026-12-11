using System.Linq;
using System.Threading.Tasks;
using Kardashev.Client.Ui;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

/// <summary>
/// The galaxy's economy in the real client (lot 6a of plan-technique-age4.md), on the "galaxie" start: the Replicator offers
/// the Raffinerie exotique, the Condenseur (two at most) and the Habitat galactique, paid in Flux, and the two ruin buttons,
/// greyed far from a ruin; brought to its home ruin, it studies it, and the player hears it pays.
/// Captures age4-replicateur-economie and age4-ruine-etude.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Age4Economy()
    {
        if (_match.Options.Scenario != ScenarioCatalog.Galaxy.Key || Sim.TheatreIndex(GameContent.GalaxyTheatre) < 0)
            await Restart(_match.Options with { Theatre = MatchScene.GalaxySandbox, MaxAge = 4, Scenario = ScenarioCatalog.Galaxy.Key });
        int galaxy = Sim.TheatreIndex(GameContent.GalaxyTheatre), me = MatchScene.LocalPlayer;
        await ShowMap(galaxy);
        var replicator = Own(e => e.Theatre == galaxy && e.Kind == EntityKind.Unit && Sim.UnitDef(e).Key == GameContent.ReplicatorKey).FirstOrDefault();
        if (replicator == null) { Check(false, "économie de la galaxie : un Réplicateur"); return; }
        In.Select([replicator.Id]);
        In.CenterOnSelection();
        await Frames(6);

        foreach (var key in new[] { GameContent.ExoticRefineryKey, GameContent.CondenserKey, GameContent.GalacticHabitatKey })
        {
            var def = Sim.Content.Buildings[key];
            int slot = CommandGrid.SlotOf[key];
            var button = Slot(slot);
            Check(button != null && button.CurrentTooltip.Contains(def.Name) && button.CurrentTooltip.Contains($"{def.Cost.Flux} flux")
                  && (def.MaxPerPlayer == 0 || button.CurrentTooltip.Contains("2 au plus")),
                  $"Réplicateur : {def.Name} en {CommandGrid.Label(slot)}, son prix en Flux en infobulle");
        }
        var study = Slot(CommandGrid.RuinStudySlot);
        var plunder = Slot(CommandGrid.RuinPillageSlot);
        Check(study != null && plunder != null && study.Blocker?.Invoke() == "Amenez un Réplicateur à une ruine" && plunder.CurrentTooltip.Contains("400"),
              $"Réplicateur loin d'une ruine : Étudier ({CommandGrid.Label(CommandGrid.RuinStudySlot)}) et Piller ({CommandGrid.Label(CommandGrid.RuinPillageSlot)}) grisés, le butin en infobulle");
        LayoutCheck("Réplicateur, économie de la galaxie");
        Save(Shot("age4-replicateur-economie"));

        var ruin = Sim.Ruins.FirstOrDefault(r => r.Site.Seat == me);
        if (ruin == null || study == null) { Check(false, "économie de la galaxie : notre ruine"); return; }
        Submit(Command.Move(me, [replicator.Id], ruin.Centre));
        _match.Driver.Speed = 8;
        await Until(() => Sim.InRuinReach(replicator, ruin) && replicator.Order == OrderKind.Idle, 3000, "Réplicateur à sa ruine");
        _match.Driver.Speed = 1;
        In.Select([replicator.Id]);
        In.CenterOnSelection();
        await Frames(6);
        study = Slot(CommandGrid.RuinStudySlot);
        Check(study != null && study.Blocker?.Invoke() == null, $"Réplicateur à sa ruine : Étudier permis ({study?.Blocker?.Invoke()})");
        study?.OnUse(false);
        await Ticks(2);
        Check(ruin.WorkerOf(me) == replicator.Id && !ruin.IsPlundering(me), "Étudier : le Réplicateur étudie la ruine");
        await Frames(4);
        LayoutCheck("Réplicateur qui étudie une ruine");
        Save(Shot("age4-ruine-etude"));
        _match.Driver.Speed = 30;
        await Until(() => Message("Ruine étudiée") != null, 3000, "étude de la ruine achevée");
        _match.Driver.Speed = 1;
        await Frames(3);
        Check(ruin.StudyEndsTick(me) > Sim.Tick && Slot(CommandGrid.RuinStudySlot)?.Blocker?.Invoke() == "Ruine déjà étudiée",
              "ruine étudiée : elle paie, l'alerte le dit, Étudier n'est plus permis");

        // Plundered under our eyes: the haul, the alert, and the ruin gone from the board.
        var exotic = Me.ExoticMatter;
        var plunderButton = Slot(CommandGrid.RuinPillageSlot);
        Check(plunderButton != null && plunderButton.Blocker?.Invoke() == null, $"ruine étudiée : Piller reste permis ({plunderButton?.Blocker?.Invoke()})");
        plunderButton?.OnUse(false);
        await Ticks(2);
        string line = Hud.RuinWorkText(replicator);
        Check(replicator.Order == OrderKind.Ruin && line.StartsWith("Pille la ruine"), $"panneau du Réplicateur qui pille : « {line} »");
        _match.Driver.Speed = 8;
        await Until(() => Message("Ruine pillée") != null, 3000, "pillage de la ruine");
        _match.Driver.Speed = 1;
        await Frames(6);
        var piece = _match.Views.Views[galaxy].Ruins?.SeenGone(ruin.Index);
        Check(ruin.Pillaged && Me.ExoticMatter >= exotic + Kardashev.Sim.Math.Fix.FromInt(Sim.Content.RuinPillageAmount) && piece == true
              && replicator.Order == OrderKind.Idle && Slot(CommandGrid.RuinStudySlot)?.Blocker?.Invoke() == "Amenez un Réplicateur à une ruine",
              "ruine pillée sous nos yeux : 400 Matière exotique, l'alerte, la ruine disparaît du plateau, le Réplicateur est libre");
        Save(Shot("age4-ruine-pillee"));
        In.Select([]);
        await Frames(2);
    }
}
