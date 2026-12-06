using System.ComponentModel;
using GitManager.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

var builder = Host.CreateApplicationBuilder(args);
// 将所有日志输出重定向到 stderr，确保 stdout 专用于 MCP stdio 协议通信。
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
// 解析可选的 --pipe 参数，通过本机命名管道桥接到运行中的 GitManager 宿主进程。
var pipeArgument = Array.IndexOf(args, "--pipe");
if (pipeArgument >= 0 && pipeArgument + 1 >= args.Length) throw new ArgumentException("--pipe requires a pipe name.");
builder.Services.AddSingleton(new LocalToolBridgeClient(pipeArgument >= 0 ? args[pipeArgument + 1] : null));
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<GitTools>();
await builder.Build().RunAsync();

// 对外暴露的 MCP 工具集：所有调用均经由本地管道转发，并基于不透明的 repositoryId 隔离仓库访问。
[McpServerToolType]
public sealed class GitTools(LocalToolBridgeClient bridge)
{
    // 项目阅读类只读工具：查询项目概况、分页目录、按行源码与字面搜索。
    [McpServerTool(Name = "get_project_overview", ReadOnly = true), Description("Read a static working-tree project overview, manifest and README excerpts with source citations. No build/configuration is executed. Subject to GitManager content-sharing and excluded-path settings.")]
    public Task<string> Overview(string repositoryId, CancellationToken cancellationToken) => bridge.InvokeAsync(new("get_project_overview", repositoryId), cancellationToken);

    // 按目录深度与分页游标浏览受管仓库内的可见文件。
    [McpServerTool(Name = "list_files", ReadOnly = true), Description("Browse working-tree Git files, excluding credentials, links, dependencies, build outputs and user exclusions. Relative directory or empty root; depth 1-8, limit 1-200. Follow nextSkip.")]
    public Task<string> Files(string repositoryId, CancellationToken cancellationToken, string? filePath = null, int depth = 2, int limit = 100, int skip = 0) =>
        bridge.InvokeAsync(new("list_files", repositoryId, filePath, Limit: limit, Skip: skip, Depth: depth), cancellationToken);

    // 按 1 起始行区间读取单个工作区文本文件，附带内容哈希与引用地址。
    [McpServerTool(Name = "read_file", ReadOnly = true), Description("Read working-tree text by 1-based line range, maximum 200 lines/16000 characters, file maximum 1MB. Returns hash, source citation, truncation and continuation. No arbitrary filesystem paths.")]
    public Task<string> Read(string repositoryId, string filePath, CancellationToken cancellationToken, int startLine = 1, int endLine = 200) =>
        bridge.InvokeAsync(new("read_file", repositoryId, filePath, StartLine: startLine, EndLine: endLine), cancellationToken);

    // 在限定路径范围内执行字面文本搜索并返回分页结果。
    [McpServerTool(Name = "search_code", ReadOnly = true), Description("Literal working-tree text search, not semantic references. Restrict filePath to a file/directory, or empty for root. Maximum 100 results/page. Follow nextSkip; narrow filePath when scanLimited. Returns source lines/hashes/citations.")]
    public Task<string> Search(string repositoryId, string query, CancellationToken cancellationToken, string? filePath = null, int limit = 30, int skip = 0, bool matchCase = false) =>
        bridge.InvokeAsync(new("search_code", repositoryId, filePath, Limit: limit, Skip: skip, Query: query, MatchCase: matchCase), cancellationToken);

    // 仓库状态与历史类只读工具：获取当前共享仓库 ID、状态、历史、提交详情及 Diff。
    [McpServerTool(Name = "get_active_repository", ReadOnly = true), Description("Get the repository explicitly shared by the running GitManager application. Use its opaque ID for subsequent tools. No arbitrary filesystem paths are accepted.")]
    public Task<string> Active(CancellationToken cancellationToken) => bridge.InvokeAsync(new("get_active_repository"), cancellationToken);

    // 读取当前共享仓库的分支、上游计数、变更列表及冲突状态。
    [McpServerTool(Name = "get_repository_status", ReadOnly = true), Description("Read branch, cached upstream counts, changed files and active conflicts in the shared repository.")]
    public Task<string> Status(string repositoryId, CancellationToken cancellationToken) => bridge.InvokeAsync(new("get_repository_status", repositoryId), cancellationToken);

    // 分页读取当前分支的提交历史摘要。
    [McpServerTool(Name = "get_commit_history", ReadOnly = true), Description("Read paged current-branch history, without author email. Maximum 50 commits per page.")]
    public Task<string> History(string repositoryId, CancellationToken cancellationToken, int limit = 20, int skip = 0) =>
        bridge.InvokeAsync(new("get_commit_history", repositoryId, Limit: limit, Skip: skip), cancellationToken);

    // 按完整提交 SHA 读取提交说明、统计与涉及文件列表。
    [McpServerTool(Name = "get_commit_details", ReadOnly = true), Description("Read a commit's message, author name, change statistics and file list by its full immutable SHA.")]
    public Task<string> Commit(string repositoryId, string commitId, CancellationToken cancellationToken) =>
        bridge.InvokeAsync(new("get_commit_details", repositoryId, CommitId: commitId), cancellationToken);

    // 读取单个文件在工作区或指定提交中的有界 Diff。
    [McpServerTool(Name = "get_diff", ReadOnly = true), Description("Read a bounded Diff for one changed file or one file in a specified commit. Paths are relative to the shared repository. Sensitive credential paths and linked working files are excluded.")]
    public Task<string> Diff(string repositoryId, string filePath, CancellationToken cancellationToken, string? commitId = null, bool staged = false) =>
        bridge.InvokeAsync(new("get_diff", repositoryId, filePath, commitId, Staged: staged), cancellationToken);

    // 对比本地与远端提交差异，可选先执行 Fetch 刷新远端跟踪引用。
    [McpServerTool(Name = "get_sync_analysis"), Description("Compare local and upstream commits. Set refreshRemote=true to Fetch first; this updates remote-tracking refs but never pulls or pushes. Otherwise results describe cached remote information.")]
    public Task<string> Sync(string repositoryId, CancellationToken cancellationToken, bool refreshRemote = false) =>
        bridge.InvokeAsync(new("get_sync_analysis", repositoryId, RefreshRemote: refreshRemote), cancellationToken);

    // 两阶段安全执行：create_operation_plan 仅生成不可变预览，apply_operation_plan 仅向界面发起审批请求。
    [McpServerTool(Name = "create_operation_plan"), Description("Create an immutable, expiring Git preview. Actions: sync, sync_merge, sync_rebase, sync_remote (replace local tracked files/history), sync_local (force-with-lease push), rebase, reset_soft, reset_mixed, reset_hard, revert. Sync actions Fetch first; other actions require target. Merge Revert requires mainline. This tool never applies the plan.")]
    public Task<string> Plan(string repositoryId, string action, CancellationToken cancellationToken, string? target = null, int mainline = 0) =>
        bridge.InvokeAsync(new("create_operation_plan", repositoryId, Action: action, Target: target, Mainline: mainline), cancellationToken);

    [McpServerTool(Name = "apply_operation_plan"), Description("Request local user approval for an existing plan. Returns awaiting_approval, NOT success. Actual execution requires the user to review and approve in the GitManager UI. Repeating the request never repeats a Git operation.")]
    public Task<string> Apply(string repositoryId, string planId, CancellationToken cancellationToken) =>
        bridge.InvokeAsync(new("apply_operation_plan", repositoryId, PlanId: planId), cancellationToken);

    // 查询操作计划当前的审批或执行状态。
    [McpServerTool(Name = "get_operation_status", ReadOnly = true), Description("Read a plan's execution/approval status. Failed, stale, cancelled or completed plans are never automatically retried.")]
    public Task<string> Operation(string repositoryId, string planId, CancellationToken cancellationToken) =>
        bridge.InvokeAsync(new("get_operation_status", repositoryId, PlanId: planId), cancellationToken);
}
