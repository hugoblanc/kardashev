namespace Kardashev.Client.Watch;

/// <summary>
/// A match watched rather than played (menu "Regarder une partie", --watch): every seat is an AI, the fog is lifted,
/// and the <see cref="WatchController"/> paces the match, moves the camera between the maps and tells the key moments.
/// </summary>
/// <param name="ReadingSpeed">Speed of the moments worth seeing (x1 or x2 for QA); + and - change it in the match.</param>
/// <param name="SkipDeadTime">Speeds up the dead times (x16 then x32) and comes back to the reading speed for the action.</param>
/// <param name="Explain">Stops on each key moment with a card that says what happened and why it matters.</param>
public sealed record WatchSettings(double ReadingSpeed = 1, bool SkipDeadTime = true, bool Explain = true);
