using System;
using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// What the network says during a match: a banner while waiting for another machine, and a dialog when a player
/// dropped, the host is lost or the machines disagree. Lives in its own layer above the HUD.
/// </summary>
public sealed partial class NetOverlay : Control
{
    private Label _banner = null!;
    private PanelContainer _dialog = null!;
    private Label _title = null!, _body = null!;
    private HBoxContainer _buttons = null!;
    private string _dialogKey = "";

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        _banner = UiTheme.Label("", 16, UiTheme.Text, true);
        _banner.HorizontalAlignment = HorizontalAlignment.Center;
        _banner.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        _banner.OffsetTop = 96; _banner.OffsetLeft = -360; _banner.OffsetRight = 360; _banner.OffsetBottom = 132;
        var bannerBox = UiTheme.Panel(8);
        bannerBox.ContentMarginLeft = bannerBox.ContentMarginRight = 16;
        bannerBox.ContentMarginTop = bannerBox.ContentMarginBottom = 6;
        _banner.AddThemeStyleboxOverride("normal", bannerBox);
        _banner.Visible = false;
        _banner.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_banner);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _dialog = new PanelContainer { CustomMinimumSize = new Vector2(560, 0), Visible = false };
        var box = UiTheme.Panel(12);
        box.ContentMarginLeft = box.ContentMarginRight = 26;
        box.ContentMarginTop = box.ContentMarginBottom = 20;
        _dialog.AddThemeStyleboxOverride("panel", box);
        center.AddChild(_dialog);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 14);
        _dialog.AddChild(col);
        _title = UiTheme.Label("", 20, UiTheme.Text, true);
        col.AddChild(_title);
        _body = UiTheme.Label("", 15, UiTheme.Text);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.CustomMinimumSize = new Vector2(508, 0);
        col.AddChild(_body);
        _buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        _buttons.AddThemeConstantOverride("separation", 10);
        col.AddChild(_buttons);
    }

    public bool DialogVisible => _dialog.Visible;
    public string BannerText => _banner.Visible ? _banner.Text : "";
    public string DialogTitle => _dialog.Visible ? _title.Text : "";
    public string DialogBody => _dialog.Visible ? _body.Text : "";

    /// <summary>Small text at the top of the screen; null hides it.</summary>
    public void ShowBanner(string? text)
    {
        _banner.Visible = text != null;
        if (text != null) _banner.Text = text;
    }

    /// <summary>
    /// A blocking message with its choices. Called every frame with the same title and buttons, it only updates the
    /// body (a countdown), so that the buttons keep their hover and focus.
    /// </summary>
    public void ShowDialog(string title, string body, params (string Label, Action Pressed)[] buttons)
    {
        string key = title + "|" + string.Join("|", Array.ConvertAll(buttons, b => b.Label));
        _dialog.Visible = true;
        _body.Text = body;
        if (key == _dialogKey) return;
        _dialogKey = key;
        _title.Text = title;
        foreach (var c in _buttons.GetChildren()) { _buttons.RemoveChild(c); c.QueueFree(); }
        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, pressed) = buttons[i];
            var b = new Button { Text = label, CustomMinimumSize = new Vector2(150, 42) };
            if (i == buttons.Length - 1)
            {
                b.AddThemeStyleboxOverride("normal", UiTheme.ButtonBox(new Color(0.07f, 0.36f, 0.5f), UiTheme.Accent));
                b.AddThemeStyleboxOverride("hover", UiTheme.ButtonBox(new Color(0.1f, 0.45f, 0.62f), Colors.White));
            }
            b.Pressed += pressed;
            _buttons.AddChild(b);
        }
    }

    public void HideDialog()
    {
        _dialog.Visible = false;
        _dialogKey = "";
    }

    /// <summary>Test hook: presses the dialog button with this label. False when there is none.</summary>
    public bool Press(string label)
    {
        foreach (var c in _buttons.GetChildren())
            if (c is Button b && b.Text == label) { b.EmitSignal(BaseButton.SignalName.Pressed); return true; }
        return false;
    }

    public IEnumerable<string> ButtonLabels()
    {
        foreach (var c in _buttons.GetChildren())
            if (c is Button b) yield return b.Text;
    }
}
