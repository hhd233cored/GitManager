using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GitManager.Services;

namespace GitManager.App.Dialogs;

internal static class SourcePreviewWindow
{
    // Citation links never open a local file through the shell; revalidate the current service policy.
    public static async Task ShowAsync(Window owner, RepositoryTools tools, Uri uri)
    {
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2)).Where(parts => parts.Length == 2)
            .GroupBy(parts => parts[0]).ToDictionary(group => group.Key, group => Uri.UnescapeDataString(group.First()[1]));
        if (!query.TryGetValue("path", out var file) || !query.TryGetValue("line", out var number)
            || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var line) || line < 1 || line > 1000000)
            throw new ArgumentException("源码引用格式无效。");
        tools.RequireContext(uri.Host);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var json = await tools.InvokeAsync(new("read_file", uri.Host, file, StartLine: Math.Max(1, line - 20), EndLine: line + 80), timeout.Token);
        tools.RequireContext(uri.Host);
        using var document = JsonDocument.Parse(json);
        var source = document.RootElement;
        var hash = source.GetProperty("hash").GetString();
        var changed = query.TryGetValue("hash", out var previous) && hash != previous;

        var surface = (Brush)Application.Current.FindResource("SurfaceBrush");
        var canvas = (Brush)Application.Current.FindResource("CanvasBrush");
        var border = (Brush)Application.Current.FindResource("BorderBrush");
        var textBrush = (Brush)Application.Current.FindResource("TextBrush");
        var muted = (Brush)Application.Current.FindResource("MutedBrush");
        var mono = (FontFamily)Application.Current.FindResource("MonoFont");

        var headerStack = new StackPanel();
        headerStack.Children.Add(new TextBlock { Text = $"{file} : {line}", FontFamily = mono, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = textBrush });
        headerStack.Children.Add(new TextBlock { Text = (changed ? "文件已变化，以下为当前工作区内容" : "当前工作区内容") + " · SHA256 " + hash, TextWrapping = TextWrapping.Wrap, Foreground = muted, FontSize = 11, Margin = new Thickness(0, 4, 0, 0) });
        var header = new Border { Background = surface, BorderBrush = border, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(16, 12, 16, 12), Child = headerStack };

        var text = string.Join(Environment.NewLine, source.GetProperty("lines").EnumerateArray().Select(item =>
            $"{item.GetProperty("line").GetInt32(),5}  {item.GetProperty("text").GetString()}"));
        var code = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            FontFamily = mono,
            FontSize = 12.5,
            FontWeight = FontWeights.Normal,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(14),
            Background = surface,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var panel = new DockPanel { Background = canvas };
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        panel.Children.Add(code);
        var window = new Window { Owner = owner, Title = "源码引用 · " + file, Width = 900, Height = 640, MinWidth = 400, MinHeight = 250,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = panel, Background = canvas };
        var startLine = source.GetProperty("startLine").GetInt32();
        window.Loaded += (_, _) => code.ScrollToLine(Math.Max(0, line - startLine));
        // Extract all values before disposing the JSON document (ShowDialog keeps it alive until close).
        window.ShowDialog();
    }
}
