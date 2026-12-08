using System;
using Godot;

namespace Kardashev.Client.Settings;

/// <summary>
/// Player preferences of this machine (sound, camera, display), saved in user://settings.cfg.
/// Client only: nothing here reaches the simulation, so two players may have different settings.
/// Audio volumes go to the buses named <see cref="MasterBus"/>, <see cref="MusicBus"/> and
/// <see cref="EffectsBus"/> when they exist (only Master today: the sound code should name its buses so).
/// </summary>
public static class GameSettings
{
    public const string MasterBus = "Master";
    public const string MusicBus = "Music";
    public const string EffectsBus = "Effects";
    private const string Path = "user://settings.cfg";

    /// <summary>Volumes in percent, 0 to 100.</summary>
    public static int MasterVolume { get; set; } = 80;
    public static int MusicVolume { get; set; } = 60;
    public static int EffectsVolume { get; set; } = 80;
    /// <summary>Camera pan speed in percent of the default, 50 to 200.</summary>
    public static int CameraSpeed { get; set; } = 100;
    public static bool Fullscreen { get; set; }
    /// <summary>Window size when not in full screen.</summary>
    public static Vector2I WindowSize { get; set; } = new(1600, 900);

    public static readonly Vector2I[] WindowSizes = [new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440)];

    /// <summary>Raised by <see cref="Apply"/>: audio and camera should follow the new values.</summary>
    public static event Action? Changed;

    /// <summary>Camera pan multiplier.</summary>
    public static float CameraSpeedFactor => CameraSpeed / 100f;

    public static void Load()
    {
        Persist = true;
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok) return;
        MasterVolume = Percent(cfg.GetValue("audio", "master", MasterVolume).AsInt32());
        MusicVolume = Percent(cfg.GetValue("audio", "music", MusicVolume).AsInt32());
        EffectsVolume = Percent(cfg.GetValue("audio", "effects", EffectsVolume).AsInt32());
        CameraSpeed = Math.Clamp(cfg.GetValue("camera", "speed", CameraSpeed).AsInt32(), 50, 200);
        Fullscreen = cfg.GetValue("display", "fullscreen", Fullscreen).AsBool();
        var size = cfg.GetValue("display", "window_size", WindowSize).AsVector2I();
        if (size.X >= 1280 && size.Y >= 720) WindowSize = size;
    }

    /// <summary>True once the player's file was loaded. Test runs never load it, so they never overwrite it.</summary>
    public static bool Persist { get; private set; }

    public static void Save()
    {
        if (!Persist) return;
        var cfg = new ConfigFile();
        cfg.SetValue("audio", "master", MasterVolume);
        cfg.SetValue("audio", "music", MusicVolume);
        cfg.SetValue("audio", "effects", EffectsVolume);
        cfg.SetValue("camera", "speed", CameraSpeed);
        cfg.SetValue("display", "fullscreen", Fullscreen);
        cfg.SetValue("display", "window_size", WindowSize);
        var err = cfg.Save(Path);
        if (err != Error.Ok) GD.PushWarning($"Réglages non enregistrés : {err}");
    }

    /// <summary>Pushes the volumes to the audio buses that exist and notifies listeners. Display is applied separately.</summary>
    public static void Apply()
    {
        SetBus(MasterBus, MasterVolume);
        SetBus(MusicBus, MusicVolume);
        SetBus(EffectsBus, EffectsVolume);
        Changed?.Invoke();
    }

    /// <summary>Full screen, or the chosen window size (capped to the screen) centred.</summary>
    public static void ApplyDisplay(Window window)
    {
        if (Fullscreen) { window.Mode = Window.ModeEnum.Fullscreen; return; }
        if (window.Mode == Window.ModeEnum.Fullscreen) window.Mode = Window.ModeEnum.Windowed;
        var screen = DisplayServer.ScreenGetUsableRect(window.CurrentScreen).Size;
        var size = new Vector2I(Math.Min(WindowSize.X, screen.X), Math.Min(WindowSize.Y, screen.Y));
        if (window.Size == size) return;
        window.Size = size;
        window.MoveToCenter();
    }

    private static void SetBus(string name, int percent)
    {
        int bus = AudioServer.GetBusIndex(name);
        if (bus < 0) return;
        AudioServer.SetBusMute(bus, percent <= 0);
        AudioServer.SetBusVolumeDb(bus, percent <= 0 ? -80f : Mathf.LinearToDb(percent / 100f));
    }

    private static int Percent(int v) => Math.Clamp(v, 0, 100);
}
