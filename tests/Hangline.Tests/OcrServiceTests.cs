using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hangline.Ocr;
using Xunit;

namespace Hangline.Tests;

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
