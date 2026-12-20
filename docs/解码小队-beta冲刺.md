# 解码小队-beta冲刺

> **项目名称**：GitManager（Windows 桌面端 Git 图形化客户端 + 内置 AI 助手 + MCP 服务 + 云端会话备份后端）  
> **团队名称**：解码小队（胡浩东、陈广智、石基业）  
> **GitHub 仓库**：[hhd233cored/GitManager](https://github.com/hhd233cored/GitManager)  
> **前期文档参考**：[开发计划.md](https://github.com/hhd233cored/GitManager/blob/master/docs/%E5%BC%80%E5%8F%91%E8%AE%A1%E5%88%92.md) ｜ [Alpha 冲刺总结博客](https://github.com/hhd233cored/GitManager/blob/master/docs/%E5%86%B2%E5%88%BA%E6%80%BB%E7%BB%93%E5%8D%9A%E5%AE%A2.md) ｜ [需求规格说明书.md](https://github.com/hhd233cored/GitManager/blob/master/docs/%E9%9C%80%E6%B1%82%E8%A7%84%E6%A0%BC%E8%AF%B4%E6%98%8E%E4%B9%A6.md)

---

## 一、Alpha 冲刺后遗留问题、探索思路与解决过程

Alpha 冲刺结束时，GitManager 已经打通了桌面端三栏工作台、高级 Git 操作（Stash / Rebase / Reset / Revert / 冲突解决 / 恢复点）、内置 AI 助手、项目源码阅读以及 ASP.NET Core 账号备份后端。但在答辩演示、跨环境测试和真实日常使用中，我们集中暴露出四类亟待在 Beta 冲刺攻克的问题。下面逐项记录每个问题的排查过程与解决方案。

### 问题 1：AI 助手与独立 MCP 模块边界未彻底收口，外部客户端调用与内容策略存在遗漏

- **问题现象**：  
  在 Alpha 冲刺总结中，我们提到 `AgentChecks` 的 19 项自动化检查有 1 项（独立 `GitManager.Mcp` stdio 端到端链路）未完全收口；此外，模型配置校验、项目文件读取分页与排除路径边界在某些极端输入（如非法 URL、特殊排除规则、敏感文件变体）下仍缺少完整兜底。
- **探索思路**：  
  坚持“桌面端内置助手与外部 MCP 共用一套权限与工具通道”的架构原则，不给 MCP 单独开后门。我们从三层切入排查：
  1. `GitManager.Mcp/Program.cs`：梳理 stdio 通信与启动参数处理逻辑，检查命令注册与工具透传边界；
  2. `GitManager.Services/ProjectReader.cs` 与 `RepositoryContentPolicy.cs`：核对默认忽略目录、敏感文件名（如 `.env`、`.pem`、`.ssh`）与用户自定义通配规则的优先级及规范化路径匹配；
  3. `GitManager.Agent/AssistantOptions.cs` 与 `AssistantSession.cs`：收紧端点协议校验（仅允许 HTTPS 或本机回环 HTTP，拒绝含凭证/查询参数的异常地址）与会话工具调用上下文。
- **解决过程与验证**：  
  在提交 `bd8371a（AI与MCP相关模块补全）` 中，陈广智补齐了 `AssistantOptions.cs`、`AssistantSession.cs`、`GitManager.Mcp/Program.cs`、`ProjectReader.cs` 与 `RepositoryContentPolicy.cs` 的边界逻辑，并补充了 `ProjectReadingChecks.cs` 校验。随后我们在 Beta 冲刺的自动化单元测试中，专门针对端点校验、密钥必填策略和敏感路径拦截编写了参数化用例，全部通过验证。

---

### 问题 2：底层 Git 执行器受宿主机 `GIT_EDITOR` 环境变量干扰，且核心解析/轨道布局存在边界缺陷

- **问题现象**：  
  1. 在部分开发机或自动化测试环境下，系统或终端预先配置了 `GIT_EDITOR`（例如某些脚本/容器环境会设置 `GIT_EDITOR=false` 或指向交互式编辑器）。当用户在 GitManager 中执行 `git rebase --continue`、`git merge --continue` 或 `git revert --continue` 时，尽管 `GitRunner` 已经传递了命令行参数 `-c core.editor=true`，但 Git 操作依然直接失败或阻塞。
  2. 复杂合并提交下的轨道连线着色与列复用、跨文件 CRLF/无文本 hunk（纯重命名或文件权限变更）的 Diff 解析，以及部分 Git 操作边界逻辑在 Alpha 后期代码评审中也发现了可优化空间。
- **探索思路**：  
  针对问题（1），我们查阅了 Git 官方优先级规则，发现 Git 解析编辑器的优先级为 **`GIT_EDITOR` 环境变量 > `core.editor` 配置 > `VISUAL` > `EDITOR`**。因此仅仅通过 `-c core.editor=true` 无法压制宿主机继承下来的 `GIT_EDITOR` 环境变量，交互式 rebase 场景下同样会受 `GIT_SEQUENCE_EDITOR` 影响。  
  针对问题（2），我们分别排查了 `DiffParser.cs`、`GraphLayout.cs` 与 `GitService.Operations.cs` 中处理边界数据的分支路径。
- **解决过程与验证**：  
  1. 在提交 `deac2fd（代码更新逻辑）` 中，石基业完善了 `DiffParser.cs`、`GraphLayout.cs` 和 `GitService.Operations.cs` 的边界处理。
  2. 在 `src/GitManager.Core/GitRunner.cs` 中为所有子进程显式注入环境变量：
     ```csharp
     start.Environment["GIT_EDITOR"] = "true";
     start.Environment["GIT_SEQUENCE_EDITOR"] = "true";
     ```
     从根源上阻断宿主机环境变量污染，保证非交互式续跑（Rebase / Merge / Revert Continue）在任何终端环境下稳定执行。
  3. 编写了端到端回归测试 `GitRunnerEnvironmentTests.ContinueOperation_SucceedsEvenWhenProcessEnvSetsFailingGitEditor`，在测试进程中人为设置 `GIT_EDITOR=false` 后触发真实冲突变基与继续操作，验证修改后 100% 通过。

---

### 问题 3：桌面端 UI 视觉风格割裂、顶栏按钮与展开菜单不统一，且聊天助手输入框存在排版 Bug

- **问题现象**：  
  Alpha 阶段重心放在功能闭环，导致桌面界面存在几处明显影响观感与体验的问题：
  1. **系统默认控件与自定义风格割裂**：弹窗中的原生 `ComboBox`、`CheckBox`、`Expander`、右键菜单和窗口标题栏仍是旧版 Windows 灰白默认样式，整体质感不够统一；
  2. **聊天助手多行文本框文本垂直居中错位**：`AssistantPane.xaml` 中的输入框 `AssistantInput` 继承了全局单行 `TextBox` 的 `VerticalContentAlignment="Center"`，导致多行输入时文字悬在文本框正中间，且缺少输入占位提示；
  3. **顶部栏深色风格需求与下拉菜单色差**：在团队走查与用户体验反馈后，我们决定把顶部菜单栏、仓库/分支/同步工具栏调整为沉稳的无边框深色风格（Obsidian Dark），但第一版改造后发现点击顶部按钮弹出的菜单仍是刺眼的纯白色，且深色菜单内的分隔线因 WPF 内置样式机制发白；
  4. **细节瑕疵**：多行错误横幅右侧的“关闭”按钮会被垂直拉长变形；自定义 `Window` 隐式样式未能自动应用到派生弹窗。
- **探索思路**：  
  确立 **“顶部深色无边框控制台 + 下方清爽 Studio Slate & Cobalt 浅色工作区”** 的高对比分层视觉方案：
  - 将全部公共控件模板收口到 `src/GitManager.App/Themes/Light.xaml`，建立统一的色板、圆角、阴影和交互状态；
  - 针对 WPF 几个典型机制逐个击破：
    - 对 `TextBox` 样式增加 `AcceptsReturn="True"` 触发器自动切换 `VerticalContentAlignment="Top"`，同时在自定义 `ControlTemplate` 中保持 `PART_ContentHost` 填满整个区域，避免点击输入框空白处无法聚焦；
    - 为 `Window` 定义显式 `AppWindowStyle` 并统一应用到 `MainWindow` 与所有二级弹窗；
    - 为深色菜单定义成套 `DarkContextMenu`、`DarkMenuItem` 和 `DarkSeparator`，并专门覆写 `{x:Static MenuItem.SeparatorStyleKey}`，解决 WPF 菜单内部自动忽略普通 `Separator` 隐式样式的坑。
- **解决过程与验证**：  
  - 全面重构了 `Themes/Light.xaml`、`MainWindow.xaml`、`AssistantPane.xaml`、`MarkdownView.cs`、`DiffView.cs`、`GraphCell.cs` 以及设置、冲突、恢复点、Stash、操作预览等全部二级窗口；
  - 将顶部标题栏（`#13171F`）与操作工具栏（`#181E27`）所有按钮调整为**无边框深色悬浮反馈样式**，点击展开的顶部菜单（文件/视图/仓库/分支/帮助、切换仓库、切换分支、同步策略菜单）全部统一切换为深色浮层（`#1B212C`）；
  - 重构 AI 聊天侧栏：区分用户浅蓝气泡与助手纯白描边气泡，统一圆角卡片式底部输入区并彻底修复多行文本框顶对齐显示问题；
  - 同步更新 `tests/GitManager.UiChecks/ChangesAndMenuChecks.cs` 断言并全量运行 `GitManager.UiChecks` 与实机截图核验，所有布局、对齐和配色检查一次通过。

---

### 问题 4：缺乏标准的 `dotnet test` 自动化单元测试体系，核心纯逻辑改动回归成本高

- **问题现象**：  
  Alpha 阶段虽然写有 `GitManager.Tests`、`GitManager.AgentChecks` 和 `GitManager.UiChecks` 三个控制台自检程序，但它们偏重端到端集成和界面验证，缺少面向核心算法与业务边界的标准单元测试框架（xUnit），无法通过 `dotnet test` 产出标准测试报告或对 `DiffParser`、`GraphLayout`、`RepositorySyncState`、`RepositoryContentPolicy`、`AssistantOptions` 等模块做细粒度、快速回归测试。
- **探索思路**：  
  引入标准 **xUnit + VSTest (`Microsoft.NET.Test.Sdk`)** 测试项目 `tests/GitManager.UnitTests` 并纳入解决方案 `GitManager.slnx`，按照“核心解析 → 拓扑布局 → 状态机 → 安全策略 → 配置契约 → 进程环境回归”六大关键模块拆分测试用例，同时保留原有集成测试与 UI 自动化检查，形成多层测试金字塔。
- **解决过程与验证**：  
  新增 `tests/GitManager.UnitTests` 项目，编写 6 个测试类共计 **47 个自动化单元测试用例**。执行 `dotnet test tests/GitManager.UnitTests` 全部 **47/47 通过**（详细设计与运行截图见第三节）。

---

## 二、项目特色功能介绍与展示

### 1. 三栏常驻工作台 + 多分支提交轨道图 + 共享并排 Diff

GitManager 采用高频开发导向的三栏常驻布局：**左侧**整合“变更文件筛选 + 勾选提交 + Stash/恢复点入口 + 仓库资源管理器”，**中间**常驻可搜索、可按当前/全部分支切换的**多分支彩色轨道提交图**（支持直接在提交节点内展开变更文件），**右侧**常驻提交详情元数据与**并排 Diff 视图**（支持新增/删除统计胶囊、行号与平滑滚动）。无需在多个标签页间反复跳转，一次即可完成看改动、查历史、比差异与提交。

![三栏常驻工作台与多分支轨道图](assets/beta/01-main-workspace.png)

---

### 2. 深色无边框顶栏与深色下拉交互体系

Beta 冲刺对桌面视觉进行了深度重构：顶部窗口栏与主操作工具栏（`Current repository`、`Current branch`、`Fetch/Pull/Push`、`Git 助手` 入口）采用沉稳的 **Obsidian 深色无边框设计**，与下方清爽的 **Studio Slate** 浅色代码阅读区形成清晰的视觉层级；点击顶栏任意入口展开的菜单与列表（包括仓库切换、分支管理、同步策略和菜单栏下拉项）均采用一致的深色浮层风格与柔和分隔线，视觉过渡连贯自然。

![深色无边框顶栏与深色分支菜单](assets/beta/02-dark-branch-menu.png)

---

### 3. 智能同步状态机与真实 Fetch 时间感知

顶栏同步按钮能够根据当前分支的远端绑定情况、领先/落后提交数、冲突状态及会话内是否已 Fetch，动态切换最安全的操作意图（如“未配置远端 / Publish branch / Fetch origin / Pull origin / Push origin / 解决冲突”），并在按钮上直接以数字徽标提示领先与落后数量（如 `1 ↓`），副标题实时读取 `.git/FETCH_HEAD`（兼容 Git worktree）展示真实的最近拉取时间（如 `Last fetched just now`）。

![智能同步状态与领先落后提示](assets/beta/03-sync-pull-toolbar.png)

---

### 4. 内置 Git 助手：项目读取、提交说明草稿与人工审批机制

右侧可随时展开/收起 **Git 助手** 侧栏，支持接入 OpenAI 兼容云端模型或本机 Ollama / LM Studio 模型：
- **透明读取轨迹**：模型回答问题或生成提交说明前，会通过统一工具通道按需读取仓库状态与文件，并在气泡中展示可折叠的读取记录（如“查看了工作区改动和差异”）；
- **防越权草稿卡片**：生成的提交说明不会私自提交，而是展示在独立的“提交说明草稿”卡片中，由用户审阅后一键“填入提交框”或点击“提交”；
- **全新排版体验**：区分用户浅蓝气泡与助手纯白卡片气泡，底部采用一体化圆角输入区，修复多行文本框顶对齐排版并支持“提问 / 写提交说明”一键切换。

![内置 Git 助手与提交说明草稿](assets/beta/04-ai-assistant-draft.png)

---

### 5. 流式 Markdown 渲染与带哈希校验的源码行引用

针对代码审查与项目问答场景，助手侧栏内置自研的 `MarkdownView` 渲染引擎，完整支持各级标题、引用块、多级无序列表、任务列表、表格、等宽代码块以及可点击的**源码行引用按钮**（如 `Program.cs:1-5`）。每条源码引用在工具读取时均附带内容 SHA-256 哈希校验，点击即可在应用内弹出只读源码预览并定位到具体行；若本地文件后续已被修改或切换分支，客户端会自动提示引用过期，防止过时行号误导开发者。

![流式 Markdown 渲染与源码引用](assets/beta/05-ai-markdown-reading.png)

---

### 6. 多模块聚合设置中心：本地密钥隔离 + 轻量云端备份 + MCP 统一闸门

在统一卡片式分组的设置窗口中，用户可以一站式管理三项核心能力：
1. **模型连接与密钥隔离**：支持切换预设/自定义 OpenAI 兼容端点，API Key 按服务地址隔离保存在本机 Windows 凭据管理器中，绝不上传云端；
2. **账号与云端会话备份**：登录自建 ASP.NET Core 后端账号后，可将本地 `chats.db` 对话历史加密备份至云端或跨设备恢复，同步偏好仅传模型名、流式开关与最大 Token 上限；
3. **统一内容安全策略**：在此开启/关闭“共享仓库内容”、“项目阅读”或配置排除路径后，**内置 AI 助手与外部 MCP 客户端同时生效**，并实时显示 MCP 服务运行状态。

![卡片式聚合设置中心](assets/beta/06-assistant-settings.png)

---

### 7. 高危操作防呆体系：预览确认、可视化冲突编辑与自动恢复点

面向 Rebase、Reset、Revert 以及远程分叉覆盖等容易误丢代码的高危操作，GitManager 建立了三道防线：
- **第一道防线（操作预览与显式确认）**：执行覆盖或改写历史操作前弹出预览对话框，明确列出具体步骤、影响说明与保护提示，高危操作需手动勾选确认复选框后方可执行；

![高危同步操作预览与显式确认](assets/beta/07-operation-preview.png)

- **第二道防线（可视化三栏冲突解决器）**：合并或变基发生冲突时，无需手动在代码里寻找 `<<<<<<<` 标记，可在可视化冲突窗口中对照查看「当前版本 (Ours)」「传入版本 (Theirs)」与「最终结果」，支持一键采用任意一侧或手工编辑保存并标记已解决；

![可视化三栏冲突编辑窗口](assets/beta/08-conflict-editor.png)

- **第三道防线（自动恢复点与一键回退）**：在执行 Reset、Rebase、强推覆盖等改写历史操作前，底层自动在 `refs/gitmanager/` 下创建不可见的提交快照；随时可打开“恢复点”窗口按分支和时间浏览快照，一键安全回退到操作前的提交状态。

![安全恢复点列表与回退机制](assets/beta/09-recovery-points.png)

---

## 三、关键模块自动化单元测试设计与运行结果

### 1. 测试架构与测试分层

在 Beta 冲刺中，我们补齐了基于 **xUnit (`2.9.3`) + Microsoft.NET.Test.Sdk (`17.14.1`)** 的标准自动化单元测试项目 `tests/GitManager.UnitTests`，并将其正式集成到解决方案 `GitManager.slnx` 中，与项目原有验证体系共同构成四层自动化保障：

| 测试项目 | 框架 / 类型 | 覆盖范围 | 当前状态 |
| --- | --- | --- | --- |
| `tests/GitManager.UnitTests` | **xUnit 标准单元测试** (`dotnet test`) | Diff 解析、提交图拓扑布局、同步状态机、内容安全策略与锁调度、AI 配置与备份契约、GitRunner 环境变量隔离回归 | **47 / 47 全部通过** |
| `tests/GitManager.Tests` | 底层 Git 集成测试 | 真实临时仓库下的提交、分支、Stash、Rebase/Reset/Revert、冲突恢复与恢复点 | **25 / 25 全部通过** |
| `tests/GitManager.AgentChecks` | AI 与 MCP 专项检查 | 工具调用循环、提交草稿约束、项目阅读、哈希校验与策略拦截 | **19 / 19 全部通过** |
| `tests/GitManager.UiChecks` | WPF 界面自动化检查 | 主界面三栏联动、深色顶栏与深色下拉菜单、设置页、AI 气泡、冲突与同步交互 | **全量通过** |

### 2. 关键模块单元测试用例清单（`tests/GitManager.UnitTests`）

| 测试类 | 对应核心模块 | 用例数 | 核心验证点 |
| --- | --- | :---: | --- |
| `DiffParserTests` | `GitManager.Core/DiffParser.cs` | 4 | 混合 hunk 新旧行号与增删计数准确性；不对等增删行在并排视图中的左右配对；CRLF 换行归一化与多文件 patch 边界保留；纯重命名/权限变更/二进制文件信息行解析 |
| `GraphLayoutTests` | `GitManager.Core/GraphLayout.cs` | 5 | 单线历史单轨道渲染与 HEAD 节点定位；Merge 提交保持第一父提交轨道与颜色不跳变；并行活跃分支右移避让及非重叠旧分支列复用；`rowLimit` 分页截断不破坏全图拓扑；`CancellationToken` 取消响应 |
| `RepositorySyncStateTests` | `GitManager.Core/Models.cs` | 9 | 无仓库/无远端状态判定；会话未 Fetch 前始终优先提供 Fetch 入口；Fetch 后按上游绑定、领先/落后数、冲突状态准确映射 Publish/Pull/Push/Resolve 动作与徽标；游离 HEAD 处理；`ChangedFile` 暂存/冲突/重命名显示路径计算 |
| `RepositoryContentPolicyTests` | `GitManager.Services/RepositoryContentPolicy.cs`<br>`RepositoryCoordinator.cs` | 12 | 内置忽略目录与敏感文件（`.git`、`node_modules`、`bin`、`.ssh`、`.env`、`.pem`）强制拦截；常规源码与文档放行；用户自定义目录/精确文件/通配规则匹配；仓库级互斥锁排他性与幂等释放验证 |
| `AssistantAndContractsTests` | `GitManager.Agent/AssistantOptions.cs`<br>`AssistantClientFactory.cs`<br>`GitManager.Contracts/*` | 16 | HTTPS 与本机回环端点放行；拒绝非本机 HTTP、含 userinfo/query/fragment 的非法地址；自定义端点与官方端点 API Key 校验规则；`SyncedPreferences.IsValidTokenLimit` 边界值（`255/256/2000/8000/8001`）；`BackupSummary.Scope` 拼接逻辑 |
| `GitRunnerEnvironmentTests` | `GitManager.Core/GitRunner.cs`<br>`GitService.Operations.cs` | 1 | **端到端环境回归**：在进程环境变量显式注入 `GIT_EDITOR=false` 时，构造真实冲突仓库并执行 Rebase 冲突解决与 `ContinueOperationAsync`，验证不受宿主机编辑器变量影响而成功完成变基 |

### 3. 核心单元测试代码示例

以内容安全策略参数化测试与 `GIT_EDITOR` 环境隔离回归测试为例：

```csharp
// 1. 内容安全策略拦截测试（tests/GitManager.UnitTests/RepositoryContentPolicyTests.cs）
[Theory]
[InlineData(".git/config")]
[InlineData("web/node_modules/pkg/index.js")]
[InlineData("src/bin/Debug/app.dll")]
[InlineData(".ssh/id_rsa")]
[InlineData("config/.env.production")]
[InlineData("certs/server.pem")]
public void Excludes_BlocksBuiltInDirectoriesAndSensitivePaths(string path)
{
    var policy = new RepositoryContentPolicy();
    Assert.True(policy.IsExcluded(path));
}

// 2. 宿主机 GIT_EDITOR 干扰回归测试（tests/GitManager.UnitTests/GitRunnerEnvironmentTests.cs）
[Fact]
public async Task ContinueOperation_SucceedsEvenWhenProcessEnvSetsFailingGitEditor()
{
    var previousGitEditor = Environment.GetEnvironmentVariable("GIT_EDITOR");
    try
    {
        Environment.SetEnvironmentVariable("GIT_EDITOR", "false");
        // 创建带文本冲突的分支并触发 Rebase -> 写入合并结果 -> 标记已解决 -> 执行 Continue
        var result = await service.ContinueOperationAsync(repoPath);
        Assert.Contains("继续执行", result);
        Assert.Equal("merged content", File.ReadAllText(filePath).Trim());
    }
    finally
    {
        Environment.SetEnvironmentVariable("GIT_EDITOR", previousGitEditor);
    }
}
```

### 4. 自动化单元测试运行结果展示

执行 `dotnet test tests/GitManager.UnitTests --no-build --logger "console;verbosity=normal"`，全部 **47 个测试用例一次性通过**（通过数 47、失败数 0、跳过数 0）：

![xUnit 自动化单元测试全部通过](assets/beta/10-unit-tests-pass.png)

---

## 四、团队协作记录与分工情况

### 1. Beta 冲刺关键 Git 提交与迭代轨迹

| 日期 | 提交 / 阶段 | 提交者 | 主要内容 |
| --- | --- | --- | --- |
| 2026-12-06 | `ffc1a39` / `05b5c16` / `32d1692` | 胡浩东 (`StrIn`) | 归档 Alpha 冲刺计划、总结博客并明确验收人员分工 |
| 2026-12-06 | `deac2fd` | 石基业 (`konglang123`) | 优化 `DiffParser`、`GraphLayout` 与 `GitService.Operations` 底层核心边界逻辑 |
| 2026-12-07 | `bd8371a` | 陈广智 (`Cogongrass`) | 补全 AI 助手与独立 MCP 模块（`AssistantOptions`、`AssistantSession`、`GitManager.Mcp`、`ProjectReader`、`RepositoryContentPolicy`、`ProjectReadingChecks`） |
| 2026-12-07 | `41fa9ab` | 陈广智 (`Cogongrass`) | 上传《解码小队-Alpha冲刺答辩》PPT 并复盘答辩反馈 |
| 2026-12-19 | Beta 阶段迭代 A | 胡浩东 / 全员 | 启动桌面 UI 视觉大改：引入 Studio Slate + Cobalt 设计规范，修复聊天框多行输入垂直居中错位，改造全部标准控件及弹窗模板 |
| 2026-12-19 | Beta 阶段迭代 B | 胡浩东 | 按团队走查意见将顶部菜单栏、仓库/分支/同步工具栏及所有顶栏下拉菜单升级为深色无边框风格，修复 `MenuItem.SeparatorStyleKey` 分隔线样式 |
| 2026-12-20 | Beta 阶段迭代 C | 石基业 / 陈广智 | 定位并修复 `GitRunner` 受宿主机 `GIT_EDITOR` 环境变量干扰的隐患；搭建 `tests/GitManager.UnitTests`（xUnit 47 个用例），全量跑通单元与 UI 检查 |
| 2026-12-20 | Beta 阶段收尾 | 全员 | 录制/截取最新特性界面与自动化测试运行结果，完善团队 Beta 冲刺博客与仓库文档 |

### 2. 团队站会与联调协作记录

| 日期 | 会议 / 联调主题 | 参与成员 | 讨论与推进内容 | 暴露的问题与解决决策 |
| --- | --- | --- | --- | --- |
| 12-07 | Alpha 复盘与 Beta 排期会 | 胡浩东、陈广智、石基业 | 汇总 Alpha 答辩与自测遗留清单，确定 Beta 四大目标：MCP/AI 收口、底层健壮性加固、桌面 UI 重构、补齐标准单元测试 | 决定先由陈广智与石基业收口底层与 AI/MCP 边界，再进入界面重构与测试建设 |
| 12-12 | 底层与智能体模块联调 | 陈广智、石基业 | 联调 `ProjectReader`、`RepositoryContentPolicy` 与 `GitService.Operations`，核对异常路径与权限拦截行为 | 确认策略模块独立于 UI，适合直接编写参数化 xUnit 单元测试覆盖 |
| 12-19 | UI 风格走查与交互打磨 | 胡浩东、陈广智、石基业 | 评审浅色工作区初版，测试聊天助手长文输入、Markdown 表格与代码块显示效果 | 发现聊天输入区文本居中错位、顶部按钮偏向深色且边框略显生硬、展开菜单发白；胡浩东当天完成深色无边框顶栏 + 深色下拉列表全套适配 |
| 12-20 | 自动化测试验收与回归 | 胡浩东、陈广智、石基业 | 接入 `GitManager.UnitTests` 并同步运行 `GitManager.Tests`、`GitManager.UiChecks` 回归 | 运行底层测试时复现 `GIT_EDITOR=false` 导致 Rebase Continue 失败的问题；石基业在 `GitRunner.cs` 根治并补充回归测试，全线 0 警告通过 |

### 3. Beta 冲刺成员分工与工作量比例

| 成员 | 负责方向 | Beta 冲刺核心交付 | 工作量比例 |
| --- | --- | --- | :---: |
| **胡浩东** | GUI 视觉重构与工具集成 | • 桌面端 Studio Slate + Cobalt 设计规范落地与全量标准控件/弹窗重绘<br>• 顶部无边框 Obsidian 深色栏及全套深色下拉菜单样式体系<br>• 修复聊天助手多行输入框文本对齐、重构聊天气泡与 Markdown 渲染样式<br>• 更新并维护 `GitManager.UiChecks` 界面自动化检查与特性截图采集 | **40%** |
| **陈广智** | 内置 AI 助手与 MCP 收口 | • 补全 `GitManager.Agent`、`GitManager.Mcp` 与 `ProjectReader` 边界逻辑（`bd8371a`）<br>• 完善内容安全策略与 `ProjectReadingChecks` 检查<br>• 参与设计 `RepositoryContentPolicyTests` 与 `AssistantAndContractsTests` 参数化单元测试<br>• 整理答辩材料与助手功能文档 | **30%** |
| **石基业** | 底层 Git 引擎与单元测试体系 | • 优化 `DiffParser`、`GraphLayout` 与 `GitService.Operations` 边界实现（`deac2fd`）<br>• 定位并根治 `GitRunner` 受宿主机 `GIT_EDITOR` 环境变量污染问题<br>• 搭建 `tests/GitManager.UnitTests`（xUnit）项目并编写核心解析、拓扑、状态机及环境回归用例（47 项全通）<br>• 维护全解决方案零警告构建与集成测试验收 | **30%** |

---

## 五、团队成员 Beta 冲刺体会与收获

### 胡浩东（负责 GUI 视觉重构与工具集成）

在 Alpha 冲刺把核心功能拼装完成后，本次 Beta 冲刺让我真正体会到了“功能能跑通”和“产品用起来顺手、耐看”之间的巨大差距。这轮我们对整个 WPF 界面做了一次系统性的视觉升级，从统一圆角控件模板、修复聊天助手多行输入框文字垂直居中错位的细节，到把顶部工具栏和所有展开菜单一步步打磨成无边框深色风格，踩了不少 WPF 框架层面的深坑——比如隐式 `Window` 样式不会自动继承到派生弹窗、`TextBox` 模板里改变 `PART_ContentHost` 对齐方式会导致点击空白无法聚焦，以及深色菜单里分隔线必须覆写 `MenuItem.SeparatorStyleKey` 才能生效。好在有 `UiChecks` 自动化界面检查兜底，每次改完样式都能自动验证主界面、菜单和二级弹窗有没有错位。通过这次冲刺，我不仅更熟练地掌握了 WPF 主题与资源体系设计，也深刻理解了良好的视觉层级和交互一致性对提升开发者工具体验的重要价值。

### 陈广智（负责内置 AI 助手与 MCP 模块）

Beta 冲刺对我来说是一次从“把功能做出来”走向“把边界守严实”的沉淀过程。Alpha 结束时，AI 助手和独立 MCP 服务虽然核心链路已经打通，但在安全校验、路径排除和异常配置处理上依然有不少容易被忽略的边缘场景。这次冲刺里，我重点对 `AssistantOptions`、`AssistantSession`、`ProjectReader`、`RepositoryContentPolicy` 以及 `GitManager.Mcp` 进行了逐项梳理和补全，并与队友一起把安全规则沉淀成了一条条可重复执行的 xUnit 参数化单元测试。当看到 `.env`、`.pem`、`.ssh` 等敏感路径和非法远程端点在毫秒级测试里被精准拦截时，心里踏实了很多。此外，在和前端配合优化聊天助手的 Markdown 渲染、读取轨迹展示和提交草稿交互的过程中，我也体会到 AI 产品不仅要拼底层能力，更要通过透明、克制、可控的界面交互让用户真正敢放心使用。

### 石基业（负责底层 Git 核心引擎、后端与自动化测试）

这次 Beta 冲刺给我印象最深的两件事，一个是排查出了 `GIT_EDITOR` 环境变量覆盖 `-c core.editor=true` 的隐藏 Bug，另一个是从零搭建起了标准的 xUnit 自动化单元测试项目。原本我们以为给 `git` 命令加上 `-c core.editor=true` 就万无一失，结果在自动化测试环境下直接暴露出宿主机环境变量优先级更高的坑，这让我真切感受到跨环境集成测试与防御性编程的必要性。而在为 `DiffParser`、`GraphLayout`、`RepositorySyncState`、`RepositoryContentPolicy` 等核心模块补齐 47 个自动化单元测试之后，团队的工程节奏明显变得更从容：任何一次底层代码调整，只需要一条 `dotnet test` 命令，几秒钟就能确认核心解析、多分支轨道算法和同步状态机有没有回归。这轮冲刺让我把软件工程课上强调的“自动化测试驱动质量保障”真正落到了实处，收获非常扎实。

---

## 六、团队项目 GitHub 仓库与文档归档

- **团队 GitHub 仓库链接**：[https://github.com/hhd233cored/GitManager](https://github.com/hhd233cored/GitManager)
- **已归档与持续维护的项目文档**：
  - 开发计划：[docs/开发计划.md](https://github.com/hhd233cored/GitManager/blob/master/docs/%E5%BC%80%E5%8F%91%E8%AE%A1%E5%88%92.md)
  - 需求规格说明书：[docs/需求规格说明书.md](https://github.com/hhd233cored/GitManager/blob/master/docs/%E9%9C%80%E6%B1%82%E8%A7%84%E6%A0%BC%E8%AF%B4%E6%98%8E%E4%B9%A6.md)
  - 系统设计说明书：[docs/pdf/解码小队_系统设计说明书.pdf](https://github.com/hhd233cored/GitManager/blob/master/docs/pdf/%E8%A7%A3%E7%A0%81%E5%B0%8F%E9%98%9F_%E7%B3%BB%E7%BB%9F%E8%AE%BE%E8%AE%A1%E8%AF%B4%E6%98%8E%E4%B9%A6.pdf)
  - 数据库设计说明书：[docs/pdf/解码小队_数据库设计说明书.pdf](https://github.com/hhd233cored/GitManager/blob/master/docs/pdf/%E8%A7%A3%E7%A0%81%E5%B0%8F%E9%98%9F_%E6%95%B0%E6%8D%AE%E5%BA%93%E8%AE%BE%E8%AE%A1%E8%AF%B4%E6%98%8E%E4%B9%A6.pdf)
  - AI 助手设计说明：[docs/assistant.md](https://github.com/hhd233cored/GitManager/blob/master/docs/assistant.md)
  - Alpha 冲刺总结博客：[docs/冲刺总结博客.md](https://github.com/hhd233cored/GitManager/blob/master/docs/%E5%86%B2%E5%88%BA%E6%80%BB%E7%BB%93%E5%8D%9A%E5%AE%A2.md)
  - Beta 冲刺总结博客：`docs/解码小队-beta冲刺.md`（本文及 `docs/assets/beta/` 配套截图）

### 本地构建与自动化测试命令

```powershell
# 1. 构建整个解决方案（严格模式：零警告）
dotnet build GitManager.slnx

# 2. 运行 xUnit 自动化单元测试（47 项核心用例）
dotnet test tests/GitManager.UnitTests --no-build --logger "console;verbosity=normal"

# 3. 运行底层 Git 集成测试、AI/MCP 检查与 WPF 界面自动化检查
dotnet run --no-build --project tests/GitManager.Tests
dotnet run --no-build --project tests/GitManager.AgentChecks
dotnet run --no-build --project tests/GitManager.UiChecks

# 4. 启动 GitManager 桌面客户端
dotnet run --project src/GitManager.App
```
