using GitManager.Core;

namespace GitManager.UnitTests;

public sealed class RepositorySyncStateTests
{
    [Fact]
    public void From_DisabledFetchWhenRepositoryMissingOrWithoutRemote()
    {
        var noRepo = RepositorySyncState.From(null);
        Assert.Equal(SyncAction.Fetch, noRepo.Action);
        Assert.False(noRepo.IsEnabled);

        var localOnly = RepositorySyncState.From(new RepositoryInfo(@"C:\repo", "main", null, 0, 0, true, false));
        Assert.Equal(SyncAction.Fetch, localOnly.Action);
        Assert.False(localOnly.IsEnabled);
    }

    [Fact]
    public void From_OffersFetchFirstWhenUpstreamNotYetFetchedInSession()
    {
        var repo = new RepositoryInfo(@"C:\repo", "main", "origin/main", Ahead: 2, Behind: 0, HasHead: true, HasRemote: true, RemoteName: "origin");

        var beforeFetch = RepositorySyncState.From(repo, hasFetchedRemote: false);
        Assert.Equal(SyncAction.Fetch, beforeFetch.Action);
        Assert.Equal("Fetch origin", beforeFetch.Label);
        Assert.Equal("", beforeFetch.Badge);

        var afterFetch = RepositorySyncState.From(repo, hasFetchedRemote: true);
        Assert.Equal(SyncAction.Push, afterFetch.Action);
        Assert.Equal("Push origin", afterFetch.Label);
        Assert.Equal("2 ↑", afterFetch.Badge);
    }

    [Theory]
    [InlineData(null, 0, 0, SyncAction.Publish, "Publish branch", "")]
    [InlineData("origin/main", 0, 3, SyncAction.Pull, "Pull origin", "3 ↓")]
    [InlineData("origin/main", 4, 0, SyncAction.Push, "Push origin", "4 ↑")]
    [InlineData("origin/main", 2, 5, SyncAction.Resolve, "解决分叉", "5 ↓  2 ↑")]
    [InlineData("origin/main", 0, 0, SyncAction.Fetch, "Fetch origin", "")]
    public void From_ResolvesExpectedSyncActionAfterFetch(string? upstream, int ahead, int behind,
        SyncAction expectedAction, string expectedLabel, string expectedBadge)
    {
        var repo = new RepositoryInfo(@"C:\repo", "main", upstream, ahead, behind, HasHead: true, HasRemote: true, RemoteName: "origin");

        var state = RepositorySyncState.From(repo, hasFetchedRemote: true);

        Assert.Equal(expectedAction, state.Action);
        Assert.Equal(expectedLabel, state.Label);
        Assert.Equal(expectedBadge, state.Badge);
        Assert.True(state.IsEnabled);
    }

    [Fact]
    public void From_DetachedHeadDoesNotOfferPublish()
    {
        var detached = new RepositoryInfo(@"C:\repo", "HEAD", null, 0, 0, HasHead: true, HasRemote: true, RemoteName: "origin", IsDetached: true);

        var state = RepositorySyncState.From(detached, hasFetchedRemote: true);

        Assert.Equal(SyncAction.Fetch, state.Action);
        Assert.True(state.IsEnabled);
    }

    [Fact]
    public void ChangedFile_ComputesStageStateConflictAndDisplayPath()
    {
        var untracked = new ChangedFile("new.txt", null, '?', '?');
        Assert.True(untracked.IsUntracked);
        Assert.Equal('A', untracked.Status);
        Assert.Equal("新增", untracked.StatusLabel);
        Assert.Equal(false, untracked.StageState);

        var mixed = new ChangedFile("README.md", null, 'M', 'M');
        Assert.True(mixed.HasStagedChanges);
        Assert.True(mixed.HasUnstagedChanges);
        Assert.Null(mixed.StageState);

        var renamed = new ChangedFile("src/New.cs", "src/Old.cs", 'R', ' ');
        Assert.Equal("src/Old.cs → src/New.cs", renamed.DisplayPath);
        Assert.Equal(true, renamed.StageState);

        var conflict = new ChangedFile("a.txt", null, 'U', 'U');
        Assert.True(conflict.IsConflicted);
        Assert.Equal('U', conflict.Status);
        Assert.Equal("冲突", conflict.StatusLabel);
    }
}
