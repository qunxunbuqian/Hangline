using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hangline.Core;
using Hangline.Interop;
using Hangline.Shell;
using Localization = Hangline.Shell.Localization;

namespace Hangline.Overlay;

/// <summary>
/// Quick Look: a normal-sized look at a photo without opening anything.
/// <para>
/// macOS has <c>QLPreviewPanel</c> behind a force click. Windows has no
/// equivalent for a file that is not selected in Explorer, and PowerToys' Peek
/// cannot be summoned from another program, so the line carries its own: the
/// photo at its real aspect, <kbd>←</kbd> / <kbd>→</kbd> along the line,
/// <kbd>Esc</kbd> to put it back.
/// </para>
/// </summary>
public sealed class PreviewHost : Window
{
    private readonly ScaleTransform _zoomTransform = new(1, 1);
    private readonly Image _image = new()
    {
        Stretch = Stretch.Uniform,
        RenderTransformOrigin = new Point(0.5, 0.5),
    };
    private readonly TextBlock _caption = new()
    {
        Foreground = new SolidColorBrush(Color.FromRgb(70, 74, 80)),
        FontSize = 13,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(0, 0, 0, 28),
    };

    private readonly IReadOnlyList<PeggedItem> _items;
    private readonly Grid _surface;
    private readonly Button _previous;
    private readonly Button _next;
    private readonly Button _ocrButton;
    private int _index;
    private double _zoom = 1;
    private RectD _imageRect;
    private bool _closing;

    private PreviewHost(IReadOnlyList<PeggedItem> items, int index)
    {
        _items = items;

        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        ShowInTaskbar = true;
        Topmost = true;
        Background = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.Manual;
        MinWidth = 480;
        MinHeight = 320;

        var monitor = Dpi.MonitorAt(Dpi.CursorPhysical()) ?? Dpi.Monitors().FirstOrDefault();
        if (monitor.Handle != IntPtr.Zero)
        {
            double screenWidth = monitor.Bounds.Width / monitor.Scale;
            double screenHeight = monitor.Bounds.Height / monitor.Scale;
            SizeD window = PreviewGeometry.WindowSize(screenWidth, screenHeight);
            Width = window.Width;
            Height = window.Height;
            Left = monitor.Bounds.X / monitor.Scale + (screenWidth - Width) / 2;
            Top = monitor.Bounds.Y / monitor.Scale + (screenHeight - Height) / 2;
        }
        else
        {
            Width = 1000;
            Height = 720;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        _surface = new Grid
        {
            Focusable = true,
            Background = Brushes.White,
            ClipToBounds = true,
        };
        _image.RenderTransform = _zoomTransform;
        _previous = ArrowButton("‹", HorizontalAlignment.Left);
        _previous.Click += (_, _) => Move(-1);
        _next = ArrowButton("›", HorizontalAlignment.Right);
        _next.Click += (_, _) => Move(1);
        _surface.Children.Add(_image);
        _surface.Children.Add(_previous);
        _surface.Children.Add(_next);
        _surface.Children.Add(_caption);
        string recognizeText = Localization.T("Recognize text");
        _ocrButton = new Button
        {
            Content = recognizeText,
            ToolTip = recognizeText,
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 92,
            Height = 28,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 0, 8),
            Cursor = Cursors.Hand,
        };
        _ocrButton.Click += async (_, _) => await RecognizeCurrentAsync();

        var root = new Grid { Margin = new Thickness(18, 10, 18, 14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.Children.Add(_ocrButton);
        Grid.SetRow(_surface, 1);
        root.Children.Add(_surface);
        Content = root;

        PreviewKeyDown += OnKey;
        MouseWheel += OnWheel;
        MouseLeftButtonDown += OnClick;
        Deactivated += OnDeactivated;
        _surface.SizeChanged += (_, _) => UpdateImageRect();
        Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (_closing || !IsVisible) return;
            Activate();
            Focus();
            Keyboard.Focus(_surface);
        }));
        Show();
        ShowAt(index);
    }

    public static void Show(IReadOnlyList<PeggedItem> items, int index)
    {
        if (items.Count == 0) return;
        _ = new PreviewHost(items, Math.Clamp(index, 0, items.Count - 1));
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (_ocrButton.IsKeyboardFocused && e.Key is (Key.Space or Key.Enter)) return;
        switch (e.Key)
        {
            case Key.Escape or Key.Space or Key.Enter:
                Close();
                e.Handled = true;
                break;
            case Key.Left or Key.Up:
                Move(-1);
                e.Handled = true;
                break;
            case Key.Right or Key.Down:
                Move(1);
                e.Handled = true;
                break;
        }
    }

    private async Task RecognizeCurrentAsync()
    {
        if (!_ocrButton.IsEnabled) return;
        string path = _items[_index].Path;
        _ocrButton.IsEnabled = false;
        try { await OcrResultWindow.ShowForAsync(path, this); }
        finally
        {
            _ocrButton.IsEnabled = true;
            if (IsActive) Keyboard.Focus(_surface);
        }
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_closing || !_ocrButton.IsEnabled) return;
        // WPF can raise this while processing a native window close.
        Dispatcher.BeginInvoke(() =>
        {
            if (!_closing && IsVisible && !IsActive && _ocrButton.IsEnabled) Close();
        });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
        if (e.Cancel) _closing = false;
    }

    private static Button ArrowButton(string label, HorizontalAlignment side) => new()
    {
        Content = label,
        Width = 44,
        Height = 64,
        HorizontalAlignment = side,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(12, 0, 12, 0),
        FontSize = 30,
        Foreground = Brushes.White,
        Background = new SolidColorBrush(Color.FromArgb(150, 20, 20, 22)),
        BorderThickness = new Thickness(0),
        Cursor = Cursors.Hand,
    };

    private void OnClick(object sender, MouseButtonEventArgs e)
    {
        Point point = e.GetPosition(_surface);
        if (!PreviewGeometry.Contains(_imageRect, new Pt(point.X, point.Y)))
            Close();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        PreviewWheelAction action = PreviewGeometry.WheelAction(
            Keyboard.Modifiers.HasFlag(ModifierKeys.Control), e.Delta);
        switch (action)
        {
            case PreviewWheelAction.Previous:
                Move(-1);
                break;
            case PreviewWheelAction.Next:
                Move(1);
                break;
            case PreviewWheelAction.ZoomIn:
                SetZoom(_zoom + 0.15);
                break;
            case PreviewWheelAction.ZoomOut:
                SetZoom(_zoom - 0.15);
                break;
        }
        e.Handled = action != PreviewWheelAction.None;
    }

    private void ShowAt(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        _index = index;
        PeggedItem item = _items[index];

        try
        {
            _zoom = 1;
            _zoomTransform.ScaleX = 1;
            _zoomTransform.ScaleY = 1;
            _image.Source = Load(item.Path);
            UpdateImageRect();
        }
        catch (Exception ex)
        {
            Log.Write($"preview {item.Path}: {ex.Message}");
        }

        string name = Path.GetFileName(item.Path);
        _caption.Text = _items.Count > 1 ? $"{name}    {index + 1} / {_items.Count}" : name;
        Title = _items.Count > 1
            ? $"{name} - {index + 1}/{_items.Count} - Hangline"
            : $"{name} - Hangline";
        _previous.IsEnabled = index > 0;
        _next.IsEnabled = index < _items.Count - 1;
    }

    private void Move(int delta) =>
        ShowAt(PreviewGeometry.NextIndex(_index, _items.Count, delta));

    private void UpdateImageRect()
    {
        if (_image.Source is not BitmapSource source)
        {
            _imageRect = RectD.Empty;
            return;
        }

        RectD fitted = PreviewGeometry.ImageBounds(
            _surface.ActualWidth, _surface.ActualHeight,
            source.PixelWidth, source.PixelHeight);
        _imageRect = PreviewGeometry.ZoomBounds(fitted, _zoom);
    }

    private void SetZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, 1, 4);
        _zoomTransform.ScaleX = _zoom;
        _zoomTransform.ScaleY = _zoom;
        UpdateImageRect();
    }

    /// Decoded lazily and only as large as the screen needs: a 4K screenshot
    /// does not have to sit in memory at full size to be glanced at.
    private static BitmapSource Load(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return image;
    }
}
