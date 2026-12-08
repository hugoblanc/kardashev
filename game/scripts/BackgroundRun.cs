using System;
using System.Runtime.InteropServices;
using Godot;

namespace Kardashev.Client;

/// <summary>
/// Automated runs (self-tests, captures, checks launched by the agents) must not disturb the person working at the
/// computer: no sound, the window on a screen other than the main one, and the keyboard focus handed back.
/// KARDASHEV_FOREGROUND=1 turns this off, to watch a test run.
/// </summary>
public static class BackgroundRun
{
    public static bool Disabled => System.Environment.GetEnvironmentVariable("KARDASHEV_FOREGROUND") == "1";

    public static void Apply(Window window)
    {
        Audio.AudioSettings.Silent = true;
        MoveOffMainScreen(window);
        GiveFocusBack();
        // The window shows after _Ready and macOS activates the app again: hand the focus back once more.
        window.GetTree().CreateTimer(0.6).Timeout += GiveFocusBack;
    }

    private static void MoveOffMainScreen(Window window)
    {
        int primary = DisplayServer.GetPrimaryScreen();
        for (int s = 0; s < DisplayServer.GetScreenCount(); s++)
        {
            if (s == primary) continue;
            window.CurrentScreen = s;
            var area = DisplayServer.ScreenGetUsableRect(s);
            window.Position = area.Position + (area.Size - window.Size) / 2;
            return;
        }
    }

    private static void GiveFocusBack()
    {
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            var app = objc_msgSend(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
            if (app != IntPtr.Zero) objc_msgSend(app, sel_registerName("deactivate"));
        }
        catch (Exception e)
        {
            GD.PushWarning("BackgroundRun: " + e.Message);
        }
    }

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);
}
