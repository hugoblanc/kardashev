using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The AI programme (AiPanel.cs) in the "Prochaine étape" card: a Centre de données standing while the programme is
/// stopped leaves its Compute asleep, and the third level waits for the AI's choice.
/// </summary>
public static partial class ProgressionGuide
{
    private static GuideStep? AiProgramme(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        var p = sim.Players[player];
        var rules = sim.Content.Ai;
        if (p.AiPace == 0 && p.AiSpent.Raw == 0 && SystemsInfo.OwnBuilding(sim, player, GameContent.DataCenterKey, complete: true) != null)
            return step("Lancez le Programme d'IA", "Votre Centre de données n'a encore rien donné au programme : choisissez un rythme, et la part de sûreté. Niveau "
                + $"{rules.Levels[0].Name} à {rules.Levels[0].Threshold} de capacité.", GuideAction.OpenAi, null);
        if (p.AiLevel >= rules.ChoiceLevel && sim.AiChoiceOf(player) == AiChoice.None
            && SystemsInfo.QueuedCount(sim, player, sim.Content.Techs[rules.AlignedTech].Index) == 0
            && SystemsInfo.QueuedCount(sim, player, sim.Content.Techs[rules.UnbridledTech].Index) == 0)
            return step("Choisissez votre IA : alignée ou débridée", "Votre IA a atteint le niveau IA générale ; la superintelligence attend ce choix.", GuideAction.OpenAi, null);
        return null;
    }
}
