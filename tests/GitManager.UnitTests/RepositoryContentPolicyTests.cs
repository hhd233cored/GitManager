using GitManager.Services;

namespace GitManager.UnitTests;

public sealed class RepositoryContentPolicyTests
{
    [Theory]
    [InlineData(".git/config")]
    [InlineData("src\\bin\\Debug\\app.dll")]
    [InlineData("web/node_modules/pkg/index.js")]
    [InlineData(".ssh/id_rsa")]
    [InlineData("api/.env")]
    [InlineData("config/.env.production")]
    [InlineData("certs/server.pem")]
    public void Excludes_BlocksBuiltInDirectoriesAndSensitivePaths(string path)
    {
        var policy = new RepositoryContentPolicy();

        Assert.True(policy.Excludes(path));
    }

    [Theory]
    [InlineData("src/GitManager.Core/DiffParser.cs")]
    [InlineData("README.md")]
    [InlineData("docs/assistant.md")]
    public void Excludes_AllowsOrdinaryProjectFiles(string path)
    {
        var policy = new RepositoryContentPolicy();

        Assert.False(policy.Excludes(path));
    }

    [Fact]
    public void Excludes_EnforcesCustomDirectoryPrefixExactFileAndWildcards()
    {
        var policy = new RepositoryContentPolicy(ExcludedPaths: "private\r\n*.local.json\nsecrets/token.txt\n");

        Assert.True(policy.Excludes("private/notes.md"));
        Assert.True(policy.Excludes("PRIVATE\\nested\\a.txt"));
        Assert.True(policy.Excludes("config/appsettings.local.json"));
        Assert.True(policy.Excludes("secrets/token.txt"));
        Assert.False(policy.Excludes("secrets/readme.md"));
        Assert.False(policy.Excludes("src/private_helper.cs"));
    }

    [Fact]
    public async Task RepositoryCoordinator_SerializesExclusiveLeasesAndSupportsNonBlockingEntry()
    {
        var coordinator = new RepositoryCoordinator();

        var first = await coordinator.EnterAsync(wait: true);
        Assert.NotNull(first);

        var skipped = await coordinator.EnterAsync(wait: false);
        Assert.Null(skipped);

        using var cts = new CancellationTokenSource();
        var waiting = coordinator.EnterAsync(wait: true, cts.Token);
        Assert.False(waiting.IsCompleted);

        first!.Dispose();
        first.Dispose(); // Idempotent double-dispose must not over-release the semaphore.

        using var second = await waiting;
        Assert.NotNull(second);
        Assert.Null(await coordinator.EnterAsync(wait: false));
    }
}
