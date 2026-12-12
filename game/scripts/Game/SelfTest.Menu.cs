using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Game;

public sealed partial class SelfTest
{
    /// <summary>
    /// The title screen and its pages, shown over the match as the game shows them: the menu's font and every glyph of
    /// its texts, the living scene behind it, the keyboard (focus on "Jouer", arrows, Échap back), each page inside the
    /// screen with no text too small, and age 4 still greyed.
    /// </summary>
    private async Task MenuChecks()
    {
        var layer = new CanvasLayer { Layer = 10 };
        var menu = new MainMenu { RememberLast = false, ApplyDisplay = false };
        layer.AddChild(menu);
        AddChild(layer);
        await Frames(12);
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);

        Check(MenuStyle.FontLoaded, "menu : la police Bricolage Grotesque est lue");
        var texts = menu.FindChildren("*", "", true, false).Select(n => n switch { Label l => l.Text, Button b => b.Text, _ => "" });
        var missing = string.Concat(texts.SelectMany(t => t).Where(c => !char.IsWhiteSpace(c) && !MenuStyle.File.HasChar(c)).Distinct());
        Check(missing.Length == 0, $"menu : la police a chaque caractère des textes du menu ({missing})");
        Check(menu.Backdrop.BuildMilliseconds < 500 && menu.Backdrop.GetNode<SubViewport>("Scene").OwnWorld3D,
              $"menu : la scène du fond se construit vite ({menu.Backdrop.BuildMilliseconds:0} ms) dans un monde à elle");

        var lines = menu.HomeColumn.GetChildren().OfType<Button>().Where(b => b.Visible).ToList();
        Check(lines.Count >= 7 && lines.All(b => screen.Encloses(b.GetGlobalRect())) && GetViewport().GuiGetFocusOwner() == lines[0] && lines[0].Text == "Jouer",
              $"accueil : « Jouer » a le focus, les {lines.Count} lignes tiennent dans l'écran");
        Check(UiTheme.TextsTooSmall(menu).Count == 0, $"accueil : aucun texte sous {UiTheme.MinTextSize} ({string.Join(", ", UiTheme.TextsTooSmall(menu).Take(3))})");
        Save(Shot("menu-accueil"));
        // Arrow down from "Jouer": the next line that can be used ("Reprendre" is greyed without a quick save).
        var next = lines[0].FindValidFocusNeighbor(Side.Bottom);
        Check(next is Button { Disabled: false } nb && lines.Contains(nb), $"accueil : la flèche bas passe de « Jouer » à la ligne suivante ({(next as Button)?.Text})");

        foreach (var page in new[] { MainMenu.Page.Setup, MainMenu.Page.Multiplayer, MainMenu.Page.Watch, MainMenu.Page.Settings })
        {
            menu.Show(page);
            // The camera move (0,7 s) and the veil (0,4 s) end before the page is looked at.
            await Frames(50);
            var shown = page switch { MainMenu.Page.Setup => (Control)menu.Setup, MainMenu.Page.Multiplayer => menu.MultiplayerPage, MainMenu.Page.Watch => menu.WatchPage, _ => (Control)menu.FindChild("Settings", true, false) };
            var small = UiTheme.TextsTooSmall(shown);
            Check(screen.Encloses(shown.GetGlobalRect()) && small.Count == 0 && shown.Modulate.A > 0.99f,
                  $"menu, page {page} : dans l'écran, opaque après sa transition, aucun texte trop petit ({shown.GetGlobalRect()} ; {string.Join(", ", small.Take(3))})");
            Check(GetViewport().GuiGetFocusOwner() is { } owner && shown.IsAncestorOf(owner), $"menu, page {page} : le clavier a le focus sur la page ({GetViewport().GuiGetFocusOwner()?.Name})");
            menu._UnhandledInput(new InputEventAction { Action = "ui_cancel", Pressed = true });
            await Frames(4);
            Check(menu.Current == MainMenu.Page.Home, $"menu, page {page} : Échap revient à l'accueil");
        }

        menu.Show(MainMenu.Page.Setup);
        var ages = menu.Setup.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().FirstOrDefault(o => o.ItemCount == MatchSetupPanel.Ages.Length && o.GetItemText(0) == MatchSetupPanel.Ages[0]);
        Check(ages != null && ages.IsItemDisabled(3) && ages.GetItemTooltip(3).StartsWith("Bientôt"), "nouvelle partie : l'âge 4 reste grisé, avec sa bulle « Bientôt »");
        await AgeStartChecks(menu, ages);
        var seed = menu.Setup.FindChildren("*", "", true, false).OfType<SeedField>().First();
        ulong first = menu.Setup.Options.Seed;
        bool redrawn = Enumerable.Range(0, 5).Any(_ => { seed.Redraw(); return menu.Setup.Options.Seed != first; });
        seed.Input.Text = "48213";
        Check(redrawn && menu.Setup.Options.Seed == 48213 && seed.Fixed == 48213,
              "nouvelle partie : sans graine tapée, chaque partie en tire une nouvelle ; une graine tapée est gardée");
        seed.Input.Text = "";
        var presets = menu.Setup.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.ToggleMode && (b.Text.Contains(" contre ") || b.Text.StartsWith("Chacun pour soi"))).ToList();
        await Frames(2);
        string Pressed() => string.Join(", ", presets.Where(b => b.ButtonPressed).Select(b => b.Text));
        bool firstOn = menu.Setup.Formation == "1 contre 1" && Pressed() == "1 contre 1" && GetViewport().GuiGetFocusOwner() == presets[0];
        var twoVtwo = presets.First(b => b.Text == "2 contre 2");
        twoVtwo.GrabFocus();
        twoVtwo.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        bool secondOn = menu.Setup.Formation == "2 contre 2" && Pressed() == "2 contre 2" && menu.Setup.Options.Seats.Count == 4;
        presets.First(b => b.Text.StartsWith("Chacun pour soi")).EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        bool ffaOn = Pressed() == "Chacun pour soi à 4" && menu.Setup.Options.Seats.Select(s => s.Team).Distinct().Count() == 4;
        menu.Show(MainMenu.Page.Home);
        menu.Show(MainMenu.Page.Setup);
        await Frames(4);
        bool focusFollows = GetViewport().GuiGetFocusOwner() is Button { Text: "Chacun pour soi à 4" };
        // A click on the formation already set releases a toggle before "pressed": it must stay pressed.
        var ffa = presets.First(b => b.Text.StartsWith("Chacun pour soi"));
        ffa.SetPressedNoSignal(false);
        ffa.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        bool stays = Pressed() == "Chacun pour soi à 4";
        Check(presets.Count == 3 && firstOn && secondOn && ffaOn && focusFollows && stays,
              $"nouvelle partie : seul le bouton de la formation choisie est enfoncé et a le clavier, « 1 contre 1 » ne reste pas surligné ({firstOn}, {secondOn}, {ffaOn}, {focusFollows}, {stays} ; {Pressed()})");
        // Back to 1 against 1: the eight seats below add six AIs.
        presets[0].EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        var add = menu.Setup.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text.StartsWith("+ Ajouter"));
        for (int i = 0; i < Kardashev.Sim.MatchSetup.MaxPlayers - 2; i++) add.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(16);
        Check(screen.Encloses(menu.Setup.GetGlobalRect()), $"nouvelle partie à 8 joueurs : la page tient dans l'écran ({menu.Setup.GetGlobalRect()})");
        Save(Shot("menu-nouvelle-partie-8"));
        layer.QueueFree();
        await Frames(2);
    }
}
