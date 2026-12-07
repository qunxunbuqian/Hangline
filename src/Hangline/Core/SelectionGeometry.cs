namespace Hangline.Core;

public enum SelectionHandle
{
    None,
    Move,
    TopLeft,
    Top,
    TopRight,
    Right,
    BottomRight,
    Bottom,
    BottomLeft,
    Left,
}

/// <summary>
/// Pure geometry for the resizable screenshot selection. The overlay owns the
/// pixels and pointer capture; this class owns the rules so moving and resizing
/// cannot drift into negative sizes or leave the monitor.
/// </summary>
public static class SelectionGeometry
{
    public const double MinimumSize = 8;

    public static SelectionHandle HitTest(RectD selection, Pt point, double radius)
    {
        if (selection.IsEmpty) return SelectionHandle.None;

        bool left = Math.Abs(point.X - selection.Left) <= radius;
        bool right = Math.Abs(point.X - selection.Right) <= radius;
        bool top = Math.Abs(point.Y - selection.Top) <= radius;
        bool bottom = Math.Abs(point.Y - selection.Bottom) <= radius;
        bool insideX = point.X >= selection.Left - radius && point.X <= selection.Right + radius;
        bool insideY = point.Y >= selection.Top - radius && point.Y <= selection.Bottom + radius;

        if (left && top) return SelectionHandle.TopLeft;
        if (right && top) return SelectionHandle.TopRight;
        if (right && bottom) return SelectionHandle.BottomRight;
        if (left && bottom) return SelectionHandle.BottomLeft;
        if (top && insideX) return SelectionHandle.Top;
        if (right && insideY) return SelectionHandle.Right;
        if (bottom && insideX) return SelectionHandle.Bottom;
        if (left && insideY) return SelectionHandle.Left;
        return selection.Contains(point) ? SelectionHandle.Move : SelectionHandle.None;
    }

    public static RectD Move(RectD selection, double dx, double dy, RectD bounds)
    {
        double x = Num.Clamp(selection.X + dx, bounds.Left, Math.Max(bounds.Left, bounds.Right - selection.Width));
        double y = Num.Clamp(selection.Y + dy, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - selection.Height));
        return selection with { X = x, Y = y };
    }

    public static RectD Resize(
        RectD selection, SelectionHandle handle, Pt point, RectD bounds)
    {
        double left = selection.Left;
        double top = selection.Top;
        double right = selection.Right;
        double bottom = selection.Bottom;

        if (handle is SelectionHandle.Left or SelectionHandle.TopLeft or SelectionHandle.BottomLeft)
            left = point.X;
        if (handle is SelectionHandle.Right or SelectionHandle.TopRight or SelectionHandle.BottomRight)
            right = point.X;
        if (handle is SelectionHandle.Top or SelectionHandle.TopLeft or SelectionHandle.TopRight)
            top = point.Y;
        if (handle is SelectionHandle.Bottom or SelectionHandle.BottomLeft or SelectionHandle.BottomRight)
            bottom = point.Y;

        left = Num.Clamp(left, bounds.Left, bounds.Right);
        right = Num.Clamp(right, bounds.Left, bounds.Right);
        top = Num.Clamp(top, bounds.Top, bounds.Bottom);
        bottom = Num.Clamp(bottom, bounds.Top, bounds.Bottom);

        if (right - left < MinimumSize)
        {
            if (handle is SelectionHandle.Left or SelectionHandle.TopLeft or SelectionHandle.BottomLeft)
                left = Math.Max(bounds.Left, right - MinimumSize);
            else
                right = Math.Min(bounds.Right, left + MinimumSize);
        }

        if (bottom - top < MinimumSize)
        {
            if (handle is SelectionHandle.Top or SelectionHandle.TopLeft or SelectionHandle.TopRight)
                top = Math.Max(bounds.Top, bottom - MinimumSize);
            else
                bottom = Math.Min(bounds.Bottom, top + MinimumSize);
        }

        return new RectD(left, top, right - left, bottom - top);
    }
}
