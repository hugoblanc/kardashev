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
    }
}
