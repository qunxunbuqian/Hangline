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
        Assert.Equal(new SizeD(1100, 760), PreviewGeometry.WindowSize(1920, 1080));
        Assert.Equal(new SizeD(576, 450), PreviewGeometry.WindowSize(800, 600));
    }

    [Fact]
    public void Preview_navigation_stops_at_the_first_and_last_image()
    {
        Assert.Equal(3, PreviewGeometry.NextIndex(2, 5, 1));
        Assert.Equal(1, PreviewGeometry.NextIndex(2, 5, -1));
        Assert.Equal(0, PreviewGeometry.NextIndex(0, 5, -1));
        Assert.Equal(4, PreviewGeometry.NextIndex(4, 5, 1));
    }

    [Fact]
    public void Wheel_switches_images_unless_ctrl_is_held()
    {
        Assert.Equal(PreviewWheelAction.Previous, PreviewGeometry.WheelAction(false, 120));
        Assert.Equal(PreviewWheelAction.Next, PreviewGeometry.WheelAction(false, -120));
        Assert.Equal(PreviewWheelAction.ZoomIn, PreviewGeometry.WheelAction(true, 120));
        Assert.Equal(PreviewWheelAction.ZoomOut, PreviewGeometry.WheelAction(true, -120));
        Assert.Equal(PreviewWheelAction.None, PreviewGeometry.WheelAction(true, 0));
    }

    [Fact]
    public void Zoom_scales_the_image_around_the_window_centre()
    {
        RectD image = new(0, 150, 1000, 500);
        Assert.Equal(new RectD(-500, -100, 2000, 1000),
            PreviewGeometry.ZoomBounds(image, 2));
    }
}
