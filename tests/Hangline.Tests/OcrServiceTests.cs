using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hangline.Core;
using Hangline.Ocr;
using Hangline.Overlay;
using Localization = Hangline.Shell.Localization;
using Xunit;

namespace Hangline.Tests;

[Collection("Process render mode")]
public class OcrServiceTests
{
    [Fact]
    public async Task Reads_chinese_and_ascii_text_from_a_png()
    {
        Assert.True(OcrService.IsAvailable, "Windows OCR needs at least one recognizer language");

        string path = Path.Combine(
            Path.GetTempPath(), "hangline-ocr-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            WriteSample(path, "文字识别 123");

            OcrReadResult result = await OcrService.ReadAsync(path);

            Assert.Contains("123", result.Text);
            Assert.False(string.IsNullOrWhiteSpace(result.LanguageTag));
            Assert.True(result.LineCount > 0);
        }
        finally
        {
            try { File.Delete(path); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task Preview_ocr_reads_the_current_photo_and_keeps_the_preview_open_in_both_render_modes()
    {
        string first = Path.Combine(Path.GetTempPath(), $"hangline-ocr-{Guid.NewGuid():N}.png");
        string current = Path.Combine(Path.GetTempPath(), $"hangline-ocr-{Guid.NewGuid():N}.png");
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sta = new Thread(() =>
        {
            PreviewHost? preview = null;
            RenderMode original = RenderOptions.ProcessRenderMode;
            try
            {
                WriteSample(first, "111");
                WriteSample(current, "789");
                var items = new[] { new PeggedItem { Path = first }, new PeggedItem { Path = current } };
                foreach (RenderMode mode in new[] { RenderMode.Default, RenderMode.SoftwareOnly })
                {
                    RenderOptions.ProcessRenderMode = mode;
                    VerifyPreview();
                }

                void VerifyPreview()
                {
                    var opened = (PreviewHost)Activator.CreateInstance(typeof(PreviewHost),
                        BindingFlags.Instance | BindingFlags.NonPublic, null, [items, 1], null)!;
                    preview = opened;
                    var button = Assert.Single(Descendants(opened.Content).OfType<Button>(),
                        b => Equals(b.Content, Localization.T("Recognize text")));
                    Assert.Equal(HorizontalAlignment.Right, button.HorizontalAlignment);

                    var frame = new DispatcherFrame();
                    string? result = null;
                    bool previewStayedOpen = false;
                    long deadline = Environment.TickCount64 + 5000;
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                    timer.Tick += (_, _) =>
                    {
                        var dialog = opened.OwnedWindows.OfType<OcrResultWindow>().FirstOrDefault(w => w.IsVisible);
                        if (dialog is null && Environment.TickCount64 < deadline) return;
                        if (dialog is not null)
                        {
                            previewStayedOpen = opened.IsVisible;
                            result = Descendants(dialog.Content).OfType<TextBox>().SingleOrDefault()?.Text;
                            dialog.Close();
                        }
                        frame.Continue = false;
                    };
                    timer.Start();
                    try
                    {
                        opened.Dispatcher.BeginInvoke(() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
                        Dispatcher.PushFrame(frame);
                    }
                    finally { timer.Stop(); }

                    Assert.Contains("789", result);
                    Assert.True(previewStayedOpen);
                    Assert.True(opened.IsVisible);
                    opened.Close();
                    preview = null;
                }
            }
            catch (Exception ex) { finished.TrySetException(ex); }
            finally
            {
                if (preview is { IsVisible: true }) preview.Close();
                File.Delete(first);
                File.Delete(current);
                Dispatcher.CurrentDispatcher.InvokeShutdown();
                RenderOptions.ProcessRenderMode = original;
            }
            finished.TrySetResult();
        }) { IsBackground = true };
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private static IEnumerable<object> Descendants(object root)
    {
        yield return root;
        if (root is not DependencyObject element) yield break;
        foreach (object child in LogicalTreeHelper.GetChildren(element))
            foreach (object item in Descendants(child)) yield return item;
    }

    private static void WriteSample(string path, string text)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 900, 220));
            var formatted = new FormattedText(
                text,
                CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                new Typeface("Microsoft YaHei UI"),
                64,
                Brushes.Black,
                1.0);
            dc.DrawText(formatted, new Point(40, 60));
        }

        var bitmap = new RenderTargetBitmap(900, 220, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }
}
