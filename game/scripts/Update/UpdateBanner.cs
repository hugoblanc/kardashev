using Godot;
using Kardashev.Client.Ui;
using Kardashev.Net.Update;

namespace Kardashev.Client.Update;

/// <summary>
/// « Mise à jour disponible (version X) : Mettre à jour / Plus tard », then the download's progress and the restart.
/// Shown on the title screen and on the Multijoueur page, hidden while there is nothing to say.
/// </summary>
public sealed partial class UpdateBanner : PanelContainer
{
    /// <summary>The Multijoueur page: the offer stays after « Plus tard », and says why it matters online.</summary>
    public bool Online { get; init; }
    /// <summary>The service it shows; the game's own (<see cref="UpdateService.Instance"/>) unless a check gives another.</summary>
    public UpdateService? Service { get; init; }

    private Label _text = null!;
    private ProgressBar _bar = null!;
    private Button _primary = null!, _secondary = null!;
    private UpdateService? _service;

    public string Text => _text.Text;
    public Button Primary => _primary;
    public Button Secondary => _secondary;

    public override void _Ready()
    {
        // The menu's look: a plate edged in cyan, the action in the team blue.
        var box = MenuStyle.Box(new Color(MenuStyle.Plate.Darkened(0.2f), 0.97f), MenuStyle.Cyan, 14);
        box.ContentMarginLeft = 22;
        box.ContentMarginRight = 12;
        box.ContentMarginTop = box.ContentMarginBottom = 12;
        AddThemeStyleboxOverride("panel", box);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        AddChild(row);
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 6);
        row.AddChild(col);
        _text = MenuStyle.Text("", 16, MenuStyle.Chalk, MenuStyle.StrongFont);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_text);
        _bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
        var fill = UiTheme.Panel(4);
        fill.BgColor = MenuStyle.Cyan;
        fill.SetBorderWidthAll(0);
        _bar.AddThemeStyleboxOverride("fill", fill);
        col.AddChild(_bar);
        _primary = MenuStyle.Primary(new Button { CustomMinimumSize = new Vector2(180, 46), SizeFlagsVertical = SizeFlags.ShrinkCenter }, 17);
        _primary.Pressed += OnPrimary;
        row.AddChild(_primary);
        _secondary = MenuStyle.Back("");
        _secondary.CustomMinimumSize = new Vector2(130, 46);
        _secondary.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _secondary.Pressed += OnSecondary;
        row.AddChild(_secondary);
        _service = Service ?? UpdateService.Instance;
        if (_service != null) _service.Changed += Refresh;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (_service != null) _service.Changed -= Refresh;
    }

    private void Refresh()
    {
        var s = _service;
        var phase = s?.State ?? UpdateService.Phase.Off;
        bool offer = phase is UpdateService.Phase.Available or UpdateService.Phase.PageOnly;
        Visible = s != null && (offer ? Online || !s.Dismissed : phase is UpdateService.Phase.Downloading or UpdateService.Phase.Installing or UpdateService.Phase.Restarting or UpdateService.Phase.Failed);
        if (!Visible || s?.Offer is not { } o) return;
        string version = UpdateService.Describe(o.Manifest);
        string online = Online ? " Les parties en ligne ne réunissent que des joueurs de la même version : mettez à jour pour rejoindre celles de cette version." : "";
        _bar.Visible = phase is UpdateService.Phase.Downloading or UpdateService.Phase.Installing;
        _bar.Value = phase == UpdateService.Phase.Installing ? 1 : s.Progress;
        (_text.Text, string primary, string secondary) = phase switch
        {
            UpdateService.Phase.Available => ($"Mise à jour disponible : {version} ({UpdateService.Megabytes(o.Download!.Size)}).{online}", "Mettre à jour", Online ? "" : "Plus tard"),
            UpdateService.Phase.PageOnly => ($"Nouvelle {version} : elle s'installe depuis la page du jeu, {UpdateTrust.DownloadPage.Replace("https://", "")}.{online}", "Ouvrir la page", Online ? "" : "Plus tard"),
            UpdateService.Phase.Downloading => ($"Téléchargement de la {version} : {(int)(s.Progress * 100)} %", "", "Annuler"),
            UpdateService.Phase.Installing => ($"Vérification et installation de la {version}…", "", ""),
            UpdateService.Phase.Restarting => ($"{Capitalized(version)} installée : le jeu redémarre dessus.", "", ""),
            _ => ($"Mise à jour impossible : {s.Error}. Réessayez, ou téléchargez le jeu depuis sa page.", "Réessayer", "Ouvrir la page"),
        };
        _primary.Text = primary;
        _primary.Visible = primary.Length > 0;
        _secondary.Text = secondary;
        _secondary.Visible = secondary.Length > 0;
        _text.AddThemeColorOverride("font_color", phase == UpdateService.Phase.Failed ? MenuStyle.Warning : MenuStyle.Chalk);
    }

    private static string Capitalized(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private void OnPrimary()
    {
        switch (_service?.State)
        {
            case UpdateService.Phase.Available: _service.Install(); break;
            case UpdateService.Phase.PageOnly: UpdateService.OpenDownloadPage(); break;
            case UpdateService.Phase.Failed: _service.Install(); break;
        }
    }

    private void OnSecondary()
    {
        switch (_service?.State)
        {
            case UpdateService.Phase.Available or UpdateService.Phase.PageOnly: _service.Later(); break;
            case UpdateService.Phase.Downloading: _service.Cancel(); break;
            case UpdateService.Phase.Failed: UpdateService.OpenDownloadPage(); break;
        }
    }
}
