using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Ui;

/// <summary>
/// The nation a guest asks of the host, on the "Rejoindre" and "En ligne" pages: chosen before or while waiting, sent to the
/// host at each change, and played if the host's content has it. "Au choix de l'hôte" leaves it to the host, who gives a
/// nation nobody plays, following its own (NetHostSettings.Build).
/// </summary>
public sealed partial class MultiplayerPanel
{
    /// <summary>--nation with --join or --online-join: the guest's nation, instead of the remembered one.</summary>
    public string? InitialNation { get; init; }

    public const string HostChooses = "Au choix de l'hôte";

    /// <summary>One menu per page that joins; they always show the same choice.</summary>
    private readonly List<OptionButton> _guestNationChoices = new();
    private string? _guestNation;

    /// <summary>The nation asked of the host, or null when the host chooses (client checks).</summary>
    public string? GuestNation => _guestNation;

    /// <param name="fill">Stretches the menu to the column's edge, to line up with the full-width controls above and below.</param>
    private Control GuestNationRow(bool fill = false)
    {
        var choice = MenuStyle.Choice(NationCatalog.All.Select(n => n.Name).Prepend(HostChooses), 0, 300);
        choice.Name = "GuestNation";
        choice.SetItemTooltip(0, "L'hôte vous donne un pays que personne ne joue, parmi ceux qui suivent le sien dans la liste.");
        for (int i = 0; i < NationCatalog.All.Count; i++) choice.SetItemTooltip(i + 1, NationCatalog.Describe(NationCatalog.All[i].Key));
        choice.ItemSelected += i => { SetGuestNation(i == 0 ? null : NationCatalog.All[(int)i - 1].Key); SaveConfig(); };
        _guestNationChoices.Add(choice);
        ShowGuestNation(choice);
        var row = Row("Votre pays", choice, 300);
        if (fill) choice.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return row;
    }

    /// <summary>Chooses the guest's nation (null: the host's choice) on every page, and tells the host now if connected.</summary>
    public void SetGuestNation(string? key)
    {
        _guestNation = key != null && NationCatalog.Contains(key) ? key : null;
        foreach (var choice in _guestNationChoices) ShowGuestNation(choice);
        _joining?.SetNation(_guestNation);
    }

    private void ShowGuestNation(OptionButton choice)
    {
        int index = _guestNation == null ? 0 : NationCatalog.All.ToList().FindIndex(n => n.Key == _guestNation) + 1;
        choice.Selected = index;
        choice.TooltipText = "Le pays que vous jouerez, envoyé à l'hôte (vous pouvez en changer jusqu'au lancement).\n"
            + (index == 0 ? choice.GetItemTooltip(0) : NationCatalog.Describe(_guestNation!));
    }
}
