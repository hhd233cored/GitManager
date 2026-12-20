using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GitManager.App.Dialogs;

public sealed class TextPromptWindow : Window
{
    private readonly TextBox _input;
    public string Value => _input.Text.Trim();
    public TextPromptWindow(Window owner, string title, string prompt, string initial = "")
    {
        Owner = owner;
        Title = title;
        Style = (Style)FindResource("AppWindowStyle");
        Width = 500;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var stack = new StackPanel { Margin = new Thickness(24, 22, 24, 18) };
        stack.Children.Add(new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("TextBrush"), Margin = new Thickness(0, 0, 0, 10) });
        stack.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("MutedBrush"), Margin = new Thickness(0, 0, 0, 12) });
        _input = new TextBox { Text = initial, MinHeight = 32 };
        stack.Children.Add(_input);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 76, Margin = new Thickness(0, 0, 8, 0) };
        var submit = new Button { Content = "确定", IsDefault = true, MinWidth = 80, Style = (Style)FindResource("PrimaryButton") };
        submit.Click += (_, _) => { if (Value.Length > 0) DialogResult = true; else _input.Focus(); };
        buttons.Children.Add(cancel);
        buttons.Children.Add(submit);

        var footer = new Border
        {
            Background = (Brush)FindResource("SurfaceBrush"),
            BorderBrush = (Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 12, 24, 12),
            Child = buttons
        };
        var layout = new DockPanel { Background = (Brush)FindResource("CanvasBrush") };
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        layout.Children.Add(stack);
        Content = layout;
        Loaded += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }
}
