using System;
using Godot;

namespace Kardashev.Client.Settings;

/// <summary>
/// Player preferences of this machine (camera, display), saved in user://settings.cfg.
/// Client only: nothing here reaches the simulation, so two players may have different settings.
/// Volumes live in Audio.AudioSettings (user://audio.cfg).
/// </summary>
public static class GameSettings
{
    private const string Path = "user://settings.cfg";

    /// <summary>Camera pan speed in percent of the default, 50 to 200.</summary>
    public static int CameraSpeed { get; set; } = 100;
    public static bool Fullscreen { get; set; }
    /// <summary>Window size when not in full screen.</summary>
    public static Vector2I WindowSize { get; set; } = new(1600, 900);

    /// <summary>The briefing cards shown before a match started from the menu ("Ne plus afficher" turns it off).</summary>
    public static bool ShowBriefing { get; set; } = true;

    public static readonly Vector2I[] WindowSizes = [new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440)];

    /// <summary>Camera pan multiplier.</summary>
    public static float CameraSpeedFactor => CameraSpeed / 100f;

    public static void Load()
    {
        Persist = true;
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok) return;
        CameraSpeed = Math.Clamp(cfg.GetValue("camera", "speed", CameraSpeed).AsInt32(), 50, 200);
        Fullscreen = cfg.GetValue("display", "fullscreen", Fullscreen).AsBool();
        var size = cfg.GetValue("display", "window_size", WindowSize).AsVector2I();
        if (size.X >= 1280 && size.Y >= 720) WindowSize = size;
        ShowBriefing = cfg.GetValue("guide", "briefing", ShowBriefing).AsBool();
    }

    /// <summary>True once the player's file was loaded. Test runs never load it, so they never overwrite it.</summary>
    public static bool Persist { get; private set; }

    public static void Save()
    {
        if (!Persist) return;
        var cfg = new ConfigFile();
        cfg.SetValue("camera", "speed", CameraSpeed);
        cfg.SetValue("display", "fullscreen", Fullscreen);
        cfg.SetValue("display", "window_size", WindowSize);
        cfg.SetValue("guide", "briefing", ShowBriefing);
        var err = cfg.Save(Path);
        if (err != Error.Ok) GD.PushWarning($"Réglages non enregistrés : {err}");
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
}
