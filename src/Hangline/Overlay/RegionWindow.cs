using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Hangline.Core;
using Hangline.Interop;
using Localization = Hangline.Shell.Localization;

namespace Hangline.Overlay;

public readonly record struct RegionSelection(RectD Selection, bool RecognizeText);

/// <summary>
/// A WeChat-like capture editor: drag once, then move or resize the selection
/// with eight handles before confirming. The green check saves the screenshot;
/// the adjacent OCR toggle decides whether text recognition opens afterwards.
/// </summary>
public sealed class RegionWindow : Window
{
    private enum DragMode { None, Creating, Moving, Resizing }

    private readonly Canvas _canvas = new();
    private readonly Rectangle _top = Shade(), _bottom = Shade(), _left = Shade(), _right = Shade();
    private readonly Rectangle _band = new()
    {
        Stroke = new SolidColorBrush(Color.FromRgb(76, 194, 255)),
        StrokeThickness = 2,
        Fill = Brushes.Transparent,
    };
    private readonly TextBlock _readout = new()
    {
        Foreground = Brushes.White,
        FontSize = 12,
        Background = new SolidColorBrush(Color.FromArgb(210, 30, 30, 30)),
        Padding = new Thickness(6, 3, 6, 3),
        IsHitTestVisible = false,
    };
    private readonly Dictionary<SelectionHandle, Rectangle> _handles = [];
    private readonly Border _toolbar;

    private readonly double _scale;
    private readonly RectD _origin;
    private Pt _start;
    private Pt _dragStart;
    private RectD _startSelection;
    private RectD _dipSelection;
    private RectD _selection;
    private SelectionHandle _handle;
    private DragMode _mode;
    private bool _hasSelection;
    private bool _recognizeText;

    private RegionWindow(MonitorInfo monitor)
    {
        _scale = monitor.Scale;
        _origin = monitor.Bounds;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Cursor = Cursors.Cross;
        Background = Backdrop(monitor) ?? new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
        AllowsTransparency = false;
        Focusable = true;

        Left = monitor.Bounds.X / monitor.Scale;
        Top = monitor.Bounds.Y / monitor.Scale;
        Width = monitor.Bounds.Width / monitor.Scale;
        Height = monitor.Bounds.Height / monitor.Scale;

        _canvas.Children.Add(_top);
        _canvas.Children.Add(_bottom);
        _canvas.Children.Add(_left);
        _canvas.Children.Add(_right);
        _canvas.Children.Add(_band);
        _canvas.Children.Add(_readout);
        AddHandles();

        var ocr = new Button
        {
            Content = Localization.T("Recognize text"),
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = Localization.T("Recognize text"),
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromRgb(36, 112, 178)),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
        };
        ocr.Click += (_, _) => Confirm(CaptureAction.RecognizeText);
        var confirm = ActionButton("✓", Color.FromRgb(52, 199, 89));
        confirm.ToolTip = Localization.T("Save");
        confirm.Click += (_, _) => Confirm(CaptureAction.Save);
        var cancel = ActionButton("×", Color.FromRgb(92, 92, 96));
        cancel.ToolTip = Localization.T("Cancel");
        cancel.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        };
        actions.Children.Add(ocr);
        actions.Children.Add(confirm);
        actions.Children.Add(cancel);
        _toolbar = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(43, 43, 43)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(82, 82, 86)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 6, 8, 6),
            Child = actions,
            Visibility = Visibility.Collapsed,
            Effect = new DropShadowEffect
            {
                BlurRadius = 16,
                ShadowDepth = 3,
                Opacity = 0.35,
            },
        };
        _canvas.Children.Add(_toolbar);
        Content = _canvas;

        KeyDown += OnKey;
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
    }

    private static Rectangle Shade() =>
        new() { Fill = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };

    private static Button ActionButton(string content, Color color) => new()
    {
        Content = content,
        Width = 30,
        Height = 30,
        Padding = new Thickness(0),
        Margin = new Thickness(0, 0, 6, 0),
        FontSize = 17,
        FontWeight = FontWeights.SemiBold,
        Foreground = Brushes.White,
        Background = new SolidColorBrush(color),
        BorderThickness = new Thickness(0),
        Cursor = Cursors.Hand,
    };

    private void AddHandles()
    {
        foreach (SelectionHandle handle in new[]
                 {
                     SelectionHandle.TopLeft, SelectionHandle.Top, SelectionHandle.TopRight,
                     SelectionHandle.Right, SelectionHandle.BottomRight, SelectionHandle.Bottom,
                     SelectionHandle.BottomLeft, SelectionHandle.Left,
                 })
        {
            var square = new Rectangle
            {
                Width = 9,
                Height = 9,
                Fill = Brushes.White,
                Stroke = new SolidColorBrush(Color.FromRgb(76, 194, 255)),
                StrokeThickness = 1.5,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };
            _handles[handle] = square;
            _canvas.Children.Add(square);
        }
    }

    private Pt At(MouseEventArgs e)
    {
        Point p = e.GetPosition(_canvas);
        return new Pt(p.X, p.Y);
    }

    private RectD CanvasBounds => new(0, 0, _canvas.ActualWidth, _canvas.ActualHeight);

    public static RegionSelection? Select(MonitorInfo monitor)
    {
        var window = new RegionWindow(monitor);
        Shell.Log.Write($"region: want {window.Left},{window.Top} {window.Width}x{window.Height}");
        bool? ok = window.ShowDialog();
        Shell.Log.Write($"region closed: result={ok} ocr={window._recognizeText}");
        return ok == true && !window._selection.IsEmpty
            ? new RegionSelection(window._selection, window._recognizeText)
            : null;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        Shell.Log.Write($"region rendered: actual {ActualWidth}x{ActualHeight} at {Left},{Top}");
        Draw(RectD.Empty);
        base.OnContentRendered(e);
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        if (_toolbar.IsMouseOver) return;

        Pt at = At(e);
        if (_hasSelection)
        {
            _handle = SelectionGeometry.HitTest(_dipSelection, at, 8);
            if (_handle == SelectionHandle.Move)
            {
                _mode = DragMode.Moving;
                _dragStart = at;
                _startSelection = _dipSelection;
                CaptureMouse();
                e.Handled = true;
                return;
            }
            if (_handle != SelectionHandle.None)
            {
                _mode = DragMode.Resizing;
                _dragStart = at;
                _startSelection = _dipSelection;
                CaptureMouse();
                e.Handled = true;
                return;
            }
        }

        _start = at;
        _mode = DragMode.Creating;
        _hasSelection = false;
        _toolbar.Visibility = Visibility.Collapsed;
        SetHandlesVisible(false);
        Draw(new RectD(at.X, at.Y, 0, 0));
        CaptureMouse();
        e.Handled = true;
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        Pt at = At(e);
        if (_mode == DragMode.Creating)
        {
            Draw(RectD.FromPoints(_start, at));
            return;
        }
        if (_mode == DragMode.Moving)
        {
            Draw(SelectionGeometry.Move(_startSelection, at.X - _dragStart.X, at.Y - _dragStart.Y, CanvasBounds));
            return;
        }
        if (_mode == DragMode.Resizing)
        {
            Draw(SelectionGeometry.Resize(_startSelection, _handle, at, CanvasBounds));
            return;
        }

        Cursor = !_hasSelection
            ? Cursors.Cross
            : CursorFor(SelectionGeometry.HitTest(_dipSelection, at, 8));
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (_mode == DragMode.None) return;

        Pt at = At(e);
        if (_mode == DragMode.Creating)
        {
            RectD created = RectD.FromPoints(_start, at);
            if (created.Width >= SelectionGeometry.MinimumSize &&
                created.Height >= SelectionGeometry.MinimumSize)
            {
                _hasSelection = true;
                Draw(created);
            }
            else
            {
                Draw(RectD.Empty);
            }
        }

        _mode = DragMode.None;
        ReleaseMouseCapture();
        if (_hasSelection) UpdateChrome();
        e.Handled = true;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); return; }
        if (e.Key == Key.Enter && _hasSelection) Confirm(CaptureAction.Save);
    }

    private void Confirm(CaptureAction action)
    {
        if (!_hasSelection) return;
        _recognizeText = CaptureActionRules.ShouldRecognize(action);
        _selection = ToPhysical(_dipSelection);
        DialogResult = true;
    }

    private RectD ToPhysical(RectD dip) => new(
        Math.Round(_origin.X + dip.X * _scale),
        Math.Round(_origin.Y + dip.Y * _scale),
        Math.Round(dip.Width * _scale),
        Math.Round(dip.Height * _scale));

    private static Brush? Backdrop(MonitorInfo monitor)
    {
        if (Gdi.Capture(monitor.Bounds) is not { } png) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.StreamSource = new MemoryStream(png);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return new ImageBrush(image);
        }
        catch (Exception ex)
        {
            Shell.Log.Write($"region backdrop: {ex.GetType().Name} {ex.Message}");
            return null;
        }
    }

    private void Draw(RectD dip)
    {
        _dipSelection = dip;
        double w = _canvas.ActualWidth, h = _canvas.ActualHeight;

        Place(_top, 0, 0, w, dip.Y);
        Place(_bottom, 0, dip.Bottom, w, Math.Max(0, h - dip.Bottom));
        Place(_left, 0, dip.Y, dip.X, dip.Height);
        Place(_right, dip.Right, dip.Y, Math.Max(0, w - dip.Right), dip.Height);

        Canvas.SetLeft(_band, dip.X);
        Canvas.SetTop(_band, dip.Y);
        _band.Width = Math.Max(0, dip.Width);
        _band.Height = Math.Max(0, dip.Height);

        RectD real = ToPhysical(dip);
        _readout.Text = $"{(int)real.Width} × {(int)real.Height}";
        Canvas.SetLeft(_readout, Math.Max(0, dip.X - 2));
        Canvas.SetTop(_readout, Math.Max(0, dip.Y - 24));
        _readout.Visibility = dip.Width > 0 ? Visibility.Visible : Visibility.Hidden;

        UpdateChrome();
    }

    private void UpdateChrome()
    {
        if (!_hasSelection || _dipSelection.IsEmpty)
        {
            SetHandlesVisible(false);
            _toolbar.Visibility = Visibility.Collapsed;
            return;
        }

        SetHandlesVisible(true);
        PositionHandle(SelectionHandle.TopLeft, _dipSelection.Left, _dipSelection.Top);
        PositionHandle(SelectionHandle.Top, _dipSelection.CenterX, _dipSelection.Top);
        PositionHandle(SelectionHandle.TopRight, _dipSelection.Right, _dipSelection.Top);
        PositionHandle(SelectionHandle.Right, _dipSelection.Right, _dipSelection.CenterY);
        PositionHandle(SelectionHandle.BottomRight, _dipSelection.Right, _dipSelection.Bottom);
        PositionHandle(SelectionHandle.Bottom, _dipSelection.CenterX, _dipSelection.Bottom);
        PositionHandle(SelectionHandle.BottomLeft, _dipSelection.Left, _dipSelection.Bottom);
        PositionHandle(SelectionHandle.Left, _dipSelection.Left, _dipSelection.CenterY);

        _toolbar.Visibility = Visibility.Visible;
        _toolbar.Measure(new Size(_canvas.ActualWidth, _canvas.ActualHeight));
        Size size = _toolbar.DesiredSize;
        double x = Math.Min(Math.Max(8, _dipSelection.Right - size.Width), Math.Max(8, _canvas.ActualWidth - size.Width - 8));
        double y = _dipSelection.Bottom + 8;
        if (y + size.Height > _canvas.ActualHeight - 8)
            y = Math.Max(8, _dipSelection.Top - size.Height - 8);
        Canvas.SetLeft(_toolbar, x);
        Canvas.SetTop(_toolbar, y);
    }

    private void PositionHandle(SelectionHandle handle, double x, double y)
    {
        Rectangle square = _handles[handle];
        Canvas.SetLeft(square, x - square.Width / 2);
        Canvas.SetTop(square, y - square.Height / 2);
    }

    private void SetHandlesVisible(bool visible)
    {
        foreach (Rectangle square in _handles.Values)
            square.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private static Cursor CursorFor(SelectionHandle handle) => handle switch
    {
        SelectionHandle.TopLeft or SelectionHandle.BottomRight => Cursors.SizeNWSE,
        SelectionHandle.TopRight or SelectionHandle.BottomLeft => Cursors.SizeNESW,
        SelectionHandle.Top or SelectionHandle.Bottom => Cursors.SizeNS,
        SelectionHandle.Left or SelectionHandle.Right => Cursors.SizeWE,
        SelectionHandle.Move => Cursors.SizeAll,
        _ => Cursors.Cross,
    };

    private static void Place(Rectangle r, double x, double y, double width, double height)
    {
        Canvas.SetLeft(r, x);
        Canvas.SetTop(r, y);
        r.Width = Math.Max(0, width);
        r.Height = Math.Max(0, height);
    }
}
