using Kardashev.Client.Match;

namespace Kardashev.Client.Game;

/// <summary>The local player's map governors (lot G of plan-technique-age4.md), in a match with several maps.</summary>
public sealed partial class MatchScene
{
    public GovernorDriver? Governors { get; private set; }

    private void ReadyGovernors()
    {
        // The player's own fog: the governor knows no more than the screen shows (a resource on an explored tile).
        Governors = new GovernorDriver(Driver, LocalPlayer, (t, x, y) => _views.Views[t].Fog.IsExplored(x, y));
        _hud.AddGovernors(Governors);
    }
}
