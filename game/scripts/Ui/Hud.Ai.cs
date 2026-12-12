using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The AI programme in the HUD (AiPanel.cs): a "Programme d'IA" button under the Market's once the player has a Centre de
/// données or has invested, the panel it opens (in the place of the Market's), the same button on a Centre de données's
/// grid, and the messages of a level reached.
/// </summary>
public sealed partial class Hud
{
    /// <summary>The Centre de données's grid: its button on A, the AI's choice taking Q W and its upgrades R T Y.</summary>
    public const int AiPanelSlot = 6;

    private AiPanel _ai = null!;
    private Button _aiButton = null!;

    public AiPanel Ai => _ai;
    public Button AiButton => _aiButton;
    public bool AiVisible => _ai.Visible;

    private void BuildAi()
    {
        _aiButton = new Button
        {
            Text = "Programme d'IA", FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "Programme d'IA : investir le Calcul des Centres de données dans les niveaux de l'IA,\nrégler sa sûreté, et choisir entre IA alignée et IA débridée. À l'âge 1, le nombre est le Calcul en stock.",
            CustomMinimumSize = new Vector2(IdleButtonWidth, 32), SizeFlagsHorizontal = SizeFlags.ShrinkBegin, Visible = false,
        };
        _aiButton.AddThemeFontSizeOverride("font_size", 14);
        _aiButton.Pressed += ToggleAi;
        _leftColumn.AddChild(_aiButton);
        _leftColumn.MoveChild(_aiButton, _marketButton.GetIndex() + 1);

        _ai = new AiPanel { Name = "AiProgramme", SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _ai.CloseRequested += CloseAi;
        _topColumn.AddChild(_ai);
        _ai.Init(_sim, _input, _player);
    }

    /// <summary>Shown once the programme means something: a Centre de données standing, or Compute already invested.</summary>
    private void RefreshAiButton()
    {
        var me = _sim.Players[_player];
        // The top bar keeps its two rows in age 1 (the Government panel fills the rest): the Compute in stock shows here.
        if (_aiButton.Visible)
        {
            string text = me.Age < 2 ? $"Programme d'IA · {Texts.Count(me.Compute.ToIntFloor())}" : "Programme d'IA";
            if (_aiButton.Text != text) _aiButton.Text = text;
            return;
        }
        if (Watching) return;
        _aiButton.Visible = me.AiSpent.Raw != 0 || _sim.Entities.Any(e => e.Alive && e.Owner == _player && e.Kind == EntityKind.Building
            && _sim.BuildingDef(e).Key == GameContent.DataCenterKey);
    }

    /// <summary>Opens the AI panel in the place of the Market's and the Government's.</summary>
    public void OpenAi()
    {
        if (Watching) return;
        if (_government.Visible) ToggleGovernment();
        if (_help != null) _help.Visible = false;
        if (GovernorPanel != null) GovernorPanel.Visible = false;
        CloseMarket();
        _ai.Open();
    }

    public void CloseAi() => _ai.Visible = false;

    public void ToggleAi()
    {
        if (_ai.Visible) CloseAi();
        else OpenAi();
    }

    /// <summary>The panel's button on a Centre de données's grid.</summary>
    private void AddAiPanelButton(CommandButton?[] grid, BuildingDef def)
    {
        if (def.Key != GameContent.DataCenterKey || grid[AiPanelSlot] != null) return;
        grid[AiPanelSlot] = new CommandButton(null, "IA", AiPanelSlot, UiTheme.Caption("programme"),
            $"Programme d'IA ({CommandGrid.Label(AiPanelSlot)}) : rythme, répartition entre capacité et alignement, choix de l'IA", _ => OpenAi());
    }

    private void OnAiEvent(SimEvent ev)
    {
        if (ev.Type == SimEventType.BuildingCompleted && ev.B == _player && _sim.Get(ev.A) is { } b
            && _sim.BuildingDef(b).Key == GameContent.DataCenterKey && _sim.Players[_player].AiPace == 0)
            ShowMessage("Centre de données achevé : lancez le Programme d'IA pour investir son Calcul", 0, OpenAi, StockStyle.Compute);
        if (ev.Type != SimEventType.AiLevelReached || ev.B != _player) return;
        var rules = _sim.Content.Ai;
        var level = rules.Levels[ev.C - 1];
        string more = ev.C == rules.ChoiceLevel ? " Choisissez l'IA alignée ou débridée au Centre de données." : "";
        ShowMessage($"IA : niveau {level.Name} atteint.{more}", 0, OpenAi, StockStyle.Compute);
    }
}
