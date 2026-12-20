using GitManager.Agent;
using GitManager.Contracts;

namespace GitManager.UnitTests;

public sealed class AssistantAndContractsTests
{
    [Theory]
    [InlineData("https://api.openai.com/v1")]
    [InlineData("http://localhost:11434/v1")]
    [InlineData("http://127.0.0.1:1234/v1")]
    public void Endpoint_AcceptsHttpsRemoteAndHttpLoopback(string baseUrl)
    {
        var options = new AssistantOptions(BaseUrl: baseUrl, Model: "gpt-4o-mini");

        var uri = options.Endpoint;

        Assert.True(uri.AbsoluteUri.EndsWith('/'));
        options.Validate();
    }

    [Theory]
    [InlineData("http://api.example.com/v1")]
    [InlineData("https://user:pass@api.example.com/v1")]
    [InlineData("https://api.example.com/v1?token=123")]
    [InlineData("https://api.example.com/v1#section")]
    [InlineData("not-a-url")]
    public void Endpoint_RejectsInsecureRemoteOrUnsafeUriParts(string baseUrl)
    {
        var options = new AssistantOptions(BaseUrl: baseUrl, Model: "test-model");

        Assert.Throws<ArgumentException>(() => _ = options.Endpoint);
    }

    [Fact]
    public void Validate_RejectsMissingModelOrOversizedExcludedPaths()
    {
        Assert.Throws<ArgumentException>(() => new AssistantOptions(Model: "   ").Validate());
        Assert.Throws<ArgumentException>(() => new AssistantOptions(Model: new string('m', 201)).Validate());
        Assert.Throws<ArgumentException>(() => new AssistantOptions(Model: "ok", ExcludedPaths: new string('a', 8001)).ValidateContentAccess());
    }

    [Fact]
    public void ClientFactory_RequiresKeyForRemoteHttpsButAllowsEmptyKeyForLoopback()
    {
        var remote = new AssistantOptions(BaseUrl: "https://api.example.com/v1", Model: "test-model");
        Assert.Throws<ArgumentException>(() => AssistantClientFactory.Create(remote, null));

        var local = new AssistantOptions(BaseUrl: "http://127.0.0.1:11434/v1", Model: "llama3");
        using var client = AssistantClientFactory.Create(local, null);
        Assert.NotNull(client);
    }

    [Theory]
    [InlineData(255, false)]
    [InlineData(256, true)]
    [InlineData(2000, true)]
    [InlineData(8000, true)]
    [InlineData(8001, false)]
    public void SyncedPreferences_ValidatesTokenBoundaries(int limit, bool expected)
    {
        Assert.Equal(expected, SyncedPreferences.IsValidTokenLimit(limit));
    }

    [Fact]
    public void BackupSummary_FormatsScopeWithAndWithoutBranch()
    {
        var withBranch = new BackupSummary("id1", "会话标题", "GitManager", "main", DateTimeOffset.UtcNow);
        var withoutBranch = new BackupSummary("id2", "会话标题", "GitManager", "", DateTimeOffset.UtcNow);

        Assert.Equal("GitManager · main", withBranch.Scope);
        Assert.Equal("GitManager", withoutBranch.Scope);
    }
}
