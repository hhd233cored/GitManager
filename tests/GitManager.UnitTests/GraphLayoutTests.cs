using GitManager.Core;

namespace GitManager.UnitTests;

public sealed class GraphLayoutTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 1, 10, 0, 0, TimeSpan.FromHours(8));

    private static CommitInfo Commit(string id, string[] parents, int minuteOffset, string decorations = "") =>
        new(id, parents, "Tester", "tester@example.test", BaseTime.AddMinutes(minuteOffset), "msg " + id, "", decorations);

    [Fact]
    public void Build_LinearHistoryUsesSingleLaneAndDetectsHead()
    {
        var commits = new[]
        {
            Commit("c3", ["c2"], 3, "HEAD -> main, origin/main"),
            Commit("c2", ["c1"], 2),
            Commit("c1", [], 1)
        };

        var layout = GraphLayout.Build(commits);

        Assert.Equal(1, layout.LaneCount);
        Assert.Equal(3, layout.Rows.Count);
        Assert.True(layout.Rows[0].IsHead);
        Assert.False(layout.Rows[1].IsHead);
        Assert.All(layout.Rows, row =>
        {
            Assert.Equal(0, row.NodeLane);
            Assert.Equal(0, row.Color);
        });
    }

    [Fact]
    public void Build_MergePreservesFirstParentColorAndSeparatesSideBranch()
    {
        // main: c4 (merge c3 + f1) -> c3 -> c1; side: f1 -> c1
        var commits = new[]
        {
            Commit("c4", ["c3", "f1"], 4, "HEAD -> main"),
            Commit("f1", ["c1"], 3),
            Commit("c3", ["c1"], 2),
            Commit("c1", [], 1)
        };

        var layout = GraphLayout.Build(commits);

        Assert.True(layout.LaneCount >= 2);
        var mergeRow = layout.Rows[0];
        var sideRow = layout.Rows[1];
        var mainParentRow = layout.Rows[2];
        var baseRow = layout.Rows[3];

        Assert.Equal(0, mergeRow.NodeLane);
        Assert.Equal(mergeRow.Color, mainParentRow.Color);
        Assert.Equal(mergeRow.Color, baseRow.Color);
        Assert.NotEqual(mergeRow.Color, sideRow.Color);
        Assert.True(sideRow.NodeLane > 0);
    }

    [Fact]
    public void Build_NewerOverlappingBranchOccupiesRightLaneWhileNonOverlappingReusesColumn()
    {
        // Two overlapping side branches (older + newer) plus an earlier non-overlapping branch.
        var commits = new[]
        {
            Commit("m5", ["m4", "new1"], 10, "HEAD -> main"),
            Commit("new1", ["m2"], 9),
            Commit("m4", ["m3", "old1"], 8),
            Commit("old1", ["m2"], 7),
            Commit("m3", ["m2"], 6),
            Commit("m2", ["m1", "early1"], 5),
            Commit("early1", ["m0"], 4),
            Commit("m1", ["m0"], 3),
            Commit("m0", [], 1)
        };

        var layout = GraphLayout.Build(commits);
        var newerSide = layout.Rows[1];
        var olderSide = layout.Rows[3];
        var earlySide = layout.Rows[6];

        Assert.True(newerSide.NodeLane > olderSide.NodeLane, "Newer overlapping side branch should stay to the right of older side branch.");
        Assert.Equal(1, earlySide.NodeLane);
    }

    [Fact]
    public void Build_RowLimitSlicesOutputWithoutChangingTopology()
    {
        var commits = new[]
        {
            Commit("c4", ["c3", "f1"], 4, "HEAD"),
            Commit("f1", ["c1"], 3),
            Commit("c3", ["c1"], 2),
            Commit("c1", [], 1)
        };

        var full = GraphLayout.Build(commits);
        var paged = GraphLayout.Build(commits, rowLimit: 2);

        Assert.Equal(2, paged.Rows.Count);
        Assert.Equal(full.Rows[0].NodeLane, paged.Rows[0].NodeLane);
        Assert.Equal(full.Rows[1].NodeLane, paged.Rows[1].NodeLane);
        Assert.Equal(full.Rows[1].Color, paged.Rows[1].Color);
    }

    [Fact]
    public void Build_HonorsCancellationToken()
    {
        var commits = new[] { Commit("c1", [], 1) };
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => GraphLayout.Build(commits, ct: cts.Token));
    }
}
