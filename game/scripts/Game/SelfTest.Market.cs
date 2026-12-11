using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// The market, the split of the workers, and the gift to an ally (Simulation.Market.cs,
/// elements 9 and 12 of manques-genre.md). The gift needs an ally: it restarts a 2 against 2 match, then the self-test's own.
/// </summary>
public sealed partial class SelfTest
{
    /// <summary>The "Marché" button under the Government button, its panel, a lot bought and one sold by a click.</summary>
    private async Task Market()
    {
        var rules = Sim.Content.Market;
        Check(Hud.MarketButton.Visible && Hud.MarketButton.TooltipText.Contains("surplus"), "bouton « Marché » visible dès le début, sous le Gouvernement");
        Click(Hud.MarketButton.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(Hud.MarketVisible && !Hud.GovernmentVisible, "« Marché » : le panneau s'ouvre");
        var panel = Hud.Market;
        var buy = panel.TradeButton(ResourceKind.Materials, buy: true);
        var sell = panel.TradeButton(ResourceKind.Food, buy: false);
        Check(!buy.Disabled && buy.Text == $"Acheter {rules.LotSize} : {Sim.MarketBuyCost(MatchScene.LocalPlayer, ResourceKind.Materials)} Cr"
              && sell.Text == $"Vendre {rules.LotSize} : {Sim.MarketSellGain(MatchScene.LocalPlayer, ResourceKind.Food)} Cr" && sell.TooltipText.Contains("Maj + clic"),
              $"panneau du Marché : prix d'achat et de vente ({buy.Text} | {sell.Text})");
        Check(FindControl(panel, c => c is Label l && l.Text.StartsWith($"Commission de {rules.CommissionPercent} %")) != null, "panneau du Marché : la règle de la commission et des cours");

        int materialsPrice = Me.MarketPrice(rules, ResourceKind.Materials), foodPrice = Me.MarketPrice(rules, ResourceKind.Food);
        var credits = Me.Credits;
        Click(buy.GetGlobalRect().GetCenter());
        await Ticks(2);
        Check(Me.MarketPrice(rules, ResourceKind.Materials) >= materialsPrice + rules.PriceStep - 1 && Me.Credits < credits,
              $"Acheter : un lot de matériaux, le cours monte ({materialsPrice} puis {Me.MarketPrice(rules, ResourceKind.Materials)})");
        Click(sell.GetGlobalRect().GetCenter());
        await Ticks(2);
        Check(Me.MarketPrice(rules, ResourceKind.Food) <= foodPrice - rules.PriceStep + 1,
              $"Vendre : un lot de nourriture, le cours baisse ({foodPrice} puis {Me.MarketPrice(rules, ResourceKind.Food)})");
        Move(buy.GetGlobalRect().GetCenter());
        await ToSignal(GetTree().CreateTimer(0.9), SceneTreeTimer.SignalName.Timeout);
        Save(Shot("marche"));
        Move(new Vector2(700, 300));
        Key(Godot.Key.Escape);
        await Frames(3);
        Check(!Hud.MarketVisible, "Échap ferme le Marché");
    }

    /// <summary>
    /// A stock that piles up while another is empty: the "Prochaine étape" card sends to the market, and a click opens it.
    /// The Materials are sold off through the market itself, in the match the gift check restarts anyway.
    /// </summary>
    private async Task GuideToMarket()
    {
        for (int i = 0; i < 25; i++) _match.Driver.Submit(Kardashev.Sim.Commands.Command.Trade(MatchScene.LocalPlayer, ResourceKind.Materials, -10));
        await Ticks(2);
        await Until(() => Hud.GuideShown?.Action == GuideAction.OpenMarket, 300, "étape du guide vers le Marché");
        var step = Hud.GuideShown;
        Check(step is { Action: GuideAction.OpenMarket } && step.Text.Contains("au Marché") && step.Detail.Contains("qui dorment"),
              $"surplus et matériaux à {Me.Materials.ToIntFloor()} : la Prochaine étape envoie au Marché ({step?.Text} / {step?.Detail})");
        Click(Hud.GuideCard.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(Hud.MarketVisible, "clic sur l'étape : le Marché s'ouvre");
        Save(Shot("marche-guide"));
        Hud.CloseMarket();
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
            await GuideToMarket();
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
