using Hangline.Core;
using Xunit;

namespace Hangline.Tests;

public class SelectionGeometryTests
{
    private static readonly RectD Selection = new(100, 100, 200, 100);
    private static readonly RectD Bounds = new(0, 0, 500, 400);

    [Theory]
    [InlineData(100, 100, SelectionHandle.TopLeft)]
    [InlineData(200, 100, SelectionHandle.Top)]
    [InlineData(300, 100, SelectionHandle.TopRight)]
    [InlineData(300, 150, SelectionHandle.Right)]
    [InlineData(300, 200, SelectionHandle.BottomRight)]
    [InlineData(200, 200, SelectionHandle.Bottom)]
    [InlineData(100, 200, SelectionHandle.BottomLeft)]
    [InlineData(100, 150, SelectionHandle.Left)]
    [InlineData(200, 150, SelectionHandle.Move)]
    [InlineData(50, 50, SelectionHandle.None)]
    public void A_drag_start_is_classified_from_the_selection(double x, double y, SelectionHandle expected) =>
        Assert.Equal(expected, SelectionGeometry.HitTest(Selection, new Pt(x, y), 8));

    [Fact]
    public void Moving_a_selection_keeps_its_size_and_stays_inside_the_screen()
    {
        RectD moved = SelectionGeometry.Move(new RectD(10, 10, 100, 50), -20, -20, Bounds);
        Assert.Equal(new RectD(0, 0, 100, 50), moved);
    }

    [Fact]
    public void Resizing_from_the_bottom_right_stops_at_the_screen_edge()
    {
        RectD resized = SelectionGeometry.Resize(
            Selection, SelectionHandle.BottomRight, new Pt(700, 600), Bounds);
        Assert.Equal(new RectD(100, 100, 400, 300), resized);
    }

    [Fact]
    public void Resizing_never_allows_the_selection_to_invert()
    {
        RectD resized = SelectionGeometry.Resize(
            Selection, SelectionHandle.TopLeft, new Pt(450, 350), Bounds);
        Assert.True(resized.Width >= SelectionGeometry.MinimumSize);
        Assert.True(resized.Height >= SelectionGeometry.MinimumSize);
        Assert.Equal(Selection.Right, resized.Right);
        Assert.Equal(Selection.Bottom, resized.Bottom);
    }

    [Fact]
    public void The_ocr_button_requests_recognition_without_a_second_confirmation()
    {
        Assert.True(CaptureActionRules.ShouldRecognize(CaptureAction.RecognizeText));
        Assert.False(CaptureActionRules.ShouldRecognize(CaptureAction.Save));
    }
}
