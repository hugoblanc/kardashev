using Kardashev.Bots.Skirmish;

namespace Kardashev.Bots;

/// <summary>Bot level offered in the game menu.</summary>
public enum BotLevel
{
    /// <summary>Beginner: slow economy, first small wave around minute 12, then one small wave every 4 minutes, no raids.</summary>
    Easy,
    /// <summary>Casual player discovering the game: first attack around minute 13, counter-attacks from minute 10.</summary>
    Normal,
    /// <summary>For players who want resistance: big economy, counters, focus fire, worker raids.</summary>
    Hard,
    /// <summary>The original scripted bot, kept as a reference opponent.</summary>
    Basic,
}

/// <summary>One entry point for the client menu and the headless tools.</summary>
public static class BotFactory
{
    /// <param name="level">Difficulty chosen in the menu.</param>
    /// <param name="player">Player index the bot controls.</param>
    /// <param name="profile">Ethical stance: decrees, research, power plants, Planetary project.</param>
    /// <param name="seed">Match seed, for reproducible headless runs.</param>
    public static IBot CreateBot(BotLevel level, int player, BotProfile profile = BotProfile.Balanced, ulong seed = 1) => level switch
    {
        BotLevel.Easy => new SkirmishBot(player, BotDifficulty.Easy, seed, profile),
        BotLevel.Normal => new SkirmishBot(player, BotDifficulty.Normal, seed, profile),
        BotLevel.Hard => new SkirmishBot(player, BotDifficulty.Hard, seed, profile),
        _ => new BasicBot(player, profile),
    };
}
