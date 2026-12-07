using Hangline.Core;
using Xunit;

namespace Hangline.Tests;

public class PreviewGeometryTests
{
    [Fact]
    public void A_wide_image_is_letterboxed_vertically()
    {
        RectD image = PreviewGeometry.ImageBounds(1000, 800, 2000, 1000);
        Assert.Equal(new RectD(0, 150, 1000, 500), image);
    }

    [Fact]
    public void A_tall_image_is_letterboxed_horizontally()
    {
        RectD image = PreviewGeometry.ImageBounds(1000, 800, 500, 1000);
        Assert.Equal(new RectD(300, 0, 400, 800), image);
    }

    [Fact]
    public void Only_the_image_area_swallows_the_close_click()
    {
        RectD image = new(100, 50, 400, 300);
        Assert.True(PreviewGeometry.Contains(image, new Pt(300, 200)));
        Assert.False(PreviewGeometry.Contains(image, new Pt(20, 20)));
    }

    [Fact]
    public void The_preview_uses_a_normal_window_instead_of_the_whole_screen()
    {
        Assert.Equal(new SizeD(1200, 800), PreviewGeometry.WindowSize(1920, 1080));
        Assert.Equal(new SizeD(720, 520), PreviewGeometry.WindowSize(800, 600));
    }
}
