using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GitManager.Agent;
using GitManager.App.Controls;
using GitManager.App.ViewModels;
using GitManager.Contracts;
using Microsoft.Extensions.AI;

namespace GitManager.App.Dialogs;

public sealed class AssistantSettingsWindow : Window
{
    private readonly TextBox _url;
    private readonly TextBox _model;
    private readonly PasswordBox _key;
    private readonly CheckBox _deleteKey;
    private readonly CheckBox _includeDiff;
    private readonly CheckBox _includeProject;
    private readonly TextBox _excludedPaths;
    private readonly CheckBox _streaming;
    private readonly TextBox _maxOutputTokens;
    private readonly CheckBox _mcp;
    private readonly TextBlock _status;
    private readonly AssistantViewModel _viewModel;
    private readonly CancellationTokenSource _closed = new();
    public AssistantSettingsWindow(Window owner, AssistantViewModel viewModel)
    {
        _viewModel = viewModel;
        Owner = owner; Title = "助手设置"; Width = 620; Height = 640;
        Style = (Style)FindResource("AppWindowStyle");
        MinWidth = 490; MinHeight = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;

        var panel = new StackPanel { Margin = new Thickness(18, 16, 18, 18) };
        panel.Children.Add(Note("支持 OpenAI 兼容的 Chat Completions 接口。Ollama、LM Studio 等本机服务请使用其兼容接口地址。"));

        var connectionCard = SectionCard("模型连接");
        var connectionBody = (StackPanel)connectionCard.Child;
        _url = AddField(connectionBody, "API 基础地址（例如 https://服务地址/v1）", viewModel.Options.BaseUrl, "AssistantBaseUrl");
        _model = AddField(connectionBody, "模型名称（需支持工具调用）", viewModel.Options.Model, "AssistantModel");
        connectionBody.Children.Add(FieldLabel("API Key"));
        _key = new PasswordBox { Name = "AssistantApiKey", Padding = new Thickness(9, 6, 9, 6), MinHeight = 32 };
        connectionBody.Children.Add(_key);
        connectionBody.Children.Add(Note("密钥存放在 Windows 凭据管理器，按服务地址分别保存。留空保留该地址已保存的密钥；本机服务可不填。"));
        _deleteKey = new CheckBox { Content = "清除该服务已保存的密钥", Margin = new Thickness(0, 6, 0, 2) };
        connectionBody.Children.Add(_deleteKey);
        panel.Children.Add(connectionCard);

        var privacyCard = SectionCard("上下文与隐私边界");
        var privacyBody = (StackPanel)privacyCard.Child;
        _includeDiff = new CheckBox { Name = "AssistantIncludeDiff", Content = "允许共享仓库内容（Diff、源码及搜索片段）", IsChecked = viewModel.Options.IncludeDiff, Margin = new Thickness(0, 2, 0, 8) };
        _includeProject = new CheckBox { Name = "AssistantIncludeProject", Content = "启用项目概况、文件浏览、源码阅读与代码搜索", IsChecked = viewModel.Options.IncludeRepositoryContent, Margin = new Thickness(0, 0, 0, 6) };
        _excludedPaths = new TextBox
        {
            Name = "AssistantExcludedPaths",
            Text = viewModel.Options.ExcludedPaths,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(9, 7, 9, 7),
            Height = 62,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxLength = 8000,
            Margin = new Thickness(0, 4, 0, 2)
        };
        privacyBody.Children.Add(_includeDiff);
        privacyBody.Children.Add(_includeProject);
        privacyBody.Children.Add(Note("读取的内容会发给所选模型服务；启用 MCP 时也受这些设置约束。默认排除常见密钥、链接、依赖与构建目录。"));
        privacyBody.Children.Add(Note("额外排除路径：每行一个仓库相对路径、目录或 * 通配模式，例如 private、*.local.json。对 Diff、项目阅读和 MCP 同时生效。"));
        privacyBody.Children.Add(_excludedPaths);
        panel.Children.Add(privacyCard);

        var outputCard = SectionCard("响应与输出");
        var outputBody = (StackPanel)outputCard.Child;
        _streaming = new CheckBox { Content = "流式显示回答（服务不支持时可关闭）", IsChecked = viewModel.Options.UseStreaming, Margin = new Thickness(0, 2, 0, 4) };
        outputBody.Children.Add(_streaming);
        _maxOutputTokens = AddField(outputBody, "最大输出 Token 数（256–8000）", Math.Clamp(viewModel.Options.MaxOutputTokens, 256, 8000).ToString(), "AssistantMaxOutputTokens");
        panel.Children.Add(outputCard);

        var mcpPanel = new StackPanel { Margin = new Thickness(18, 16, 18, 18) };
        var mcpCard = SectionCard("本机 MCP 服务");
        var mcpBody = (StackPanel)mcpCard.Child;
        _mcp = new CheckBox { Name = "AssistantEnableMcp", Content = "启用本机 MCP，开放当前选中的仓库", IsChecked = viewModel.Options.EnableMcp, Margin = new Thickness(0, 2, 0, 8) };
        mcpBody.Children.Add(_mcp);
        mcpBody.Children.Add(Note("外部客户端使用下方配置连接。GitManager 需保持运行。切换仓库或分支后，客户端应重新读取当前仓库。写操作仍需在 GitManager 界面查看预览并执行。"));
        var config = new TextBox
        {
            Name = "McpConfigurationText",
            Text = viewModel.McpConfiguration,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(10, 8, 10, 8),
            MaxHeight = 115,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 8, 0, 10),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11
        };
        mcpBody.Children.Add(config);
        var copy = new Button { Content = "复制 MCP 配置", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 5, 12, 5) };
        copy.Click += (_, _) => Clipboard.SetText(config.Text);
        mcpBody.Children.Add(copy);
        mcpPanel.Children.Add(mcpCard);

        var accountPane = new CloudAccountPane(viewModel, _closed.Token);
        accountPane.PreferencesApplied += ApplyCloudPreferences;
        var modelPage = ScrollPage(panel);
        var mcpPage = ScrollPage(mcpPanel);
        var sections = new (string Name, string Label, FrameworkElement View)[]
        {
            ("ModelSettingsTab", "连接模型", modelPage),
            ("AccountSettingsTab", "账号与备份", accountPane),
            ("McpSettingsTab", "MCP 设置", mcpPage)
        };

        _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("BlueBrush"), FontSize = 11.5, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var test = new Button { Name = "TestAssistantConnectionButton", Content = "测试连接", Margin = new Thickness(0, 0, 8, 0), MinWidth = 86 };
        test.Click += TestConnection;
        var cancel = new Button { IsCancel = true, MinWidth = 70 };
        var save = new Button { Name = "SaveAssistantSettingsButton", Content = "保存", MinWidth = 84, Margin = new Thickness(8, 0, 0, 0), Style = (Style)FindResource("PrimaryButton") };
        save.Click += (_, _) =>
        {
            try { viewModel.SaveOptions(CurrentOptions(), _key.Password, _deleteKey.IsChecked == true); DialogResult = true; }
            catch (Exception ex) { _status.Text = AssistantViewModel.SafeError(ex, _key.Password); }
        };
        buttons.Children.Add(test); buttons.Children.Add(cancel); buttons.Children.Add(save);
        var footerBar = new Border
        {
            Background = (Brush)FindResource("SurfaceBrush"),
            BorderBrush = (Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 10, 18, 10)
        };
        var footer = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_status);
        footerBar.Child = footer;

        var navigation = new UniformGrid { Rows = 1, Columns = 3, Height = 44 };
        var pages = new Grid { Background = (Brush)FindResource("CanvasBrush") };
        foreach (var section in sections)
        {
            section.View.Visibility = Visibility.Collapsed;
            pages.Children.Add(section.View);
            var tab = new RadioButton { Name = section.Name, Content = section.Label, GroupName = "AssistantSettings", Style = (Style)FindResource("TabButton") };
            tab.Checked += (_, _) =>
            {
                foreach (var page in sections)
                    page.View.Visibility = page.View == section.View ? Visibility.Visible : Visibility.Collapsed;
                var showingAccount = section.View == accountPane;
                cancel.Content = showingAccount ? "关闭" : "取消";
                save.Visibility = _status.Visibility = showingAccount ? Visibility.Collapsed : Visibility.Visible;
                test.Visibility = section.View == modelPage ? Visibility.Visible : Visibility.Collapsed;
                if (showingAccount) accountPane.Activate();
            };
            navigation.Children.Add(tab);
        }

        var layout = new DockPanel { Background = (Brush)FindResource("CanvasBrush") };
        DockPanel.SetDock(navigation, Dock.Top);
        DockPanel.SetDock(footerBar, Dock.Bottom);
        layout.Children.Add(navigation);
        layout.Children.Add(footerBar);
        layout.Children.Add(pages);
        Content = layout;
        ((RadioButton)navigation.Children[0]).IsChecked = true;
        Closed += (_, _) => { _closed.Cancel(); _closed.Dispose(); };
    }

    private Border SectionCard(string title)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextBrush"),
            Margin = new Thickness(0, 0, 0, 8)
        });
        return new Border
        {
            Background = (Brush)FindResource("SurfaceBrush"),
            BorderBrush = (Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 11, 14, 12),
            Margin = new Thickness(0, 6, 0, 4),
            Child = body
        };
    }

    private ScrollViewer ScrollPage(FrameworkElement content) => new()
    {
        Content = content,
        Background = (Brush)FindResource("CanvasBrush"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };
    private AssistantOptions CurrentOptions()
    {
        if (!int.TryParse(_maxOutputTokens.Text, out var maxOutputTokens) || !SyncedPreferences.IsValidTokenLimit(maxOutputTokens))
            throw new ArgumentException("最大输出 Token 数须为 256–8000。");
        return new(_url.Text.Trim(), _model.Text.Trim(), _includeDiff.IsChecked == true,
            _mcp.IsChecked == true, _streaming.IsChecked == true, maxOutputTokens, _includeProject.IsChecked == true, _excludedPaths.Text);
    }

    private void ApplyCloudPreferences(SyncedPreferences preferences)
    {
        _model.Text = preferences.Model;
        _streaming.IsChecked = preferences.UseStreaming;
        _maxOutputTokens.Text = preferences.MaxOutputTokens.ToString();
    }
    private async void TestConnection(object sender, RoutedEventArgs args)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        _status.Text = "正在测试…";
        string? key = null;
        try
        {
            var options = CurrentOptions();
            key = _key.Password.Length > 0 ? _key.Password : _deleteKey.IsChecked == true ? null : _viewModel.ReadSecret(options.BaseUrl);
            using var client = AssistantClientFactory.Create(options, key);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            var response = await client.GetResponseAsync("Reply with OK.", new ChatOptions { MaxOutputTokens = 128 }, timeout.Token);
            _status.Text = string.IsNullOrWhiteSpace(response.Text) ? "服务已响应，但未返回文字。请检查模型是否支持文字和工具调用。" : "连接成功。可保存设置后使用助手。";
        }
        catch (OperationCanceledException) { _status.Text = "测试已取消或超时。"; }
        catch (Exception ex) { _status.Text = AssistantViewModel.SafeError(ex, key); }
        finally { button.IsEnabled = true; }
    }
    private TextBlock FieldLabel(string text) => new()
    {
        Text = text,
        FontSize = 11.5,
        Foreground = (Brush)FindResource("SecondaryTextBrush"),
        Margin = new Thickness(0, 8, 0, 5)
    };
    private TextBox AddField(Panel parent, string label, string value, string name)
    {
        parent.Children.Add(FieldLabel(label));
        var text = new TextBox { Name = name, Text = value, MinHeight = 32, Padding = new Thickness(9, 6, 9, 6) };
        parent.Children.Add(text); return text;
    }
    private TextBlock Note(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)FindResource("MutedBrush"),
        FontSize = 11,
        Margin = new Thickness(0, 4, 0, 4)
    };
}
