using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;

namespace GitManager.Agent;

public sealed record AssistantOptions(string BaseUrl = "https://api.openai.com/v1", string Model = "", bool IncludeDiff = true,
    bool EnableMcp = false, bool UseStreaming = true, int MaxOutputTokens = 2000,
    bool IncludeRepositoryContent = true, string ExcludedPaths = "")
{
    // 解析并校验模型服务基础地址：远端仅允许 HTTPS，本机回环地址额外允许 HTTP，且禁止携带用户信息或查询串。
    public Uri Endpoint
    {
        get
        {
            if (!Uri.TryCreate(BaseUrl.TrimEnd('/') + '/', UriKind.Absolute, out var uri)
                || (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback))
                || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
                throw new ArgumentException("服务地址应为 HTTPS API 基础地址；本机服务也可使用 http://localhost 或 http://127.0.0.1。");
            return uri;
        }
    }
    // 校验模型连接配置与内容访问规则，供助手会话和客户端工厂复用。
    public void Validate()
    {
        _ = Endpoint;
        if (string.IsNullOrWhiteSpace(Model) || Model.Length > 200) throw new ArgumentException("请填写模型名称。");
        ValidateContentAccess();
    }
    // 校验排除路径配置长度，避免异常配置进入策略匹配。
    public void ValidateContentAccess()
    {
        if (ExcludedPaths is null || ExcludedPaths.Length > 8000) throw new ArgumentException("排除路径应为不超过 8000 字符的文本。");
    }
}

public static class AssistantClientFactory
{
    // 创建 OpenAI 兼容的 IChatClient；远端服务强制要求 API Key，本机回环服务缺省时使用占位密钥。
    public static IChatClient Create(AssistantOptions options, string? apiKey)
    {
        options.Validate();
        if (string.IsNullOrWhiteSpace(apiKey) && !options.Endpoint.IsLoopback) throw new ArgumentException("请在助手设置中填写此服务的 API Key。");
        return new OpenAI.Chat.ChatClient(options.Model.Trim(), new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? "local" : apiKey),
            new OpenAIClientOptions { Endpoint = options.Endpoint }).AsIChatClient();
    }
}
