using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Audio;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Unit voices (Hugo 11/12): the table of characters matches the generation manifest file by file, a unit keeps its
/// character, selecting it again says nothing, a burst of orders is thinned out, and the setting silences the units.
/// </summary>
public sealed partial class SelfTest
{
    private async Task UnitVoiceChecks(AudioManager audio)
    {
        CastMatchesManifest();
        GateRules();

        var sound = _match.Sound;
        var input = _match.PlayerInput;
        var unit = Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Kind == EntityKind.Unit && e.Theatre == _match.Views.Current);
        if (unit == null) { Check(false, "voix des unités : une de nos unités sur la carte affichée"); return; }
        // The lines of the previous checks wait out their cue's interval (1.5 s of real time).
        // ... and an announcement still speaking would keep the voice bus (it never gives way to a unit).
        await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout);
        for (int i = 0; i < 600 && audio.BusVoices(AudioBus.Voices) > 0; i++) await Frames(1);
        int Selections() => AudioCatalog.VoiceFamilies.Sum(f => audio.Started.GetValueOrDefault("select_" + f));

        async Task Click(params int[] ids)
        {
            input.Select(ids);
            await Frames(2);
        }
        await Click();
        sound.SkipVoiceTime(60);
        int n0 = Selections();
        await Click(unit.Id);
        bool spoke = Selections() == n0 + 1;
        string? character = audio.LastVoice?.Speaker;
        bool own = character != null && character == sound.CharacterOf(unit.Id);
        await Click();
        // Past the cue's own interval too: only the gate's memory of this unit may keep it quiet.
        await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout);
        sound.SkipVoiceTime(UnitVoiceGate.Gap + 1);
        await Click(unit.Id);
        bool silent = Selections() == n0 + 1;
        // Long after, the same unit answers again, in the same character.
        await Click();
        await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout);
        sound.SkipVoiceTime(UnitVoiceGate.SelectionMemory + 1);
        await Click(unit.Id);
        bool again = Selections() == n0 + 2 && character != null && audio.LastVoice?.Speaker == character;
        Check(spoke && own && silent && again,
              $"voix des unités : une unité garde son personnage ({character ?? "aucun"}, {own}), la deuxième sélection se tait ({silent}), elle répond de nouveau plus tard avec la même voix ({again})");

        var saved = AudioSettings.UnitVoices;
        AudioSettings.UnitVoices = UnitVoiceMode.None;
        await Click();
        sound.SkipVoiceTime(60);
        await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout);
        await Click(unit.Id);
        bool none = Selections() == n0 + 2;
        AudioSettings.UnitVoices = saved;
        Check(saved == UnitVoiceMode.Reduced && none, $"voix des unités : réglage « Réduites » par défaut ({saved}), « Aucune » fait taire la sélection ({none})");
    }

    /// <summary>The order rules, on a gate of their own (seconds given, no waiting).</summary>
    private void GateRules()
    {
        var g = new UnitVoiceGate();
        bool Order(double t)
        {
            bool yes = g.MayOrder(UnitVoiceMode.Reduced, t);
            if (yes) g.Heard(null, t);
            return yes;
        }
        bool first = Order(0);
        bool burst = !Order(0.5) && !Order(1) && !Order(2);
        bool third = Order(4.5);
        g.Heard(7, 5);
        bool afterSelect = !g.MaySelect(UnitVoiceMode.Reduced, 8, 6) && g.MaySelect(UnitVoiceMode.Reduced, 8, 9.5)
            && !g.MaySelect(UnitVoiceMode.Reduced, 7, 10) && g.MaySelect(UnitVoiceMode.Reduced, 7, 5 + UnitVoiceGate.SelectionMemory);
        bool quiet = Order(13);
        bool modes = g.MaySelect(UnitVoiceMode.All, 7, 13) && g.MayOrder(UnitVoiceMode.All, 13)
            && !g.MaySelect(UnitVoiceMode.None, 99, 100) && !g.MayOrder(UnitVoiceMode.None, 100);
        Check(first && burst && third && afterSelect && quiet && modes,
              $"voix des unités : le premier ordre répond, une rafale se tait puis répond une fois sur {UnitVoiceGate.OrdersPerLine} après {UnitVoiceGate.Gap:0} s, une sélection attend {UnitVoiceGate.Gap:0} s après une réplique et une unité reste muette {UnitVoiceGate.SelectionMemory:0} s après sa réponse, un ordre après {UnitVoiceGate.OrderQuiet:0} s de calme répond (premier {first}, rafale {burst}, reprise {third}, sélection {afterSelect}, calme {quiet}, réglages {modes})");
    }

    /// <summary>Every take of a unit line is said by the character the generation recorded (art/audio/elevenlabs/manifest.json).</summary>
    private void CastMatchesManifest()
    {
        string path = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "art", "audio", "elevenlabs", "manifest.json");
        if (!File.Exists(path)) { GD.Print("  info  voix des unités : manifeste de génération absent, table des personnages non comparée"); return; }
        var files = JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("files").EnumerateObject()
            .Where(f => f.Name.StartsWith("voice/") && f.Value.TryGetProperty("voice", out _))
            .Select(f => (Path: f.Name, Voice: f.Value.GetProperty("voice").GetString(), Prefix: f.Name[..f.Name.LastIndexOf('_')]))
            .ToList();
        var takes = files.GroupBy(f => f.Prefix).ToDictionary(g => g.Key, g => g.Count());
        var units = files.Where(f => !f.Path.Contains("/announce_")).ToList();
        var wrong = units.Where(f => VoiceCast.SpeakerOf(f.Path, takes[f.Prefix]) != f.Voice).Select(f => f.Path).ToList();
        var announcers = files.Where(f => f.Path.Contains("/announce_") && VoiceCast.SpeakerOf(f.Path, takes[f.Prefix]) != null).Select(f => f.Path);
        wrong.AddRange(announcers);
        Check(units.Count > 100 && wrong.Count == 0,
              $"voix des unités : la table des personnages suit le manifeste de génération ({units.Count} prises){(wrong.Count > 0 ? ", écarts : " + string.Join(", ", wrong.Take(6)) : "")}");
    }
}
