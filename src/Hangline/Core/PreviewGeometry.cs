namespace Hangline.Core;

/// <summary>
/// Where a uniformly stretched image actually paints inside the preview
/// surface. The controls around it are transparent; only this rectangle is
/// part of the image, so clicks in the surrounding black area can dismiss.
/// </summary>
public static class PreviewGeometry
{
    public static SizeD WindowSize(double monitorWidth, double monitorHeight) => new(
        Math.Min(1200, Math.Max(480, monitorWidth - 80)),
        Math.Min(800, Math.Max(320, monitorHeight - 80)));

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
