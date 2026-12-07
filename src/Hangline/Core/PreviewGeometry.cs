namespace Hangline.Core;

public enum PreviewWheelAction
{
    None,
    Previous,
    Next,
    ZoomIn,
    ZoomOut,
}

/// <summary>
/// Where a uniformly stretched image actually paints inside the preview
/// surface. The controls around it are transparent; only this rectangle is
/// part of the image, so clicks in the surrounding black area can dismiss.
/// </summary>
public static class PreviewGeometry
{
    public static SizeD WindowSize(double monitorWidth, double monitorHeight) => new(
        Math.Min(1100, Math.Max(480, monitorWidth * 0.72)),
        Math.Min(760, Math.Max(320, monitorHeight * 0.75)));

    public static int NextIndex(int current, int count, int delta) =>
        Math.Clamp(current + delta, 0, Math.Max(0, count - 1));

    public static PreviewWheelAction WheelAction(bool control, int delta)
    {
        if (delta == 0) return PreviewWheelAction.None;
        if (control) return delta > 0 ? PreviewWheelAction.ZoomIn : PreviewWheelAction.ZoomOut;
        return delta > 0 ? PreviewWheelAction.Previous : PreviewWheelAction.Next;
    }

    public static RectD ZoomBounds(RectD image, double zoom) => new(
        image.CenterX - image.Width * zoom / 2,
        image.CenterY - image.Height * zoom / 2,
        image.Width * zoom,
        image.Height * zoom);

    public static RectD ImageBounds(
        double containerWidth, double containerHeight,
        double imageWidth, double imageHeight)
    {
        if (containerWidth <= 0 || containerHeight <= 0 || imageWidth <= 0 || imageHeight <= 0)
            return RectD.Empty;

        double scale = Math.Min(containerWidth / imageWidth, containerHeight / imageHeight);
        double width = imageWidth * scale;
        double height = imageHeight * scale;
        return new RectD(
            (containerWidth - width) / 2,
            (containerHeight - height) / 2,
            width,
            height);
    }

    public static bool Contains(RectD image, Pt point) =>
        !image.IsEmpty && image.Contains(point);
}
