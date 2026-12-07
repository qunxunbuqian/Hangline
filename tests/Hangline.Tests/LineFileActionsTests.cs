using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hangline.Line;
using Hangline.Shell;

namespace Hangline.Tests;

public sealed class LineFileActionsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"hangline-files-{Guid.NewGuid():N}");

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void Clearing_respects_the_saved_delete_switch_and_keeps_items_that_cannot_be_recycled(bool enabled, bool recycleSucceeded)
    {
        string screenshot = WriteImage("screenshot.png");
        string external = WriteImage("external.png");
        var store = new SettingsStore(_folder);
        if (enabled) store.Save(new Settings { RecycleOnClear = true });
        var recycled = new List<string>();
        var model = new LineModel
        {
            InInbox = path => path == screenshot,
            Recycle = path => { recycled.Add(path); return recycleSucceeded; },
            Delay = (_, action) => action(),
        };
        model.Restore([screenshot, external]);

        model.TakeEverythingDown(model.Live(), store.Load().RecycleOnClear);

        Assert.Equal(enabled && !recycleSucceeded ? new[] { screenshot } : Array.Empty<string>(), model.PathsToSave());
        Assert.Equal(enabled ? new[] { screenshot } : Array.Empty<string>(), recycled);
    }

    [Fact]
    public void Dropping_images_does_not_move_the_source_or_recycle_cards_that_no_longer_fit()
    {
        string old = WriteImage("old.png");
        string incoming = WriteImage("incoming.png");
        var recycled = new List<string>();
        var model = new LineModel
        {
            Visible = 1,
            InInbox = path => path == old,
            Recycle = path => { recycled.Add(path); return true; },
            Delay = (_, action) => action(),
        };
        model.Restore([old]);
        var data = new DataObject(DataFormats.FileDrop, new[] { old, incoming, incoming, _folder, Path.Combine(_folder, "absent.png") });

        string[] paths = LineFileDrop.Images(data, DragDropEffects.Copy | DragDropEffects.Move);
        Assert.Equal(new[] { old, incoming }, paths);
        foreach (string path in paths) model.Hang(path, recycleOverflow: false);

        Assert.Equal(new[] { incoming }, model.PathsToSave());
        Assert.Empty(recycled);
        Assert.True(File.Exists(incoming));
        Assert.True(File.Exists(old));
        Assert.Empty(LineFileDrop.Images(data, DragDropEffects.Move));
    }

    private string WriteImage(string name)
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, name);
        var bitmap = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[3], 3);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        return path;
    }

    public void Dispose()
    {
        foreach (string name in new[] { "screenshot.png", "external.png", "old.png", "incoming.png", "settings.json" })
            File.Delete(Path.Combine(_folder, name));
        Directory.Delete(_folder);
    }
}
