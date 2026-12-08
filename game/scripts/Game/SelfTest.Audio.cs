using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Audio;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// Sound checks, run at the end of the selftest (after a whole match of events): buses and volumes,
/// every file loads, the match was heard, fog of war silences what is hidden, voice limits, and the
/// output never clips. Without a sound card the peak check reports "not measured" instead of failing.
/// </summary>
public sealed partial class SelfTest
{
    private async Task AudioChecks()
    {
        var audio = AudioManager.Instance;
        Check(audio != null, "audio : gestionnaire de sons présent");
        if (audio == null) return;

        int music = AudioServer.GetBusIndex("Music"), effects = AudioServer.GetBusIndex("Effects");
        bool limiter = Enumerable.Range(0, AudioServer.GetBusEffectCount(0)).Any(i => AudioServer.GetBusEffect(0, i) is AudioEffectHardLimiter);
        Check(music > 0 && effects > 0 && AudioServer.GetBusSend(music) == "Master" && AudioServer.GetBusSend(effects) == "Master" && limiter,
              "audio : bus Musique et Effets vers Master, limiteur sur Master");

        var missing = AudioCatalog.All.Where(c => AudioCatalog.Streams(c).Length == 0).Select(c => c.Name).ToList();
        Check(missing.Count == 0, $"audio : chaque son du catalogue a un fichier lisible ({AudioCatalog.All.Length} sons{(missing.Count > 0 ? ", manquants : " + string.Join(", ", missing) : "")})");
        var badMusic = MusicPlayer.AllFiles().Where(f => AudioCatalog.Load($"{AudioCatalog.Root}/music/{f}.ogg") is not { } s || s.GetLength() < 5).ToList();
        Check(badMusic.Count == 0, $"audio : {MusicPlayer.AllFiles().Length} musiques lisibles{(badMusic.Count > 0 ? ", illisibles : " + string.Join(", ", badMusic) : "")}");

        float before = AudioSettings.GetVolume(AudioBus.Music);
        AudioSettings.SetVolume(AudioBus.Music, 0.5f);
        bool applied = Mathf.IsEqualApprox(AudioSettings.GetVolume(AudioBus.Music), 0.5f) && Mathf.Abs(AudioServer.GetBusVolumeDb(music) - Mathf.LinearToDb(0.25f)) < 0.01f && !AudioServer.IsBusMute(music);
        AudioSettings.SetVolume(AudioBus.Music, 0f);
        bool muted = AudioServer.IsBusMute(music);
        AudioSettings.SetVolume(AudioBus.Music, before);
        Check(applied && muted && Mathf.IsEqualApprox(AudioSettings.GetVolume(AudioBus.Music), before), "audio : AudioSettings.SetVolume règle le bus, 0 le coupe, la valeur est relue");

        string[] heard = ["ui_click", "ack_worker", "build_place", "build_done", "unit_ready", "research_done", "alert_genius", "planetary_own", "alert_planetary"];
        var silent = heard.Where(c => audio.Started.GetValueOrDefault(c) == 0).ToList();
        bool harvest = new[] { "harvest_wood", "harvest_ore", "harvest_farm" }.Any(c => audio.Started.GetValueOrDefault(c) > 0);
        Check(silent.Count == 0 && harvest, $"audio : la partie s'entend (clics, ordres, chantiers, récolte, alertes){(silent.Count > 0 || !harvest ? " ; muets : " + string.Join(", ", silent) + (harvest ? "" : " récolte") : "")}");
        Check(audio.Music.LastStinger == "victory", $"audio : jingle de victoire à la fin ({audio.Music.LastStinger ?? "aucun"})");

        await FogSilence(audio);
        await VoiceLimitAndPeak(audio);
    }

    /// <summary>A building of the opponent destroyed out of sight must stay silent; one of ours is heard.</summary>
    private async Task FogSilence(AudioManager audio)
    {
        var fog = _match.World.Fog;
        var hidden = _match.World.Visuals.Values.FirstOrDefault(v => v.Owner == 1 && v.Kind == EntityKind.Building
            && !fog.IsVisible(Mathf.FloorToInt(v.WorldPosition.X), Mathf.FloorToInt(v.WorldPosition.Z)));
        var ours = _match.World.Visuals.Values.FirstOrDefault(v => v.Owner == MatchScene.LocalPlayer && v.Kind == EntityKind.Building);
        if (hidden == null || ours == null) { Check(false, "audio : un bâtiment adverse caché et un des nôtres pour le test du brouillard"); return; }
        await Frames(30);
        int n = audio.Started.GetValueOrDefault("explosion_building");
        _match.Sound.HandleEvents([new SimEvent(SimEventType.EntityDied, hidden.Id, 1, Sim.Tick)]);
        bool silentHidden = audio.Started.GetValueOrDefault("explosion_building") == n && !_match.Sound.CanHear(hidden);
        _match.Sound.HandleEvents([new SimEvent(SimEventType.EntityDied, ours.Id, MatchScene.LocalPlayer, Sim.Tick)]);
        bool heardOurs = audio.Started.GetValueOrDefault("explosion_building") == n + 1;
        Check(silentHidden && heardOurs, "audio : brouillard de guerre, une explosion cachée reste muette, la nôtre s'entend");

        // An enemy unit out of sight that fires on one of ours: the shot is not heard (its real position decides, not where it was last drawn).
        var foeUnit = Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == 1 && e.Kind == EntityKind.Unit && !fog.InSight(e));
        var ourUnit = Sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Kind == EntityKind.Unit);
        if (foeUnit == null || ourUnit == null || !_match.World.Visuals.TryGetValue(foeUnit.Id, out var foeVisual)) { Check(false, "audio : une unité adverse cachée et une des nôtres pour le test du brouillard"); return; }
        await Frames(30);
        string shotCue = foeVisual.Key switch { "worker" => "shot_worker", "infantry" or "tank" or "drone" or "artillery" => $"shot_{foeVisual.Key}", _ => "shot_turret" };
        int before = audio.Started.GetValueOrDefault(shotCue);
        _match.Sound.HandleEvents([new SimEvent(SimEventType.Attack, foeUnit.Id, ourUnit.Id, Sim.Tick)]);
        Check(!_match.Sound.CanHear(foeVisual) && audio.Started.GetValueOrDefault(shotCue) == before,
              $"audio : brouillard de guerre, le tir d'une unité adverse cachée reste muet ({foeVisual.Key})");
    }

    /// <summary>A barrage at the listener: the voice limit holds and the output stays under 0 dBFS.</summary>
    private async Task VoiceLimitAndPeak(AudioManager audio)
    {
        var cue = AudioCatalog.Get("shot_infantry")!;
        var at = _match.Camera.Focus;
        await Frames(10);
        audio.ResetPeaks();
        int most = 0;
        for (int i = 0; i < 90; i++)
        {
            audio.PlayAt("shot_infantry", at);
            if (i % 2 == 0) audio.PlayAt("shot_artillery", at);
            if (i % 5 == 0) audio.PlayAt("explosion_building", at);
            audio.Play("alert_attack");
            most = System.Math.Max(most, audio.Voices("shot_infantry"));
            await Frames(1);
        }
        await Frames(30);
        Check(most > 1 && most <= cue.MaxVoices, $"audio : tirs en rafale, {most} voix au plus (limite {cue.MaxVoices})");
        float master = audio.PeakDb[(int)AudioBus.Master], fx = audio.PeakDb[(int)AudioBus.Effects];
        if (master < -150) GD.Print("  info  audio : crêtes non mesurées (pas de sortie son, pilote Dummy)");
        else
        {
            GD.Print($"  info  audio : crête du barrage, Effets {fx:0.0} dBFS avant limiteur, Master {master:0.0} dBFS");
            Check(master <= 0f, $"audio : la sortie ne sature pas pendant le barrage (Master {master:0.0} dBFS)");
        }
    }
}
