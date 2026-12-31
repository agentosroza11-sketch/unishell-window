using UniShell.Core.Profiles;
using UniShell.Core.Terminal;
using UniShell.Unino;
using Xunit;

namespace UniShell.Tests;

public class TuiCompatibilityTests
{
    [Fact]
    public void VtParser_DecrqmQueries_ReplyForGraphemeClusteringAndSyncOutput()
    {
        var buffer = new TerminalBuffer(80, 24);
        var parser = new VtParser(buffer);
        var replies = new List<string>();
        parser.ResponseRequested += r => replies.Add(r);

        parser.Feed("\x1b[?2027$p\x1b[?2026$p");

        Assert.Equal("\x1b[?2027;1$y", replies[0]); // Grapheme clustering enabled
        Assert.Equal("\x1b[?2026;2$y", replies[1]); // Synchronized output supported (currently reset)
    }

    [Fact]
    public void VtParser_Osc10And11Queries_ReplyWithThemeRgb()
    {
        var buffer = new TerminalBuffer(80, 24);
        var parser = new VtParser(buffer)
        {
            ForegroundColorProvider = () => (0xE5, 0xE9, 0xF0),
            BackgroundColorProvider = () => (0x0F, 0x11, 0x17)
        };
        var replies = new List<string>();
        parser.ResponseRequested += r => replies.Add(r);

        parser.Feed("\x1b]10;?\x07\x1b]11;?\x07");

        Assert.Equal("\x1b]10;rgb:e5e5/e9e9/f0f0\x1b\\", replies[0]);
        Assert.Equal("\x1b]11;rgb:0f0f/1111/1717\x1b\\", replies[1]);
    }

    [Fact]
    public void VtParser_SgrMouseAndKittyKeyboard_TrackStateCleanly()
    {
        var buffer = new TerminalBuffer(80, 24);
        var parser = new VtParser(buffer);
        var replies = new List<string>();
        parser.ResponseRequested += r => replies.Add(r);

        parser.Feed("\x1b[?1000h\x1b[?1006h\x1b[>1u\x1b[?u");

        Assert.True(buffer.IsMouseReportingEnabled);
        Assert.Equal(1000, buffer.MouseTrackingMode);
        Assert.True(buffer.SgrMouseMode);
        Assert.Equal(1, buffer.KittyKeyboardFlags);
        Assert.Equal("\x1b[?1u", replies[0]);

        parser.Feed("\x1b[<1u\x1b[?1000l\x1b[?1006l");
        Assert.Equal(0, buffer.KittyKeyboardFlags);
        Assert.False(buffer.IsMouseReportingEnabled);
        Assert.False(buffer.SgrMouseMode);
    }

    [Fact]
    public void VtParser_KittyKeyboardStack_EvictsOldestAndSeparatesAlternateScreen()
    {
        var buffer = new TerminalBuffer(80, 24);
        var parser = new VtParser(buffer);
        var replies = new List<string>();
        parser.ResponseRequested += r => replies.Add(r);

        // Stack capacity is 16; pushing 17 entries must evict the oldest (1), not the newest.
        for (int i = 1; i <= 17; i++)
        {
            parser.Feed($"\x1b[>{i}u");
        }
        Assert.Equal(17, buffer.KittyKeyboardFlags);

        parser.Feed("\x1b[<15u");
        Assert.Equal(2, buffer.KittyKeyboardFlags);

        // CSI = flags ; mode u: 1=replace, 2=set bits, 3=clear bits.
        parser.Feed("\x1b[=8u\x1b[=3;2u\x1b[=2;3u");
        Assert.Equal(9, buffer.KittyKeyboardFlags);

        // Alternate screen has its own flags stack, restored when leaving it.
        parser.Feed("\x1b[?1049h\x1b[>4u\x1b[?u");
        Assert.Equal(4, buffer.KittyKeyboardFlags);
        Assert.Equal("\x1b[?4u", replies[0]);

        parser.Feed("\x1b[?1049l");
        Assert.Equal(9, buffer.KittyKeyboardFlags);
    }

    [Fact]
    public void VtParser_Ris_ResetsMouseKittyAndSynchronizedModes()
    {
        var buffer = new TerminalBuffer(80, 24);
        var parser = new VtParser(buffer);

        parser.Feed("\x1b[?1002h\x1b[?1006h\x1b[>1u\x1b[?2004h\x1b[?2026h\x1b[?25l\u001bc");

        Assert.Equal(0, buffer.MouseTrackingMode);
        Assert.False(buffer.SgrMouseMode);
        Assert.Equal(0, buffer.KittyKeyboardFlags);
        Assert.False(buffer.BracketedPasteMode);
        Assert.False(buffer.SynchronizedOutput);
        Assert.True(buffer.CursorVisible);
    }

    [Fact]
    public void UninoDocument_KhmerVisualWidthAndClipping_KeepClustersIntact()
    {
        // "ស្ត្រី" is 1 Khmer orthographic cluster (width 1), NOT 6 UTF-16 chars.
        Assert.Equal(1, UninoDocument.GetVisualWidth("ស្ត្រី"));
        Assert.Equal(5, UninoDocument.GetVisualWidth("ស្ត្រី.txt"));
        Assert.Equal("ស្ត្រី.", UninoDocument.ClipToVisualWidth("ស្ត្រី.txt", 2));
    }

    [Fact]
    public void VtParser_VimKhmerColumns_MatchWcwidthAndPartialRedraw()
    {
        var buffer = new TerminalBuffer(80, 24);
        var parser = new VtParser(buffer);

        // Vim counts Khmer non-spacing marks as zero width, while spacing dependent vowels
        // and Coeng subscript consonants occupy cells (strdisplaywidth("សួស្តីកម្ពុជា!") == 9).
        parser.Feed("សួស្តី");
        Assert.Equal(3, buffer.CursorCol);
        parser.Feed("\x1b[H\x1b[2Jសួស្តីកម្ពុជា!");
        Assert.Equal(9, buffer.CursorCol);
        Assert.Equal("សួស្តីកម្ពុជា!", buffer.GetLineText(0));

        // Simulate Vim's incremental redraw when the same 3-cell prefix is inserted at the
        // start of a line: move to Vim column 3, then redraw the shifted original line.
        parser.Feed("\x1b[H\x1b[3Cសួស្តីកម្ពុជា!");
        Assert.Equal("សួស្តីសួស្តីកម្ពុជា!", buffer.GetLineText(0));
    }

    [Fact]
    public void CliToolRegistry_DiscoverAll_IncludesCoreAndRecommendedTools()
    {
        var tools = CliToolRegistry.DiscoverAll();
        string[] expectedIds = ["unino", "opencode", "agy", "claude", "superfile", "vim", "nvim", "gemini", "yazi", "lazygit"];
        foreach (string id in expectedIds)
        {
            Assert.Contains(tools, t => t.Id == id);
        }
    }
}
