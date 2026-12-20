using GitManager.Core;

namespace GitManager.UnitTests;

public sealed class GitRunnerEnvironmentTests
{
    [Fact]
    public async Task ContinueOperation_SucceedsEvenWhenProcessEnvSetsFailingGitEditor()
    {
        var previousEditor = Environment.GetEnvironmentVariable("GIT_EDITOR");
        var root = Path.Combine(Path.GetTempPath(), "GitManager.UnitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Environment.SetEnvironmentVariable("GIT_EDITOR", "false");
            var runner = new GitRunner();
            var git = new GitService();

            await runner.RunAsync(root, ["init", "-b", "main"]);
            await runner.RunAsync(root, ["config", "user.name", "Unit Test"]);
            await runner.RunAsync(root, ["config", "user.email", "unit@example.test"]);
            await runner.RunAsync(root, ["config", "core.autocrlf", "false"]);
            await runner.RunAsync(root, ["config", "commit.gpgSign", "false"]);
            await runner.RunAsync(root, ["config", "core.hooksPath", ".git/no-hooks"]);

            await File.WriteAllTextAsync(Path.Combine(root, "conflict.txt"), "base\n");
            await git.StageAsync(root);
            await git.CommitAsync(root, "init", "");
            var baseSha = await git.ResolveCommitAsync(root, "HEAD");

            await File.WriteAllTextAsync(Path.Combine(root, "conflict.txt"), "main\n");
            await git.StageAsync(root);
            await git.CommitAsync(root, "main change", "");

            await runner.RunAsync(root, ["switch", "-c", "feature", baseSha]);
            await File.WriteAllTextAsync(Path.Combine(root, "conflict.txt"), "feature\n");
            await git.StageAsync(root);
            await git.CommitAsync(root, "feature change", "");

            var plan = await git.PreviewHistoryOperationAsync(root, "main", "rebase test");
            await Assert.ThrowsAsync<GitException>(() => git.RebaseAsync(root, plan));
            var active = await git.GetOperationAsync(root);
            Assert.Equal(RepositoryOperationKind.Rebase, active.Kind);
            Assert.True(active.HasConflicts);

            await git.ResolveConflictAsync(root, "conflict.txt", ConflictResolution.Edited, "resolved\n");
            await git.ContinueOperationAsync(root);

            var after = await git.GetOperationAsync(root);
            Assert.Equal(RepositoryOperationKind.None, after.Kind);
            Assert.Equal("resolved\n", await File.ReadAllTextAsync(Path.Combine(root, "conflict.txt")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_EDITOR", previousEditor);
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }
}
