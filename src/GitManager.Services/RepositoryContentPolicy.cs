using System.IO.Enumeration;

namespace GitManager.Services;

// One policy is enforced at the service boundary for both the local agent and MCP.
public sealed record RepositoryContentPolicy(bool AllowDiff = true, bool AllowProject = true, string ExcludedPaths = "")
{
    // 内置默认排除目录：涵盖版本控制元数据、云凭证目录以及常见依赖和构建产物目录。
    private static readonly string[] ExcludedDirectories = [".git", ".svn", ".hg", ".aws", ".ssh", ".azure", "node_modules", "bin", "obj", "artifacts", "dist", "build", ".venv", "venv", "__pycache__", ".next"];

    // 依次按内置排除目录、敏感路径规则与用户自定义排除模式（目录前缀或通配符）判断是否拒绝访问。
    public bool Excludes(string relative)
    {
        relative = relative.Replace('\\', '/');
        var parts = relative.Split('/');
        if (parts.Any(part => ExcludedDirectories.Contains(part, StringComparer.OrdinalIgnoreCase))) return true;
        if (parts.Any(RepositoryTools.IsSensitivePath)) return true;
        foreach (var raw in ExcludedPaths.Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pattern = raw.Replace('\\', '/').Trim('/');
            if (relative.Equals(pattern, StringComparison.OrdinalIgnoreCase) || relative.StartsWith(pattern + "/", StringComparison.OrdinalIgnoreCase)
                || FileSystemName.MatchesSimpleExpression(pattern, relative, ignoreCase: true)
                || !pattern.Contains('/') && parts.Any(part => FileSystemName.MatchesSimpleExpression(pattern, part, ignoreCase: true))) return true;
        }
        return false;
    }
}
