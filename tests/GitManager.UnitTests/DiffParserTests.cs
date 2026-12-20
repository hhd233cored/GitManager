using GitManager.Core;

namespace GitManager.UnitTests;

public sealed class DiffParserTests
{
    [Fact]
    public void Parse_TracksLineNumbersAndCountsForMixedHunk()
    {
        const string patch =
            "diff --git a/App.cs b/App.cs\n" +
            "--- a/App.cs\n" +
            "+++ b/App.cs\n" +
            "@@ -10,4 +10,5 @@\n" +
            " context before\n" +
            "-old line\n" +
            "+new line 1\n" +
            "+new line 2\n" +
            " context after\n";

        var document = DiffParser.Parse(patch);

        Assert.Equal(patch, document.Patch);
        Assert.Equal(2, document.Additions);
        Assert.Equal(1, document.Deletions);
        Assert.Equal(6, document.Lines.Count);
        Assert.Equal(DiffKind.Hunk, document.Lines[0].Kind);
        Assert.Equal((10, 10), (document.Lines[1].OldNumber, document.Lines[1].NewNumber));
        Assert.Equal((11, (int?)null), (document.Lines[2].OldNumber, document.Lines[2].NewNumber));
        Assert.Equal(((int?)null, 11), (document.Lines[3].OldNumber, document.Lines[3].NewNumber));
        Assert.Equal(((int?)null, 12), (document.Lines[4].OldNumber, document.Lines[4].NewNumber));
        Assert.Equal((12, 13), (document.Lines[5].OldNumber, document.Lines[5].NewNumber));
    }

    [Fact]
    public void Parse_PairsUnequalDeletionsAndAdditionsSideBySide()
    {
        const string patch =
            "@@ -1,3 +1,2 @@\n" +
            "-removed 1\n" +
            "-removed 2\n" +
            "+added 1\n" +
            " unchanged\n";

        var document = DiffParser.Parse(patch);

        Assert.Equal(4, document.Pairs.Count);
        Assert.True(document.Pairs[0].IsHeader);
        Assert.Equal("removed 1", document.Pairs[1].Left?.Text);
        Assert.Equal("added 1", document.Pairs[1].Right?.Text);
        Assert.Equal("removed 2", document.Pairs[2].Left?.Text);
        Assert.Null(document.Pairs[2].Right);
        Assert.Equal("unchanged", document.Pairs[3].Left?.Text);
        Assert.Equal("unchanged", document.Pairs[3].Right?.Text);
    }

    [Fact]
    public void Parse_NormalizesCrlfWhilePreservingOriginalPatchAndMultiFileBoundaries()
    {
        const string patch =
            "diff --git a/a.txt b/a.txt\r\n" +
            "--- a/a.txt\r\n" +
            "+++ b/a.txt\r\n" +
            "@@ -1 +1 @@\r\n" +
            "-alpha\r\n" +
            "+beta\r\n" +
            "\\ No newline at end of file\r\n" +
            "diff --git a/b.bin b/b.bin\r\n" +
            "--- a/b.bin\r\n" +
            "+++ b/b.bin\r\n" +
            "Binary files a/b.bin and b/b.bin differ\r\n";

        var document = DiffParser.Parse(patch);

        Assert.Equal(patch, document.Patch);
        Assert.Equal(1, document.Additions);
        Assert.Equal(1, document.Deletions);
        Assert.Contains(document.Lines, line => line.Kind == DiffKind.Information && line.Text.StartsWith("\\ No newline", StringComparison.Ordinal));
        Assert.Contains(document.Lines, line => line.Kind == DiffKind.Information && line.Text.StartsWith("Binary files ", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_CapturesRenameAndModeInformationWithoutTextHunk()
    {
        const string patch =
            "diff --git a/old.cs b/new.cs\n" +
            "similarity index 100%\n" +
            "rename from old.cs\n" +
            "rename to new.cs\n" +
            "old mode 100644\n" +
            "new mode 100755\n";

        var document = DiffParser.Parse(patch);

        Assert.Equal(0, document.Additions);
        Assert.Equal(0, document.Deletions);
        Assert.Equal(5, document.Lines.Count);
        Assert.All(document.Lines, line => Assert.Equal(DiffKind.Information, line.Kind));
        Assert.All(document.Pairs, pair => Assert.True(pair.IsHeader));
    }
}
