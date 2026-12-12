using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client.Game;

public sealed partial class SelfTest
{
    /// <summary>
    /// The « Âge de départ » of the new match page (StartChoices): the four ages first, age 4 greyed like the last age, then
    /// the finer age 1 points; picking age 3 starts from the system's opening and raises the last age to 3; back to age 1.
    /// </summary>
    private async Task AgeStartChecks(MainMenu menu, OptionButton? maxAge)
    {
        var start = menu.Setup.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>()
            .FirstOrDefault(o => o.ItemCount == StartChoices.All.Count && o.GetItemText(0) == MatchSetupPanel.Ages[0]);
        bool labelled = menu.Setup.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "Âge de départ");
        Check(start != null && labelled && start.GetItemText(1) == MatchSetupPanel.Ages[1] && start.GetItemText(2) == MatchSetupPanel.Ages[2]
              && start.IsItemDisabled(3) && start.GetItemTooltip(3).StartsWith("Bientôt") && !start.IsItemDisabled(2),
            $"nouvelle partie : « Âge de départ » liste les âges 1 à 3, l'âge 4 grisé ({start?.ItemCount} choix)");
        if (start == null || maxAge == null) return;
        start.Select(2);
        start.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
        await Frames(2);
        var o = menu.Setup.Options;
        Check(o.Scenario == ScenarioCatalog.ForAge(3).Key && o.MaxAge == 3 && maxAge.Selected == 2,
            $"nouvelle partie : l'âge de départ 3 part du système ouvert et monte l'âge maximal à 3 ({o.Scenario}, âge {o.MaxAge})");
        await Frames(30); // the page fades in when shown
        Save(Shot("menu-age-de-depart"));
        start.Select(0);
        start.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
        maxAge.Select(0);
        maxAge.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
        await Frames(2);
        Check(menu.Setup.Options.Scenario == ScenarioCatalog.Default && menu.Setup.Options.MaxAge == 1, "nouvelle partie : retour à l'âge de départ 1");
    }
}
