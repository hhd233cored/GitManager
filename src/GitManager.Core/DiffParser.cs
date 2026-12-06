using System.Text.RegularExpressions;

namespace GitManager.Core;

public enum DiffKind { Context, Addition, Deletion, Hunk, Information }
public sealed record DiffLine(DiffKind Kind, int? OldNumber, int? NewNumber, string Text);
public sealed record DiffPair(DiffLine? Left, DiffLine? Right, bool IsHeader = false);
public sealed record DiffDocument(string Patch, IReadOnlyList<DiffLine> Lines, IReadOnlyList<DiffPair> Pairs,
    int Additions, int Deletions);

public static partial class DiffParser
{
    [GeneratedRegex(@"^@@ -(\d+)(?:,\d+)? \+(\d+)(?:,\d+)? @@")]
    private static partial Regex HunkPattern();

    public static DiffDocument Parse(string patch)
    {
        var lines = new List<DiffLine>();
        var oldNumber = 0;
        var newNumber = 0;
        var inHunk = false;
        var added = 0;
        var removed = 0;
        //         // 解析时统一 CRLF 和 LF，返回的文档仍保留原始补丁文本。
        foreach (var raw in patch.Replace("\r\n", "\n").Split('\n'))
        {
            var match = HunkPattern().Match(raw);
            if (match.Success)
            {
                // 每个差异块的头部给出旧文件和新文件各自的起始行号。
                oldNumber = int.Parse(match.Groups[1].Value);
                newNumber = int.Parse(match.Groups[2].Value);
                inHunk = true;
                lines.Add(new DiffLine(DiffKind.Hunk, null, null, raw));
            }
            //             // 遇到下一份文件的头部就离开差异块，避免把 --- 和 +++ 文件头算进增删行。
            else if (raw.StartsWith("diff --git ", StringComparison.Ordinal)) inHunk = false;
            else if (inHunk && raw.Length > 0)
            {
                // 新增行只推进新文件行号，删除行只推进旧文件行号，上下文行同时推进两边。
                switch (raw[0])
                {
                    case '+': lines.Add(new DiffLine(DiffKind.Addition, null, newNumber++, raw[1..])); added++; break;
                    case '-': lines.Add(new DiffLine(DiffKind.Deletion, oldNumber++, null, raw[1..])); removed++; break;
                    case ' ': lines.Add(new DiffLine(DiffKind.Context, oldNumber++, newNumber++, raw[1..])); break;
                    //                     // “文件末尾没有换行”一类提示没有对应行号，也不推进计数。
                    default: lines.Add(new DiffLine(DiffKind.Information, null, null, raw)); break;
                }
            }
            //             // 二进制、重命名及权限提示可以直接显示在界面上，即使文件没有文本差异块。
            else if (raw.StartsWith("Binary files ", StringComparison.Ordinal) || raw.StartsWith("Submodule ", StringComparison.Ordinal)
                || raw.StartsWith("rename ", StringComparison.Ordinal) || raw.StartsWith("old mode ", StringComparison.Ordinal)
                || raw.StartsWith("new mode ", StringComparison.Ordinal) || raw.StartsWith("similarity index ", StringComparison.Ordinal))
                lines.Add(new DiffLine(DiffKind.Information, null, null, raw));
        }
        //         // 逐行结果保留补丁顺序，再用这些行构建左右并排的显示数据。
        var pairs = new List<DiffPair>();
        for (var i = 0; i < lines.Count;)
        {
            var line = lines[i];
            if (line.Kind is DiffKind.Addition or DiffKind.Deletion)
            {
                // 收集一段连续改动，左侧显示删除行，右侧显示新增行，较短的一侧留空。
                var deletions = new List<DiffLine>();
                var additions = new List<DiffLine>();
                while (i < lines.Count && lines[i].Kind is DiffKind.Addition or DiffKind.Deletion)
                {
                    if (lines[i].Kind == DiffKind.Deletion) deletions.Add(lines[i]); else additions.Add(lines[i]);
                    i++;
                }
                for (var j = 0; j < Math.Max(deletions.Count, additions.Count); j++)
                    pairs.Add(new DiffPair(j < deletions.Count ? deletions[j] : null, j < additions.Count ? additions[j] : null));
            }
            else
            {
                //                 // 上下文行显示在两侧，差异块标题和提示行交给界面按标题样式显示。
                pairs.Add(new DiffPair(line, line, line.Kind is DiffKind.Hunk or DiffKind.Information));
                i++;
            }
        }
        return new DiffDocument(patch, lines, pairs, added, removed);
    }
}
