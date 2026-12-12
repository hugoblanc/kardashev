using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Game;

public sealed partial class SelfTest
{
    /// <summary>
    /// The choice-of-nation screen from "Nouvelle partie": opened by the player's nation button, every sheet inside the
    /// screen with its pictures and no text too small (one capture each), Échap that cancels without leaving the page, the
    /// keyboard (arrow, Entrée on the nation shown) and the mouse (a click shows, a second one confirms) that reach the
    /// setup, and the "Fiches" buttons of the multiplayer pages.
    /// </summary>
    /// <summary>A menu action (ui_cancel, ui_accept, ui_right) as the keyboard gives it, through the test's isolation.</summary>
    private static void UiAction(string action)
    {
        Send(new InputEventAction { Action = action, Pressed = true });
        Send(new InputEventAction { Action = action, Pressed = false });
    }

    private async Task NationPickerChecks()
    {
        var layer = new CanvasLayer { Layer = 10 };
        var menu = new MainMenu { RememberLast = false, ApplyDisplay = false };
        layer.AddChild(menu);
        AddChild(layer);
        await Frames(12);
        menu.Show(MainMenu.Page.Setup);
        await Frames(50);
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        var setup = menu.Setup;
        string before = setup.Options.Seats[0].Nation;
        Button NationButton() => (Button)setup.FindChild("NationButton", true, false);
        NationPicker? Picker() => setup.GetNodeOrNull<NationPicker>("NationPicker");

        Check(NationButton() is { } nb && nb.Text == NationCatalog.Name(before) && nb.Icon != null,
              $"choix du pays : la ligne du joueur montre son pays et son emblème ({NationButton()?.Text})");
        Click(NationButton().GetGlobalRect().GetCenter());
        await Frames(20);
        var picker = Picker();
        Check(picker != null && picker.Shown == before && GetViewport().GuiGetFocusOwner() == picker.Tiles[NationCatalog.All.ToList().FindIndex(n => n.Key == before)],
              $"choix du pays : un clic sur le pays ouvre l'écran, sur sa fiche, le clavier sur sa vignette ({picker?.Shown}, {GetViewport().GuiGetFocusOwner()?.Name})");
        if (picker == null) { layer.QueueFree(); return; }

        var bad = new System.Collections.Generic.List<string>();
        var heights = new System.Collections.Generic.HashSet<float>();
        foreach (var n in NationCatalog.All)
        {
            picker.ShowNation(n.Key);
            await Frames(6);
            var small = UiTheme.TextsTooSmall(picker.Sheet);
            bool tips = picker.Sheet.FindChild("Tips", true, false) is Control t && t.GetChildCount() >= 4;
            if (!screen.Encloses(picker.Sheet.GetGlobalRect()) || small.Count > 0 || !tips || !screen.Encloses(picker.ConfirmButton.GetGlobalRect()))
                bad.Add($"{n.Key} {picker.Sheet.GetGlobalRect()} {string.Join(", ", small.Take(2))}");
            heights.Add(picker.Sheet.Size.Y);
            Save(Shot("menu-choix-pays-" + n.Key));
        }
        Check(bad.Count == 0 && picker.MissingArt.Count == 0 && heights.Count == 1,
              $"choix du pays : les {NationCatalog.All.Count} fiches tiennent dans l'écran à la même taille, avec leurs conseils, leurs images et aucun texte trop petit ({string.Join(" ; ", bad.Concat(picker.MissingArt))} ; hauteurs {string.Join(", ", heights)})");

        Move(new Vector2(screen.Size.X - 6, screen.Size.Y - 6));
        await Frames(6);
        UiAction("ui_cancel");
        await Frames(6);
        Check(Picker() == null && menu.Current == MainMenu.Page.Setup && setup.Options.Seats[0].Nation == before,
              $"choix du pays : Échap ferme l'écran sans changer le pays ni quitter la page ({setup.Options.Seats[0].Nation}, {menu.Current})");

        // Keyboard: the arrow shows the next nation, Entrée on it chooses it.
        NationButton().GrabFocus();
        UiAction("ui_accept");
        await Frames(20);
        picker = Picker();
        int at = NationCatalog.All.ToList().FindIndex(n => n.Key == before);
        string next = NationCatalog.All[(at + 1) % NationCatalog.All.Count].Key;
        if (at == NationCatalog.All.Count - 1) picker?.Tiles[0].GrabFocus(); else UiAction("ui_right");
        await Frames(4);
        bool arrowShows = picker?.Shown == next;
        UiAction("ui_accept");
        await Frames(8);
        Move(new Vector2(screen.Size.X - 6, screen.Size.Y - 6));
        Check(arrowShows && Picker() == null && setup.Options.Seats[0].Nation == next && NationButton().Text == NationCatalog.Name(next)
              && GetViewport().GuiGetFocusOwner() == NationButton(),
              $"choix du pays au clavier : Entrée ouvre, la flèche montre le pays suivant, Entrée le choisit et rend le clavier au bouton ({arrowShows}, {setup.Options.Seats[0].Nation}, {GetViewport().GuiGetFocusOwner()?.Name})");

        // Mouse: a click on another nation shows it, a second one chooses it.
        Click(NationButton().GetGlobalRect().GetCenter());
        await Frames(20);
        picker = Picker();
        string other = NationCatalog.All.First(n => n.Key != setup.Options.Seats[0].Nation).Key;
        var tile = picker?.Tiles[NationCatalog.All.ToList().FindIndex(n => n.Key == other)];
        if (tile != null) Click(tile.GetGlobalRect().GetCenter());
        await Frames(6);
        bool shownOnly = Picker() != null && picker?.Shown == other && setup.Options.Seats[0].Nation != other;
        if (tile != null) Click(tile.GetGlobalRect().GetCenter());
        await Frames(8);
        Check(shownOnly && Picker() == null && setup.Options.Seats[0].Nation == other,
              $"choix du pays à la souris : un clic montre la fiche sans choisir, un second clic choisit ({shownOnly}, {setup.Options.Seats[0].Nation})");

        // "Choisir" brings the first nation back.
        Click(NationButton().GetGlobalRect().GetCenter());
        await Frames(20);
        Picker()?.ShowNation(before);
        await Frames(4);
        if (Picker() is { } last) Click(last.ConfirmButton.GetGlobalRect().GetCenter());
        await Frames(8);
        Check(Picker() == null && setup.Options.Seats[0].Nation == before, $"choix du pays : « Choisir » confirme le pays montré ({setup.Options.Seats[0].Nation})");

        // Multiplayer: the host's list and the guest's both open the screen and take its choice.
        menu.Show(MainMenu.Page.Multiplayer);
        menu.MultiplayerPage.Show(MultiplayerPanel.Page.Host);
        await Frames(50);
        var mp = menu.MultiplayerPage;
        var sheets = mp.FindChildren("NationSheets", "Button", true, false).OfType<Button>().ToList();
        var hostSheets = sheets.FirstOrDefault(b => b.IsVisibleInTree());
        var hostList = hostSheets?.GetParent().GetChildren().OfType<OptionButton>().FirstOrDefault();
        hostSheets?.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(20);
        mp.GetNodeOrNull<NationPicker>("NationPicker")?.ShowNation("japan");
        await Frames(4);
        Save(Shot("menu-choix-pays-hote"));
        mp.GetNodeOrNull<NationPicker>("NationPicker")?.Confirm();
        await Frames(6);
        bool host = hostList != null && NationCatalog.All[hostList.Selected].Key == "japan";
        var guestSheets = sheets.FirstOrDefault(b => !b.IsVisibleInTree());
        guestSheets?.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(20);
        mp.GetNodeOrNull<NationPicker>("NationPicker")?.ShowNation("brazil");
        mp.GetNodeOrNull<NationPicker>("NationPicker")?.Confirm();
        await Frames(6);
        Check(sheets.Count >= 3 && host && mp.GuestNation == "brazil" && mp.GetNodeOrNull<NationPicker>("NationPicker") == null,
              $"choix du pays en multijoueur : « Fiches » de l'hôte et de l'invité ouvrent l'écran et prennent son choix ({sheets.Count} boutons, hôte {host}, invité {mp.GuestNation})");
        layer.QueueFree();
        await Frames(2);
    }
}
