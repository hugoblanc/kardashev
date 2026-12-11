using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The market of the Centre d'affaires, the split of the workers, and the gift to an ally (Simulation.Market.cs,
/// elements 9 and 12 of manques-genre.md). The gift needs an ally: it restarts a 2 against 2 match, then the self-test's own.
/// </summary>
public sealed partial class SelfTest
{
    private async Task Market(Entity hq)
    {
        var business = Own(e => e.Kind == EntityKind.Building && e.IsComplete && Sim.BuildingDef(e).Key == Sim.Content.Market.BuildingKey).FirstOrDefault()
                       ?? await BuildForTest(hq, Sim.Content.Market.BuildingKey);
        if (business == null) return;
        var rules = Sim.Content.Market;
        In.Select(new[] { business.Id });
        In.CenterOnSelection();
        await Frames(6);
        foreach (var good in rules.Goods)
            foreach (bool buy in new[] { true, false })
            {
                int slot = Hud.MarketSlot(good, buy);
                string head = buy ? $"Acheter {rules.LotSize} {StockStyle.Lower(good)} pour {Sim.MarketBuyCost(MatchScene.LocalPlayer, good)} crédits"
                    : $"Vendre {rules.LotSize} {StockStyle.Lower(good)} pour {Sim.MarketSellGain(MatchScene.LocalPlayer, good)} crédits";
                Check(Slot(slot) is { Disabled: false } b && b.CurrentTooltip.StartsWith(head) && b.CurrentTooltip.Contains("commission"),
                      $"Centre d'affaires, touche {CommandGrid.Label(slot)} : « {head} », cours et commission en infobulle");
            }
        var line = FindControl(Hud, c => c is Label l && l.Text.StartsWith("Marché, en crédits")) as Label;
        Check(line != null && line.Text.Contains("Nourriture achat 130, vente 70"), $"panneau du Centre d'affaires : les cours ({line?.Text})");

        // A key buys one lot: the price goes up; Shift sells five: the price goes down five steps.
        int buySlot = Hud.MarketSlot(ResourceKind.Materials, true), sellSlot = Hud.MarketSlot(ResourceKind.Food, false);
        int materialsPrice = Me.MarketPrice(rules, ResourceKind.Materials), foodPrice = Me.MarketPrice(rules, ResourceKind.Food);
        var credits = Me.Credits;
        Key(CommandGrid.PhysicalKeys[buySlot]);
        await Ticks(2);
        Check(Me.MarketPrice(rules, ResourceKind.Materials) >= materialsPrice + rules.PriceStep - 1 && Me.Credits < credits,
              $"{CommandGrid.Label(buySlot)} : un lot de matériaux acheté, le cours monte ({materialsPrice} puis {Me.MarketPrice(rules, ResourceKind.Materials)})");
        Key(CommandGrid.PhysicalKeys[sellSlot], shift: true);
        await Ticks(2);
        Check(Me.MarketPrice(rules, ResourceKind.Food) <= foodPrice - 5 * rules.PriceStep + 1,
              $"Maj + {CommandGrid.Label(sellSlot)} : cinq lots de nourriture vendus, le cours baisse ({foodPrice} puis {Me.MarketPrice(rules, ResourceKind.Food)})");
        await Frames(4);
        if (Slot(buySlot) is { } button)
        {
            var at = button.GetGlobalRect().GetCenter();
            Move(at + new Vector2(-2, 0));
            Move(at);
            await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
            Save(Shot("marche"));
            Move(new Vector2(700, 300));
        }
    }

    /// <summary>The split of the workers under the idle counters: one count per activity, adding up to every worker.</summary>
    private async Task Workforce()
    {
        await Frames(20);
        var panel = Hud.Workforce;
        int workers = Own(e => e.Kind == EntityKind.Unit && e.Theatre == Kardashev.Sim.Simulation.Ground && Sim.UnitDef(e).CanGather).Count();
        var groups = panel.Groups;
        Check(panel.Visible && groups.Sum(g => g.Ids.Count) == workers
              && groups.Any(g => g.Caption == "Nourriture") && groups.Any(g => g.Caption == "Matériaux") && groups.Any(g => g.Caption == "Inactifs"),
              $"répartition des ouvriers : {string.Join(", ", groups.Select(g => $"{g.Caption} {g.Ids.Count}"))} pour {workers} ouvriers");
        var gathering = groups.Where(g => g.Activity == WorkforcePanel.Activity.Gathering && g.Ids.Count > 0).ToList();
        Check(gathering.Count > 0 && gathering.All(g => g.Ids.All(id => Sim.Get(id) is { Order: OrderKind.Gather or OrderKind.ReturnCargo })),
              "répartition des ouvriers : ceux comptés sur une ressource récoltent");
        var chip = FindControl(panel, c => c is Button b && b.TooltipText.StartsWith("Matériaux")) as Button;
        if (chip != null && groups.First(g => g.Caption == "Matériaux").Ids is { Count: > 0 } miners)
        {
            Click(chip.GetGlobalRect().GetCenter());
            await Frames(3);
            Check(In.Selection.OrderBy(i => i).SequenceEqual(miners.OrderBy(i => i)), $"clic sur la pastille Matériaux : ses {miners.Count} ouvriers sélectionnés");
        }
        else Check(false, "répartition des ouvriers : pastille Matériaux cliquable");
        Save(Shot("repartition-ouvriers"));
    }

    /// <summary>A 2 against 2 match: the "Donner" button of the ally, the gift panel, a gift sent, then back to the self-test's match.</summary>
    private async Task DonationChecks()
    {
        var original = _match.Options;
        try
        {
            await Restart(original with
            {
                Seats = [new("usa", 0, null), new("china", 1, Kardashev.Bots.BotLevel.Easy), new("china", 0, Kardashev.Bots.BotLevel.Easy), new("usa", 1, Kardashev.Bots.BotLevel.Easy)],
            });
            const int ally = 2;
            var players = Hud.PlayersShown;
            var gift = players?.GiftButtonOf(ally);
            Check(gift is { Visible: true } && players!.GiftButtonOf(1) == null && players.GiftButtonOf(3) == null,
                  "partie en équipes : bouton « Donner » pour l'allié seulement");
            if (gift == null) return;
            Click(gift.GetGlobalRect().GetCenter());
            await Frames(4);
            var panel = Hud.Donate;
            Check(panel is { Visible: true, Ally: ally }, "« Donner » : le panneau de don s'ouvre pour cet allié");
            if (panel == null) return;
            var allyFood = Sim.Players[ally].Food;
            var send = panel.SendButton(ResourceKind.Food, 500);
            Click(send.GetGlobalRect().GetCenter());
            await Ticks(2);
            await Frames(2);
            Check(Sim.Players[ally].Food >= allyFood + Kardashev.Sim.Math.Fix.FromInt(500), $"don de 500 nourriture : l'allié les reçoit ({allyFood.ToIntFloor()} puis {Sim.Players[ally].Food.ToIntFloor()})");
            Check(FindControl(Hud, c => c is Label l && l.Text.StartsWith("Don envoyé : 500 nourriture")) != null, "don : message de confirmation");
            Move(send.GetGlobalRect().GetCenter());
            await Frames(10);
            Save(Shot("don"));
            Key(Godot.Key.Escape);
            await Frames(3);
            Check(!panel.Visible, "Échap ferme le panneau de don");
        }
        finally { await Restart(original); }
    }
}
