using System;
using Godot;
using Kardashev.Client.Ui.Guide;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>The "?" button of the top right corner: the guide, opened on the page of the map shown, the match frozen meanwhile.</summary>
public sealed partial class Hud
{
    /// <summary>Freezes the match (solo) and its camera while the guide covers it; set by the match.</summary>
    public Action<bool>? FreezeMatch { get; set; }
    /// <summary>The match played, for "Revoir le briefing".</summary>
    public Game.MatchOptions? BriefingOptions { get; set; }

    private Button _guideButton = null!;
    public Button GuideButton => _guideButton;
    public GuidePanel? Guide { get; private set; }
    public BriefingScreen? BriefingReplay { get; private set; }

    /// <summary>The guide page of the map shown: the orbit's, the system's, or the Earth's first page.</summary>
    public string GuidePageForMap => _sim.Theatres[_input.Theatre].Def.Key switch
    {
        Kardashev.Sim.Content.GameContent.OrbitTheatre => "orbite",
        Kardashev.Sim.Content.GameContent.SolarTheatre => "systeme",
        _ => "ressources",
    };

    private Button BuildGuideButton()
    {
        _guideButton = new Button { Text = "?", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 0), TooltipText = "Comment jouer : le guide, à la page de la carte affichée" };
        _guideButton.AddThemeFontSizeOverride("font_size", 15);
        _guideButton.AddThemeFontOverride("font", UiTheme.Bold);
        _guideButton.Pressed += () => OpenGuide();
        return _guideButton;
    }

    public void OpenGuide(string? page = null)
    {
        if (Guide != null) return;
        _government.Visible = false;
        if (_help != null) _help.Visible = false;
        Guide = new GuidePanel(page ?? GuidePageForMap) { CanReplayBriefing = BriefingOptions != null };
        Guide.Closed += () => { Guide = null; FreezeMatch?.Invoke(false); };
        Guide.BriefingRequested += ReplayBriefing;
        FreezeMatch?.Invoke(true);
        AddChild(Guide);
    }

    private void ReplayBriefing()
    {
        if (BriefingOptions == null || BriefingReplay != null) return;
        BriefingReplay = new BriefingScreen(BriefingOptions) { Preview = true };
        BriefingReplay.Closed += () => BriefingReplay = null;
        AddChild(BriefingReplay);
    }
}
