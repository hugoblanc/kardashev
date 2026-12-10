using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Settings;
using Kardashev.Client.Ui;
using Kardashev.Client.Ui.Guide;

namespace Kardashev.Client.Game;

/// <summary>
/// --guidecheck DOSSIER: plays the guide and the briefing like a player, with simulated clicks and keys, from the main
/// menu. The guide opens, every page is turned and captured (guide-*.png), the tabs and the keys work, the briefing
/// is replayed and closes; "Lancer la partie" shows the briefing, the match waits under it until "Démarrer"; the "?"
/// button opens the guide on the page of the map shown and freezes the match; "Ne plus afficher" is obeyed.
/// Prints GUIDECHECK OK or GUIDECHECK ÉCHEC, then quits.
/// </summary>
public sealed partial class GuideCheck : Node
{
    private readonly Main _main;
    private readonly string _dir;
    private readonly List<string> _failures = new();
    private int _checks;

    public GuideCheck(Main main, string dir)
    {
        _main = main;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"GUIDECHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(20);
        GameSettings.ShowBriefing = true;
        Check(!GameSettings.Persist, "les réglages du joueur ne sont pas lus ni écrits par le contrôle");
        var menu = _main.Menu!;
        await Guide(menu);
        await BriefingAndMatch(menu);
        await SystemBriefing();
        await OrbitBriefing();
        await NoBriefing();
        GD.Print(_failures.Count == 0 ? $"GUIDECHECK OK ({_checks} contrôles)" : $"GUIDECHECK ÉCHEC ({_checks - _failures.Count}/{_checks}) :\n - " + string.Join("\n - ", _failures));
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private async Task Guide(MainMenu menu)
    {
        var open = Find<Button>(menu, b => b.Text == "Comment jouer" && b.IsVisibleInTree());
        Check(open != null, "menu : bouton « Comment jouer »");
        if (open == null) return;
        await ClickOn(open);
        var guide = menu.Guide;
        Check(guide != null && guide.IsVisibleInTree(), "le guide s'ouvre depuis le menu");
        if (guide == null) return;

        int total = GuideBook.Chapters.Sum(c => c.Pages.Count), seen = 0;
        var next = Find<Button>(guide, b => b.Text.StartsWith("Suivant"))!;
        while (true)
        {
            await Frames(6);
            seen++;
            var page = guide.Current;
            var small = UiTheme.TextsTooSmall(guide);
            Check(small.Count == 0, $"page « {page.Key} » : aucun texte sous {UiTheme.MinTextSize} ({string.Join(", ", small.Take(3))})");
            Check(page.Lines.Length <= 3, $"page « {page.Key} » : trois lignes au plus");
            Check(!page.Title.Contains('—') && page.Lines.All(l => !l.Contains('—')), $"page « {page.Key} » : pas de tiret long");
            Check(Overflow(guide) is null, $"page « {page.Key} » : tient dans l'écran ({Overflow(guide)})");
            await Shot($"guide-{GuideBook.Chapters[guide.Chapter].Key}-{guide.PageIndex + 1}.png");
            if (guide.AtLastPage) break;
            if (seen % 2 == 0) Key(Godot.Key.Right); else await ClickOn(next);
            if (seen > total + 2) break;
        }
        Check(seen == total, $"toutes les pages feuilletées ({seen} sur {total})");
        Check(guide.Art.Missing.Count == 0, $"toutes les images du guide sont là ({string.Join(", ", guide.Art.Missing)})");

        int before = guide.PageIndex;
        Key(Godot.Key.Left);
        await Frames(3);
        Check(guide.PageIndex == before - 1, "flèche gauche : page précédente");
        var tab = Find<Button>(guide, b => b.Text == "Qui bat qui");
        if (tab != null) await ClickOn(tab);
        await Frames(4);
        Check(guide.Current.Key == "qui-bat-qui", "onglet « Qui bat qui »");

        var replay = Find<Button>(guide, b => b.Text == "Revoir le briefing");
        Check(replay != null, "« Revoir le briefing » dans le guide du menu");
        if (replay != null)
        {
            await ClickOn(replay);
            await Frames(6);
            var preview = Find<BriefingScreen>(menu, _ => true);
            Check(preview is { Preview: true }, "le briefing se rejoue depuis le guide");
            if (preview != null)
            {
                Check(UiTheme.TextsTooSmall(preview).Count == 0, "briefing rejoué : aucun texte trop petit");
                await Shot("guide-briefing-apercu.png");
                Key(Godot.Key.Escape);
                await Frames(4);
                Check(Find<BriefingScreen>(menu, _ => true) == null && menu.Guide != null, "Échap ferme le briefing rejoué et laisse le guide");
            }
        }
        Key(Godot.Key.Escape);
        await Frames(4);
        Check(menu.Guide == null, "Échap ferme le guide");
    }

    private async Task BriefingAndMatch(MainMenu menu)
    {
        menu.Show(MainMenu.Page.Setup);
        await Frames(4);
        var launch = Find<Button>(menu, b => b.Text == "Lancer la partie" && b.IsVisibleInTree());
        Check(launch != null, "menu : « Lancer la partie »");
        if (launch == null) return;
        await ClickOn(launch);
        var briefing = await WaitBriefing();
        if (briefing == null) return;
        Check(briefing.CardKeys.Count is >= 1 and <= 3, "briefing : une à trois cartes");
        Check(briefing.WinText.StartsWith("Pour gagner") && briefing.WinText.Contains("Projet planétaire"), "briefing d'une partie d'âge 1 : la victoire par le Projet planétaire");
        Check(UiTheme.TextsTooSmall(briefing).Count == 0, "briefing : aucun texte trop petit");
        var match = _main.Match;
        Check(match != null, "la partie est chargée derrière le briefing");
        if (match == null) return;
        long tick = match.Sim.Tick;
        await Frames(60);
        Check(match.Sim.Tick == tick && match.Driver.Paused, "la partie attend le clic sur « Démarrer »");
        await Shot("guide-briefing.png");
        Key(Godot.Key.Enter);
        await Frames(40);
        Check(_main.Briefing == null, "Entrée : le briefing se ferme");
        Check(match.Sim.Tick > tick && !match.Driver.Paused, "la partie démarre");

        await GuideInMatch(match, "ressources", "guide-en-partie.png");
    }

    /// <summary>The "?" button: the guide on the page of the map shown, the match frozen while it is open.</summary>
    private async Task GuideInMatch(MatchScene match, string page, string shot)
    {
        var hud = match.Hud;
        await ClickOn(hud.GuideButton);
        await Frames(6);
        Check(hud.Guide != null && hud.Guide.Current.Key == page, $"« ? » en partie : le guide s'ouvre à la page « {page} » ({hud.Guide?.Current.Key})");
        long tick = match.Sim.Tick;
        await Frames(30);
        Check(match.Sim.Tick == tick, "le guide ouvert met la partie en pause (solo)");
        Check(UiTheme.TextsTooSmall(hud).Count == 0, "guide en partie : aucun texte trop petit");
        await Shot(shot);
        Key(Godot.Key.Escape);
        await Frames(20);
        Check(hud.Guide == null && match.Sim.Tick > tick, "Échap ferme le guide et la partie reprend");
    }

    /// <summary>
    /// The solar system, playable from the menu since lot 10: age 3 can be picked, the "systeme" start's briefing recalls
    /// the system's pages and the Grand Faisceau, and "?" on the system opens the guide at its page.
    /// </summary>
    private async Task SystemBriefing()
    {
        _main.ShowMenuForCheck();
        await Frames(10);
        var menu = _main.Menu!;
        menu.Show(MainMenu.Page.Setup);
        await Frames(4);
        var ages = Find<OptionButton>(menu.Setup, o => o.ItemCount == MatchSetupPanel.Ages.Length && o.GetItemText(0) == MatchSetupPanel.Ages[0]);
        Check(ages != null && !ages.IsItemDisabled(2) && ages.GetItemText(2) == MatchSetupPanel.Ages[2] && ages.IsItemDisabled(3),
              "menu : l'âge 3 se choisit, l'âge 4 reste « bientôt »");
        if (ages != null)
        {
            ages.Select(2);
            ages.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
            await Frames(2);
            Check(ages.TooltipText.Contains("Grand Faisceau") && ages.TooltipText.Contains("Premier Pétale ouvre le système solaire"),
                  "menu, âge 3 : la bulle « Âge maximal » cite le Grand Faisceau et le Pétale qui ouvre le système");
            ages.Select(0);
            ages.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
        }
        var options = menu.Setup.Options with { MaxAge = 3, Scenario = "systeme" };
        _main.StartFromMenu(options);
        var briefing = await WaitBriefing();
        if (briefing == null) return;
        Check(briefing.CardKeys.SequenceEqual(["systeme", "segments", "faisceau-chantier"]) && briefing.WinText.Contains("Grand Faisceau"),
              $"départ systeme : le briefing rappelle le système et le Grand Faisceau ({string.Join(", ", briefing.CardKeys)})");
        Check(UiTheme.TextsTooSmall(briefing).Count == 0, "briefing du système : aucun texte trop petit");
        await Shot("guide-briefing-systeme.png");
        Key(Godot.Key.Enter);
        await Frames(30);
        var match = _main.Match!;
        int solar = match.Sim.TheatreIndex(Kardashev.Sim.Content.GameContent.SolarTheatre);
        for (int i = 0; i < 3 && match.Views.Current != solar; i++)
        {
            Key(MatchScene.SwitchKey);
            await Frames(60);
        }
        await GuideInMatch(match, "systeme", "guide-en-partie-systeme.png");
    }

    private async Task OrbitBriefing()
    {
        _main.ShowMenuForCheck();
        await Frames(10);
        var options = _main.Menu!.Setup.Options with { MaxAge = 2, Scenario = "orbite" };
        _main.StartFromMenu(options);
        var briefing = await WaitBriefing();
        if (briefing == null) return;
        Check(briefing.CardKeys.Contains("dock") && briefing.CardKeys.Contains("petale-chantier"), "départ orbite : le briefing rappelle le Dock et le Pétale");
        Check(briefing.WinText.Contains("Premier Pétale"), "départ orbite : on gagne par le Premier Pétale");
        await Shot("guide-briefing-orbite.png");
        var box = briefing.DontShow;
        Check(box != null, "case « Ne plus afficher »");
        if (box != null) await ClickOn(box);
        await Frames(3);
        Check(!GameSettings.ShowBriefing, "« Ne plus afficher » est retenu dans les réglages");
        var start = Find<Button>(briefing, b => b.Text.StartsWith("Démarrer"));
        if (start != null) await ClickOn(start);
        await Frames(30);
        var match = _main.Match!;
        Check(_main.Briefing == null && !match.Driver.Paused, "clic sur « Démarrer »");
        Key(MatchScene.SwitchKey);
        await Frames(120);
        await GuideInMatch(match, "orbite", "guide-en-partie-orbite.png");
    }

    private async Task NoBriefing()
    {
        _main.ShowMenuForCheck();
        await Frames(10);
        _main.StartFromMenu(_main.Menu!.Setup.Options);
        await Frames(30);
        Check(_main.Briefing == null && _main.Match != null && _main.Match.Sim.Tick > 0, "« Ne plus afficher » : la partie démarre sans briefing");
        GameSettings.ShowBriefing = true;
    }

    private async Task<BriefingScreen?> WaitBriefing()
    {
        for (int i = 0; i < 20 && _main.Briefing == null; i++) await Frames(1);
        var briefing = _main.Briefing;
        Check(briefing != null, "le briefing s'affiche au lancement depuis le menu");
        if (briefing == null) return null;
        for (int i = 0; i < 600 && !briefing.IsReady; i++) await Frames(1);
        Check(briefing.IsReady, "le briefing devient « Démarrer » une fois la partie chargée");
        await Frames(10);
        return briefing;
    }

    /// <summary>A visible control that leaves the screen, or null.</summary>
    private string? Overflow(Control root)
    {
        var screen = GetViewport().GetVisibleRect();
        foreach (var c in Descendants<Control>(root))
            if (c.IsVisibleInTree() && c is Label or Button && !screen.Encloses(c.GetGlobalRect().Grow(-1))) return c.Name + " " + c.GetGlobalRect();
        return null;
    }

    private void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) _failures.Add(what);
        GD.Print($"  {(ok ? "ok" : "ÉCHEC")} : {what}");
    }

    private async Task Shot(string name)
    {
        string path = System.IO.Path.Combine(_dir, name);
        // Without a window no frame is ever drawn: the signal below would never come.
        if (NoWindow.Skips(path)) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"capture : {path}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>A left click in the middle of a control, as window pixels like a real mouse.</summary>
    private async Task ClickOn(Control c)
    {
        var p = GetViewport().GetFinalTransform() * c.GetGlobalRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p });
        await Frames(1);
        Input.ParseInputEvent(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left });
        Input.ParseInputEvent(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = false });
        await Frames(2);
    }

    private static void Key(Godot.Key key)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
    }

    private static IEnumerable<T> Descendants<T>(Node root) where T : Node
    {
        foreach (var c in root.GetChildren())
        {
            if (c is T t) yield return t;
            foreach (var d in Descendants<T>(c)) yield return d;
        }
    }

    private static T? Find<T>(Node root, System.Func<T, bool> match) where T : Node => Descendants<T>(root).FirstOrDefault(match);
}
