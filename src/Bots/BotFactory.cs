using System.Collections.Generic;
using Kardashev.Bots.Skirmish;

namespace Kardashev.Bots;

/// <summary>
/// Bot level offered in the game menu. Saves and the menu's memory store the name, never the number; the numbers of the
/// first four never move. Since 2026-12-11 there are five skirmish levels: the old Easy became <see cref="VeryEasy"/>,
/// and <see cref="Easy"/> is a new level between it and Normal, so an older save that says "Easy" reloads one notch harder.
/// </summary>
public enum BotLevel
{
    /// <summary>Between Very easy and Normal: medium waves that regroup and fall back, a second barracks, no micro.</summary>
    Easy = 0,
    /// <summary>A strategy drawn at the start, first attack between minutes 6 and 13, scouting, counters.</summary>
    Normal = 1,
    /// <summary>Big economy, counters, focus fire, worker raids, fast reactions.</summary>
    Hard = 2,
    /// <summary>The original scripted bot, kept as a reference opponent.</summary>
    Basic = 3,
    /// <summary>Beginner (the Easy of before 2026-12-11): small, rare, blind waves; no rush.</summary>
    VeryEasy = 4,
    /// <summary>Above Hard: sharper micro and counters, faster scouting, and a gathering bonus shown in the menu. Sees no more than the others.</summary>
    Extreme = 5,
}

/// <summary>The skirmish levels as the menus show them: order, French name, and what each one does.</summary>
public static class BotLevels
{
    /// <summary>The five skirmish levels, weakest first.</summary>
    public static readonly IReadOnlyList<BotLevel> Skirmish = [BotLevel.VeryEasy, BotLevel.Easy, BotLevel.Normal, BotLevel.Hard, BotLevel.Extreme];

    /// <summary>Name in the menus (the computer is "une IA": the adjective agrees).</summary>
    public static string Name(BotLevel level) => level switch
    {
        BotLevel.VeryEasy => "Très facile",
        BotLevel.Easy => "Facile",
        BotLevel.Normal => "Normale",
        BotLevel.Hard => "Difficile",
        BotLevel.Extreme => "Extrême",
        _ => "Basique",
    };

    /// <summary>The menu's tooltip: what playing against this level is like. No level sees more than the player; only Extreme gathers faster, and says so.</summary>
    public static string Description(BotLevel level) => level switch
    {
        BotLevel.VeryEasy => "Pour découvrir le jeu : petites attaques rares, à partir de la 11e minute environ, sans tactique.",
        BotLevel.Easy => "Un peu de pression : des attaques moyennes vers la 10e minute, qui reculent quand elles perdent.",
        BotLevel.Normal => "Une stratégie tirée au hasard (ruée, harcèlement, grosse attaque ou développement), " +
                           "des éclaireurs, une armée qui grandit sans se presser et une première attaque entre la 7e et la 13e minute.",
        BotLevel.Hard => "Une grosse économie, des contres, des tirs concentrés et des raids sur vos ouvriers.",
        BotLevel.Extreme => $"Au-dessus du Difficile : réactions et micro plus rapides, éclaireurs plus fréquents, et un bonus : +{ExtremeGatherBonus} % de récolte. " +
                            "Comme toutes les IA, ne voit sur la Terre que ce que voient ses unités.",
        _ => "L'ancienne IA scriptée, gardée comme référence.",
    };

    /// <summary>
    /// A level from the command line or a headless spec: the English names (veryeasy, easy, normal, hard, extreme, basic)
    /// and their French aliases (tres-facile, facile, normale, difficile, extreme). Never a number.
    /// </summary>
    public static bool TryParse(string text, out BotLevel level)
    {
        string key = text.Trim().ToLowerInvariant().Replace("è", "e").Replace("ê", "e").Replace("é", "e").Replace("-", "").Replace("_", "").Replace(" ", "");
        (level, bool ok) = key switch
        {
            "veryeasy" or "tresfacile" => (BotLevel.VeryEasy, true),
            "easy" or "facile" => (BotLevel.Easy, true),
            "normal" or "normale" => (BotLevel.Normal, true),
            "hard" or "difficile" => (BotLevel.Hard, true),
            "extreme" => (BotLevel.Extreme, true),
            "basic" or "basique" => (BotLevel.Basic, true),
            _ => (BotLevel.Easy, false),
        };
        return ok;
    }

    /// <summary>
    /// Extra gathering speed the seat of this level gets (<see cref="Kardashev.Sim.PlayerSetup.GatherBonusPercent"/>): only
    /// Extreme, and its tooltip says so. Measured on 2026-12-11 (100 seeds, sides swapped): sharper play alone beat Hard
    /// 55 to 60 % of the time; +20 % reached 70 %, +30 % 72 %, +40 % 78 %.
    /// </summary>
    public static int GatherBonusPercent(BotLevel level) => level == BotLevel.Extreme ? ExtremeGatherBonus : 0;

    public const int ExtremeGatherBonus = 30;

    internal static BotDifficulty Difficulty(BotLevel level) => level switch
    {
        BotLevel.VeryEasy => BotDifficulty.VeryEasy,
        BotLevel.Easy => BotDifficulty.Easy,
        BotLevel.Normal => BotDifficulty.Normal,
        BotLevel.Hard => BotDifficulty.Hard,
        _ => BotDifficulty.Extreme,
    };
}

/// <summary>One entry point for the client menu and the headless tools.</summary>
public static class BotFactory
{
    /// <param name="level">Difficulty chosen in the menu.</param>
    /// <param name="player">Player index the bot controls.</param>
    /// <param name="profile">Ethical stance: decrees, research, power plants, Planetary project.</param>
    /// <param name="seed">Match seed, for reproducible headless runs.</param>
    public static IBot CreateBot(BotLevel level, int player, BotProfile profile = BotProfile.Balanced, ulong seed = 1) =>
        level == BotLevel.Basic ? new BasicBot(player, profile) : new SkirmishBot(player, BotLevels.Difficulty(level), seed, profile);
}
