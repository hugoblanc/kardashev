using System.Threading.Tasks;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>The guide in a match launched from the command line: no briefing in the way, and the "?" button.</summary>
public sealed partial class SelfTest
{
    private async Task GuideButton()
    {
        var main = _match.GetParent() as Main;
        Check(main?.Briefing == null && !_match.Driver.Paused, "lancement automatique : aucun briefing n'attend de clic");

        Click(Hud.GuideButton.GetGlobalRect().GetCenter());
        await Frames(6);
        Check(Hud.Guide != null && Hud.Guide.Current.Key == "ressources", $"« ? » : le guide s'ouvre à la page de la Terre ({Hud.Guide?.Current.Key})");
        long tick = Sim.Tick;
        Key(Godot.Key.Right);
        await Frames(20);
        Check(Hud.Guide?.Current.Key == "batiments", "guide en partie : flèche droite, page suivante");
        Check(Sim.Tick == tick, "guide ouvert : la partie solo est en pause");
        Key(Godot.Key.Escape);
        await Frames(10);
        Check(Hud.Guide == null && Sim.Tick > tick && _match.Camera.KeyboardEnabled, "Échap ferme le guide, la partie et la caméra reprennent");

        var units = Sim.Content.Units;
        string infantry = Hud.TrainTooltip(units["infantry"], 0), worker = Hud.TrainTooltip(units["worker"], 0);
        Check(infantry.Contains("Fort contre : Drone d'attaque") && infantry.Contains("(+100 %)") && infantry.Contains("Faible contre : Blindé"),
            $"infobulle du Fantassin : fort et faible contre, lus dans les bonus ({infantry.Replace('\n', ' ')})");
        Check(!worker.Contains("contre :"), "infobulle de l'Ouvrier : pas de « fort contre »");
    }
}
