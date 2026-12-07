using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hangline.Core;
using Hangline.Line;

namespace Hangline.Tests;

public class ThumbLoaderTests
{
    [Theory]
    [InlineData(640, 480, 320, 240)]
    [InlineData(480, 640, 240, 320)]
    [InlineData(16, 8, 16, 8)]
    public void Thumbnail_keeps_its_pixels_without_retaining_a_larger_source(
        int width, int height, int expectedWidth, int expectedHeight)
    {
        string path = Path.Combine(Path.GetTempPath(), $"hangline-thumb-{Guid.NewGuid():N}.png");
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 48;
            pixels[i + 1] = 96;
            pixels[i + 2] = 144;
            pixels[i + 3] = 192;
        }

        try
        {
            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path)) encoder.Save(stream);

            var decoded = ThumbLoader.Load(path, LineSize.Medium);
            File.Delete(path);

            Assert.NotNull(decoded);
            var image = Assert.IsAssignableFrom<BitmapSource>(decoded.Value.Image);
            Assert.True(image.IsFrozen);
            Assert.Equal(expectedWidth, image.PixelWidth);
            Assert.Equal(expectedHeight, image.PixelHeight);
            Assert.Equal(new SizeD(expectedWidth, expectedHeight), decoded.Value.Size);
            var sample = new byte[4];
            new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0)
                .CopyPixels(new System.Windows.Int32Rect(expectedWidth / 2, expectedHeight / 2, 1, 1), sample, 4, 0);
            Assert.InRange(sample[0], 35, 36);
            Assert.Equal(new byte[] { 72, 108, 192 }, sample[1..]);
            Assert.False(image is TransformedBitmap { Source: { } source } &&
                (source.PixelWidth > expectedWidth || source.PixelHeight > expectedHeight),
                "The scaled thumbnail must not hold the original bitmap alive.");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
