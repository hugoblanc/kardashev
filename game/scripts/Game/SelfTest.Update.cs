using System.IO;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Update;

namespace Kardashev.Client.Game;

/// <summary>
/// The automatic update from a local signed manifest one build newer (<see cref="UpdateFixture"/>): the offer shows, the
/// archive is downloaded, checked against the manifest and installed beside the game, the restart is asked for, and a
/// manifest changed after signing is refused. Nothing is launched and nothing is installed out of the test's folder.
/// Capture mise-a-jour-*.
/// </summary>
public sealed partial class SelfTest
{
    private async Task UpdateOffer()
    {
        string version = UpdateService.Current.Version;
        Check(version.Length > 0 && GetWindow().Title == $"Kardashev - {version}" && Kardashev.Net.SimBuild.Current == version,
              $"version du jeu dans le titre de la fenêtre, la même que celle que compare le salon ({GetWindow().Title})");
        string dir = Path.Combine(OS.GetUserDataDir(), $"selftest-update-{System.Environment.ProcessId}");
        var fixture = UpdateFixture.Create(dir, UpdateService.Current.Build);
        var layer = new CanvasLayer { Name = "UpdateLayer", Layer = 40 };
        var banner = new UpdateBanner { Name = "UpdateBanner", Service = fixture.Service };
        layer.AddChild(UpdateService.BannerRow(banner));
        AddChild(fixture.Service);
        AddChild(layer);
        await fixture.Play(this, banner, Check, async name => { await Frames(4); Save(Shot("mise-a-jour-" + name)); });
        layer.QueueFree();
        fixture.Service.QueueFree();
        await Frames(2);
        Directory.Delete(dir, recursive: true);
    }
}
