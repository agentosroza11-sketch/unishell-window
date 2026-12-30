using UniShell.Core.Terminal;
using Xunit;

namespace UniShell.Tests;

public sealed class VtParserAndBufferTests
{
    [Fact]
    public void Feed_KhmerWithTrueColorSgr_PreservesClustersAndColors()
    {
        var buffer = new TerminalBuffer(columns: 80, rows: 10);
        var parser = new VtParser(buffer);

        parser.Feed("\x1b[38;2;235;189;88mសួស្តីកម្ពុជា\x1b[0m");

        Assert.Equal("សួស្តីកម្ពុជា", buffer.GetLineText(0));

        var snapshot = buffer.CreateSnapshot();
        var firstRun = snapshot.RowRuns[0][0];
        Assert.True(firstRun.ContainsComplexScript);
        Assert.Equal(TerminalColor.FromRgb(235, 189, 88), firstRun.Attributes.Foreground);
    }

    [Fact]
    public void Feed_OscTitleAndWorkingDirectory_UpdatesBufferMetadata()
    {
        var buffer = new TerminalBuffer(80, 10);
        var parser = new VtParser(buffer);

        string? observedTitle = null;
        string? observedCwd = null;
        buffer.TitleChanged += t => observedTitle = t;
        buffer.WorkingDirectoryChanged += d => observedCwd = d;

        parser.Feed("\x1b]0;UniShell — ខ្មែរ\x07");
        parser.Feed("\x1b]9;9;C:\\Projects\\UniShell\x1b\\");

        Assert.Equal("UniShell — ខ្មែរ", observedTitle);
        Assert.Equal("C:\\Projects\\UniShell", observedCwd);
    }

    [Fact]
    public void Feed_AlternateScreenBuffer_RestoresPrimaryContent()
    {
        var buffer = new TerminalBuffer(40, 5);
        var parser = new VtParser(buffer);

        parser.Feed("Primary ខ្មែរ");
        parser.Feed("\x1b[?1049h");
        parser.Feed("Alt Screen");
        Assert.Equal("Alt Screen", buffer.GetLineText(0));

        parser.Feed("\x1b[?1049l");
        Assert.Equal("Primary ខ្មែរ", buffer.GetLineText(0));
    }

    [Fact]
    public void Feed_SynchronizedOutputAndScrollbackSearch_WorksForKhmer()
    {
        var buffer = new TerminalBuffer(40, 4);
        var parser = new VtParser(buffer);

        int changeCount = 0;
        buffer.BufferChanged += () => changeCount++;

        parser.Feed("\x1b[?2026h"); // Begin synchronized output
        Assert.True(buffer.SynchronizedOutput);
        int before = changeCount;
        parser.Feed("Line 1 សួស្តី\r\nLine 2 កម្ពុជា\r\n");
        Assert.Equal(before, changeCount); // Batched while ?2026h is active

        parser.Feed("\x1b[?2026l"); // End synchronized output -> flushes notification
        Assert.False(buffer.SynchronizedOutput);
        Assert.True(changeCount > before);

        var matches = buffer.FindMatches("កម្ពុជា");
        Assert.Single(matches);
    }

    [Fact]
    public void Selection_ExtractAndWordBounds_HandlesKhmerAndLastCharacter()
    {
        var buffer = new TerminalBuffer(40, 5);
        var parser = new VtParser(buffer);

        parser.Feed("Hello សួស្តីកម្ពុជា World");

        // Double-click inside "សួស្តីកម្ពុជា" (column 6..) selects the whole Khmer word
        (int wStart, int wEnd) = buffer.GetWordBoundsAt(0, 7);
        string word = buffer.ExtractSelectionText(0, wStart, 0, wEnd);
        Assert.Equal("សួស្តីកម្ពុជា", word);

        // Selecting through the final column of "World" includes 'd'
        string fullLine = buffer.ExtractSelectionText(0, 0, 0, buffer.Columns);
        Assert.Equal("Hello សួស្តីកម្ពុជា World", fullLine);
    }
}
