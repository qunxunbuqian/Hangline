using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hangline.Ocr;
using Hangline.Shell;
using Localization = Hangline.Shell.Localization;

namespace Hangline.Overlay;

/// <summary>
/// Selectable OCR output. This is deliberately a plain text window rather than
/// an image overlay: once recognizer lines are joined, the useful actions are
/// selecting, correcting, and copying text.
/// </summary>
public sealed class OcrResultWindow : Window
{
    private static readonly Brush Face = new SolidColorBrush(Color.FromRgb(246, 246, 248));
    private static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(110, 116, 126));
    private static readonly Brush Rule = new SolidColorBrush(Color.FromRgb(220, 223, 228));

    private readonly string _path;
    private readonly OcrReadResult _result;
    private readonly string? _error;
    private readonly TextBlock _status = new()
    {
        Foreground = Dim,
        FontSize = 11.5,
        Margin = new Thickness(0, 0, 0, 8),
        TextWrapping = TextWrapping.Wrap,
    };

    public OcrResultWindow(string path, OcrReadResult result, string? error = null)
    {
        _path = path;
        _result = result;
        _error = error;

        Title = T("Hangline OCR");
        Width = 720;
        Height = 520;
        MinWidth = 480;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        Background = Face;

        Content = Build();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loaded += (_, _) => Activate();
    }

    public static async Task ShowForAsync(string path, Window? owner = null)
    {
        OcrReadResult result;
        string? error = null;
        try
        {
            result = await OcrService.ReadAsync(path);
        }
        catch (Exception ex)
        {
            Log.Error("ocr", ex);
            result = new OcrReadResult("", "", 0);
            error = ex.Message;
        }
        if (owner is { IsVisible: false }) return;
        var window = new OcrResultWindow(path, result, error);
        if (owner is null) window.Show();
        else
        {
            window.Owner = owner;
            window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.ShowDialog();
        }
    }

    private FrameworkElement Build()
    {
        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new StackPanel();
        heading.Children.Add(new TextBlock
        {
            Text = Path.GetFileName(_path),
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        heading.Children.Add(new TextBlock
        {
            Text = _result.LanguageTag.Length == 0
                ? T("OCR")
                : Localization.TFormat("OCR language: {0}", _result.LanguageTag),
            Foreground = Dim,
            FontSize = 11.5,
            Margin = new Thickness(0, 3, 0, 0),
        });
        root.Children.Add(heading);

        _status.Text = StatusText();
        Grid.SetRow(_status, 1);
        root.Children.Add(_status);

        var text = new TextBox
        {
            Text = _result.Text,
            IsReadOnly = true,
            AcceptsReturn = true,
            AcceptsTab = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FontSize = 14,
            Padding = new Thickness(10),
            BorderBrush = Rule,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
        };
        Grid.SetRow(text, 2);
        root.Children.Add(text);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
        };
        var copy = new Button
        {
            Content = T("Copy All"),
            Padding = new Thickness(14, 5, 14, 5),
            Margin = new Thickness(0, 0, 8, 0),
            IsEnabled = _result.HasText,
        };
        copy.Click += (_, _) =>
        {
            try
            {
                System.Windows.Clipboard.SetText(_result.Text);
                _status.Text = T("Copied");
            }
            catch (Exception ex)
            {
                _status.Text = Localization.TFormat("OCR failed: {0}", ex.Message);
            }
        };
        var close = new Button
        {
            Content = T("Close"),
            Padding = new Thickness(14, 5, 14, 5),
            IsCancel = true,
        };
        close.Click += (_, _) => Close();
        actions.Children.Add(copy);
        actions.Children.Add(close);
        Grid.SetRow(actions, 3);
        root.Children.Add(actions);
        return root;
    }

    private string StatusText()
    {
        if (!string.IsNullOrWhiteSpace(_error))
            return Localization.TFormat("OCR failed: {0}", _error);
        if (!_result.HasText) return T("No text was recognized");
        return T("Recognized text");
    }

    private static string T(string text) => Localization.T(text);
}
