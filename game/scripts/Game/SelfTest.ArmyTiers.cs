using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The army tiers (M8): the Base militaire shows its two lines on B and N, the attack tier is bought by its key, the button
/// moves on to the next tier, the building's panel says where the lines stand, and a soldier's sheet shows the new damage.
/// </summary>
public sealed partial class SelfTest
{
    private async Task ArmyTiers(Entity hq)
    {
        Key(Godot.Key.Escape);
        await Frames(2);
        var barracks = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == "barracks").FirstOrDefault()
                       ?? await BuildForTest(hq, "barracks");
        if (barracks == null) return;
        var first = Sim.Content.Techs[GameContent.ArmyTierKey("infantry", true, 1)];
        var second = Sim.Content.Techs[GameContent.ArmyTierKey("infantry", true, 2)];
        var armor = Sim.Content.Techs[GameContent.ArmyTierKey("infantry", false, 1)];
        // Research of the Base militaire still running (none expected) or a short purse would make the key do nothing.
        _match.Driver.Speed = 20;
        await Until(() => barracks.ResearchQueue.Count == 0 && Me.CanAfford(Sim.TechCost(MatchScene.LocalPlayer, first)), 3000, "Base militaire libre, palier payable");
        _match.Driver.Speed = 1;

        In.Select([barracks.Id]);
        In.CenterOnSelection();
        await Frames(4);
        var attackButton = Slot(Hud.AttackTierSlot);
        var armorButton = Slot(Hud.ArmorTierSlot);
        Check(attackButton != null && attackButton.TooltipText == first.Name && attackButton.Badge?.Invoke() == "I" && !attackButton.Disabled
              && attackButton.CurrentTooltip.Contains("Palier d'armée 1 sur 3") && attackButton.CurrentTooltip.Contains("Durée : 40 s")
              && attackButton.CurrentTooltip.Contains("Tourelle"),
              $"Base militaire : {first.Name} en {CommandGrid.Label(Hud.AttackTierSlot)}, palier I, effet, durée et Tourelle en infobulle");
        Check(armorButton != null && armorButton.TooltipText == armor.Name && armorButton.CurrentTooltip.Contains("Gilets pare-balles"),
              $"Base militaire : {armor.Name} en {CommandGrid.Label(Hud.ArmorTierSlot)}, cumul avec les Gilets pare-balles en infobulle");
        var line = FindControl(Hud, c => c is Label l && l.Text.StartsWith("Paliers de l'infanterie")) as Label;
        Check(line != null && line.Text.Contains("Armement 0"), $"panneau de la Base militaire : ses paliers ({line?.Text})");
        if (attackButton != null)
        {
            var at = attackButton.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("paliers-infobulle"));
            Move(new Vector2(700, 300));
        }

        Key(CommandGrid.PhysicalKeys[Hud.AttackTierSlot]);
        await Ticks(2);
        await Frames(3);
        Check(barracks.ResearchQueue.FirstOrDefault(-1) == first.Index, $"{CommandGrid.Label(Hud.AttackTierSlot)} : lance {first.Name}");
        _match.Driver.Speed = 10;
        await Until(() => Me.HasTech(first.Index), 1500, $"{first.Name} acquis");
        _match.Driver.Speed = 1;
        await Frames(4);
        In.Select([barracks.Id]);
        await Frames(4);
        attackButton = Slot(Hud.AttackTierSlot);
        Check(attackButton != null && attackButton.TooltipText == second.Name && attackButton.Badge?.Invoke() == "II"
              && attackButton.CurrentTooltip.Contains("Aujourd'hui : dégâts +15 %"),
              $"bouton du palier suivant : {second.Name} ({attackButton?.TooltipText}, pastille {attackButton?.Badge?.Invoke()})");
        line = FindControl(Hud, c => c is Label l && l.Text.StartsWith("Paliers de l'infanterie")) as Label;
        Check(line != null && line.Text.Contains("Armement I (dégâts +15 %)"), $"panneau : Armement I acquis ({line?.Text})");
        Save(Shot("paliers"));

        var soldier = Own(e => e.Kind == EntityKind.Unit && (Sim.UnitDef(e).BaseUnit ?? Sim.UnitDef(e).Key) is "infantry" or GameContent.SniperKey).FirstOrDefault();
        Check(soldier != null, "un soldat de la Base militaire pour la fiche d'unité");
        if (soldier == null) return;
        In.Select([soldier.Id]);
        In.CenterOnSelection();
        await Frames(6);
        var def = Sim.UnitDef(soldier);
        Check(Hud.UnitSheetText.Contains($"Dégâts {def.Damage} +15 %"), $"fiche du {def.Name} : dégâts +15 % ({Hud.UnitSheetText})");
        InfoFits("fiche d'unité avec palier");
        Save(Shot("paliers-fiche"));
        Key(Godot.Key.Escape);
        await Frames(2);
    }
}
