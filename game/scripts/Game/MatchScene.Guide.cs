namespace Kardashev.Client.Game;

/// <summary>The match waiting under the briefing (see <see cref="Ui.Guide.BriefingScreen"/>), and the guide opened over it.</summary>
public sealed partial class MatchScene
{
    private bool _wasPaused, _edgeScroll;

    /// <summary>
    /// Freezes the match under a screen that covers it: no tick, and a camera that neither scrolls at the edges nor
    /// follows the arrow keys. A solo match only: a network match cannot stop the others.
    /// </summary>
    public void Freeze(bool on)
    {
        if (on)
        {
            _wasPaused = Driver.Paused;
            _edgeScroll = Camera.EdgeScroll;
            if (Driver.IsSolo) Driver.Paused = true;
        }
        else
        {
            if (Driver.IsSolo) Driver.Paused = _wasPaused;
            Camera.EdgeScroll = _edgeScroll;
        }
        if (on) Camera.EdgeScroll = false;
        Camera.KeyboardEnabled = !on;
    }
}
