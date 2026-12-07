using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hangline.Interop;
using Hangline.Watchers;

namespace Hangline.Tests;

public class ClipboardImageTests
{
    [Fact]
    public async Task Clipboard_dedup_remembers_content_without_owning_the_png_buffer()
    {
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sta = new Thread(() =>
        {
            try
            {
                using var sink = new MessageSink();
                using var watcher = new ClipboardWatcher(sink);
                byte[] first = [1, 2, 3];
                Assert.True(watcher.IsNewImage(first));
                first[2] = 4;
                Assert.False(watcher.IsNewImage(new byte[] { 1, 2, 3 }));
                Assert.True(watcher.IsNewImage(first));
                Assert.False(watcher.IsNewImage(new byte[] { 1, 2, 4 }));
                Assert.True(watcher.IsNewImage(new byte[] { 1, 2, 3 }));
            }
            catch (Exception ex) { finished.SetException(ex); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            finished.TrySetResult();
        }) { IsBackground = true };
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeChat_png_is_read_without_a_usable_Windows_bitmap(bool invalidStandardPng)
    {
        var bitmap = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgr24, null,
            new byte[] { 30, 60, 90, 120, 150, 180 }, 6);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var input = new MemoryStream();
        encoder.Save(input);
        var data = new DataObject();
        data.SetData("image/png", input);
        if (invalidStandardPng) data.SetData("PNG", new byte[] { 0, 1, 2 });

        byte[]? png = ClipboardWatcher.ReadClipboardPng(data, out string? format);

        Assert.NotNull(png);
        Assert.Equal("image/png", format);
        using var result = new MemoryStream(png);
        var frame = BitmapFrame.Create(result, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var pixels = new byte[6];
        new FormatConvertedBitmap(frame, PixelFormats.Bgr24, null, 0).CopyPixels(pixels, 6, 0);
        Assert.Equal(new byte[] { 30, 60, 90, 120, 150, 180 }, pixels);
    }
}
