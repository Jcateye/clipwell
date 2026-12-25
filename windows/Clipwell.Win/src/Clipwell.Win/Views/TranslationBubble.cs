using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace Clipwell.Win.Views;

internal sealed class TranslationBubble : Window
{
    private readonly TextBlock _status = new() { Foreground = Brushes.LightGray, FontSize = 12 };
    private readonly FlowDocument _document = new() { PagePadding = new Thickness(0), FontSize = 15,
        Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(9) };
    private bool _finished;

    public TranslationBubble(string title, Paragraph original)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Width = Math.Min(405, SystemParameters.WorkArea.Width - 30);
        SizeToContent = SizeToContent.Height;
        Left = SystemParameters.WorkArea.Right - Width - 16;
        Top = SystemParameters.WorkArea.Top + 16;
        var stack = new StackPanel();
        var header = new DockPanel();
        var close = new Button { Content = "×", FontSize = 18, Width = 26, Height = 26, ToolTip = "Close",
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White };
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(new TextBlock { Text = title, Foreground = Brushes.LightCyan, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        stack.Children.Add(header);
        stack.Children.Add(_status);
        _document.Blocks.Add(new Paragraph(new Run("Translating…")) { Margin = new Thickness(0, 9, 0, 9) });
        _document.Blocks.Add(original);
        stack.Children.Add(new RichTextBox { Document = _document, Background = Brushes.Transparent, Foreground = Brushes.White,
            BorderThickness = new Thickness(0), Padding = new Thickness(0), IsReadOnly = true, IsReadOnlyCaretVisible = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Min(325, SystemParameters.WorkArea.Height * .6) });
        Content = new Border { Child = stack, Background = new SolidColorBrush(Color.FromArgb(228, 24, 29, 36)),
            CornerRadius = new CornerRadius(17), Padding = new Thickness(17, 12, 17, 16) };
        _timer.Tick += (_, _) => Close();
        Closed += (_, _) => _timer.Stop();
        MouseEnter += (_, _) => _timer.Stop();
        MouseLeave += (_, _) => { if (_finished) _timer.Start(); };
        SetPaste(false);
    }

    public void SetPaste(bool translated) => _status.Text = translated ? "Ctrl+V · Translation" : "Ctrl+V · Original";

    public void Finish(Paragraph result)
    {
        result.Margin = new Thickness(0, 9, 0, 12);
        result.BorderBrush = Brushes.SlateGray;
        result.BorderThickness = new Thickness(0, 0, 0, 1);
        result.Padding = new Thickness(0, 0, 0, 10);
        _document.Blocks.InsertBefore(_document.Blocks.FirstBlock!, result);
        _document.Blocks.Remove(result.NextBlock!);
        _finished = true;
        if (!IsMouseOver && IsVisible) _timer.Start();
    }
}
