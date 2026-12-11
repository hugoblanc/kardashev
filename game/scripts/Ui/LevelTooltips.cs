using System.Collections.Generic;
using Godot;
using Kardashev.Bots;

namespace Kardashev.Client.Ui;

/// <summary>The bubbles of a list of AI levels: each entry says what that level does, and so does the closed list for the chosen one.</summary>
public static class LevelTooltips
{
    public static OptionButton Describe(OptionButton choice, IReadOnlyList<BotLevel> levels)
    {
        for (int i = 0; i < levels.Count; i++) choice.SetItemTooltip(i, BotLevels.Description(levels[i]));
        void Show(long i) => choice.TooltipText = i >= 0 && i < levels.Count ? BotLevels.Description(levels[(int)i]) : "";
        Show(choice.Selected);
        choice.ItemSelected += Show;
        return choice;
    }
}
