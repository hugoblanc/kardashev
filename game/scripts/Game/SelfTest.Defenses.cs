using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Defending the base (rapport-defenses.md): the « Défense » page of a worker's grid at age 1, the Tourelle's button and
/// tooltip, the Tourelle built with its range ring and its shelter line, then F7 sends every worker to shelter and F8 back
/// to work.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Defenses(Entity hq)
    {
        var worker = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanBuild).First();
        In.Select(new[] { worker.Id });
        await Frames(4);
        int pageSlot = CommandGrid.Slots - 1, towerSlot = CommandGrid.SlotOf[GameContent.TowerKey];
        var page = Slot(pageSlot);
        Check(page != null && page.CostBbcode.Contains("Défense") && page.Badge?.Invoke() == "" && page.CurrentTooltip.Contains("Tourelle de défense"),
              $"âge 1 : bouton « Défense » en {CommandGrid.Label(pageSlot)}, sans pastille ({page?.CostBbcode})");
        // Read now: the page key rebuilds the grid and frees this button.
        string pageTip = page?.CurrentTooltip ?? "";
        Key(CommandGrid.PhysicalKeys[pageSlot]);
        await Frames(3);
        var tower = Slot(towerSlot);
        Check(tower != null && tower.CurrentTooltip.StartsWith("Tourelle de défense") && tower.CurrentTooltip.Contains("artillerie")
              && tower.CurrentTooltip.Contains("infanterie") && Slot(pageSlot)?.CostBbcode.Contains("Retour") == true,
              $"page Défense : la Tourelle en {CommandGrid.Label(towerSlot)}, ce qu'elle contre et ce qui la brise en infobulle");
        var age2 = Sim.Content.Buildings.All.Where(b => b.Age > 1 && b.Theatre == GameContent.GroundTheatre)
            .Where(b => CommandGrid.SlotOf.TryGetValue(b.Key, out int s) && Slot(s)?.CurrentTooltip.StartsWith(b.Name) == true).Select(b => b.Name).ToList();
        Check(age2.Count == 0, $"page Défense à l'âge 1 : aucun bâtiment de l'âge 2 ({string.Join(", ", age2)})");
        // A nation's own building of the Earth (France's Centrale nucléaire) shares this page from age 1.
        string nation = Sim.Players[MatchScene.LocalPlayer].Nation;
        foreach (var own in Sim.Content.Buildings.All.Where(b => b.Nation == nation && b.Theatre == GameContent.GroundTheatre && b.Age <= 1))
        {
            var button = CommandGrid.SlotOf.TryGetValue(own.Key, out int s) ? Slot(s) : null;
            Check(button != null && button.CurrentTooltip.StartsWith(own.Name) && pageTip.Contains(own.Name),
                $"page Défense : {own.Name}, propre à la nation, en {(button == null ? "?" : CommandGrid.Label(s))} et nommée par le bouton de page");
            Save(Shot("page-defense-nation"));
        }
        if (tower != null)
        {
            var at = tower.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("tourelle-infobulle"));
            Move(new Vector2(700, 300));
        }
        Key(CommandGrid.PhysicalKeys[pageSlot]);
        await Frames(3);
        Check(Slot(CommandGrid.SlotOf["housing"]) != null, "touche de page encore : retour aux bâtiments de l'âge 1");

        if (!Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == "barracks").Any()) await BuildForTest(hq, "barracks");
        var built = await BuildForTest(hq, GameContent.TowerKey);
        if (built == null) return;
        In.Select(new[] { built.Id });
        In.CenterOnSelection();
        await Frames(10);
        var line = FindControl(Hud, c => c is Label l && l.Text.Contains("Abrités : 0 / 5")) as Label;
        Check(line != null, "panneau de la Tourelle : ses abrités (0 / 5)");
        Check(Hud.Rings.Drawn.Any(d => d.Kind == "bâtiment" && d.Key == GameContent.TowerKey), "Tourelle sélectionnée : son cercle de portée");
        Save(Shot("tourelle"));

        var workers = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanGather).Select(e => e.Id).ToList();
        Key(Hud.AlertKey);
        await Until(() => Shelters().Sum(b => b.Occupants.Count) >= System.Math.Min(workers.Count, 15), 1500, "ouvriers à l'abri");
        int inside = Shelters().Sum(b => b.Occupants.Count);
        Check(inside >= System.Math.Min(workers.Count, 15) && built.Occupants.Count > 0,
              $"{Hud.AlertKey} : les ouvriers courent aux abris ({inside} dedans, {built.Occupants.Count} dans la Tourelle)");
        In.Select(new[] { built.Id });
        await Frames(6);
        var sortir = Slot(Hud.UngarrisonSlot);
        Check(sortir != null && sortir.Badge?.Invoke() == built.Occupants.Count.ToString(), $"bouton « sortir » : le nombre d'abrités ({sortir?.Badge?.Invoke()})");
        Save(Shot("tourelle-abris"));

        Key(Hud.AllClearKey);
        await Until(() => Shelters().All(b => b.Occupants.Count == 0), 300, "abris vidés");
        await Ticks(2);
        int back = Own(e => e.Kind == EntityKind.Unit && Sim.UnitDef(e).CanGather && e.Order is OrderKind.Gather or OrderKind.ReturnCargo or OrderKind.Build or OrderKind.Repair).Count();
        Check(Shelters().All(b => b.Occupants.Count == 0) && back >= inside / 2, $"{Hud.AllClearKey} : fin d'alerte, les abris se vident et {back} ouvriers retournent au travail");
    }

    private System.Collections.Generic.List<Entity> Shelters() =>
        Own(e => e.Kind == EntityKind.Building && Sim.BuildingDef(e).GarrisonSlots > 0).ToList();
}
