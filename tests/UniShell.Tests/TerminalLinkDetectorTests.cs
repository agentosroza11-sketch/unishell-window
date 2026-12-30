using UniShell.Core.Terminal;
using Xunit;

namespace UniShell.Tests;

public sealed class TerminalLinkDetectorTests
{
    [Fact]
    public void Osc8Hyperlink_FileUriPdfAndPng_PreservedAcrossSgrResetAndResolved()
    {
        var buffer = new TerminalBuffer(120, 10);
        var parser = new VtParser(buffer);

        // OSC 8 with SGR blue+underline and SGR reset inside link span, closed with ST (ESC \)
        parser.Feed(
            "Report: " +
            "\x1b]8;;file:///C:/Docs/My%20Report.pdf#L1-L2\x1b\\" +
            "\x1b[34;4mMy Report.pdf\x1b[0m" +
            "\x1b]8;;\x1b\\" +
            " done");

        var osc8 = buffer.GetHyperlinkAt(0, 10);
        Assert.NotNull(osc8);
        Assert.Equal("file:///C:/Docs/My%20Report.pdf#L1-L2", osc8.Value.Uri);
        Assert.Equal(8, osc8.Value.StartCol);
        Assert.Equal(21, osc8.Value.EndCol);

        // Cells outside link have no hyperlink
        Assert.Null(buffer.GetHyperlinkAt(0, 0));
        Assert.Null(buffer.GetHyperlinkAt(0, 22));

        bool ok = TerminalLinkDetector.TryResolveOsc8Link(
            osc8.Value.Uri,
            osc8.Value.StartCol,
            osc8.Value.EndCol,
            workingDirectory: @"C:\Docs",
            out TerminalLinkTarget? target,
            pathProbe: p => p.Equals(@"C:\Docs\My Report.pdf", StringComparison.OrdinalIgnoreCase)
                ? TerminalPathKind.File
                : TerminalPathKind.None);

        Assert.True(ok);
        Assert.NotNull(target);
        Assert.Equal(TerminalLinkKind.LocalFile, target!.Kind);
        Assert.True(target.Exists);
        Assert.Equal(@"C:\Docs\My Report.pdf", target.ResolvedTarget);
        Assert.Equal("My Report.pdf", target.DisplayLabel);
        Assert.Equal(1, target.LineNumber);
    }

    [Fact]
    public void Osc8Hyperlink_WebUrl_WithBelTerminator_ResolvesAsWebUrl()
    {
        var buffer = new TerminalBuffer(100, 5);
        var parser = new VtParser(buffer);

        parser.Feed("Visit \x1b]8;id=1;https://example.com/docs\u0007Example Docs\x1b]8;;\u0007 now");

        var osc8 = buffer.GetHyperlinkAt(0, 8);
        Assert.NotNull(osc8);

        bool ok = TerminalLinkDetector.TryResolveOsc8Link(
            osc8.Value.Uri,
            osc8.Value.StartCol,
            osc8.Value.EndCol,
            workingDirectory: null,
            out TerminalLinkTarget? target);

        Assert.True(ok);
        Assert.NotNull(target);
        Assert.Equal(TerminalLinkKind.WebUrl, target!.Kind);
        Assert.Equal("https://example.com/docs", target.ResolvedTarget);
    }

    [Fact]
    public void Osc7_UpdatesWorkingDirectory()
    {
        var buffer = new TerminalBuffer(80, 5);
        var parser = new VtParser(buffer);

        parser.Feed("\x1b]7;file://DESKTOP-DEV/C:/Users/agent/Desktop/UniShell\u0007");

        Assert.Equal(@"C:\Users\agent\Desktop\UniShell", buffer.WorkingDirectory);

        Assert.True(TerminalLinkDetector.TryExtractLocalPathFromFileUri(
            "file://fileserver/shared/docs/manual.pdf",
            out string uncPath,
            out _,
            out _));
        Assert.Equal(@"\\fileserver\shared\docs\manual.pdf", uncPath);
    }

    [Fact]
    public void PlainText_HomeRelativePngInParentheses_MatchesScreenshotPattern()
    {
        var buffer = new TerminalBuffer(160, 5);
        var parser = new VtParser(buffer);

        const string home = @"C:\Users\agent";
        const string expectedPng = @"C:\Users\agent\.gemini\antigravity-cli\brain\92995320\scratch\verify_compress_modal.png";

        parser.Feed("• UniZip.App.exe --compress (\x1b[34;4m~/.gemini/antigravity-cli/brain/92995320/scratch/verify_compress_modal.png\x1b[0m) – native");

        int clickCol = 45; // Inside ~/.gemini/.../verify_compress_modal.png
        TerminalLogicalLine? logical = buffer.GetLogicalLineAt(0, clickCol);
        TerminalStyledSpan? styled = buffer.GetStyledSpanAt(0, clickCol);
        Assert.NotNull(logical);

        bool ok = TerminalLinkDetector.TryDetectLink(
            logical!,
            styled,
            clickCol,
            workingDirectory: @"C:\Users\agent\Desktop\UniZip",
            out TerminalLinkTarget? target,
            userProfile: home,
            pathProbe: p => p.Equals(expectedPng, StringComparison.OrdinalIgnoreCase)
                ? TerminalPathKind.File
                : TerminalPathKind.None);

        Assert.True(ok);
        Assert.NotNull(target);
        Assert.Equal(TerminalLinkKind.LocalFile, target!.Kind);
        Assert.Equal(expectedPng, target.ResolvedTarget);
        Assert.Equal("verify_compress_modal.png", target.DisplayLabel);
    }

    [Fact]
    public void PlainText_RelativePathAndLineSuffix_ResolvesAgainstWorkingDirectory()
    {
        var buffer = new TerminalBuffer(120, 5);
        var parser = new VtParser(buffer);

        parser.Feed("See \x1b[34;4mtests/UniZip.Tests/UniZipCoreTests.cs:42:5\x1b[0m for details.");

        int clickCol = 15;
        TerminalLogicalLine? logical = buffer.GetLogicalLineAt(0, clickCol);
        TerminalStyledSpan? styled = buffer.GetStyledSpanAt(0, clickCol);
        Assert.NotNull(logical);

        const string expectedCs = @"C:\Work\UniZip\tests\UniZip.Tests\UniZipCoreTests.cs";
        bool ok = TerminalLinkDetector.TryDetectLink(
            logical!,
            styled,
            clickCol,
            workingDirectory: @"C:\Work\UniZip",
            out TerminalLinkTarget? target,
            pathProbe: p => p.Equals(expectedCs, StringComparison.OrdinalIgnoreCase)
                ? TerminalPathKind.File
                : TerminalPathKind.None);

        Assert.True(ok);
        Assert.NotNull(target);
        Assert.Equal(expectedCs, target!.ResolvedTarget);
        Assert.Equal(42, target.LineNumber);
        Assert.Equal(5, target.ColumnNumber);
    }

    [Fact]
    public void BlueStyledSpan_UnquotedPathWithSpaces_ResolvesPdfFile()
    {
        var buffer = new TerminalBuffer(120, 5);
        var parser = new VtParser(buffer);

        parser.Feed("PDF: \x1b[34;4mC:\\Users\\agent\\My Reports\\Annual Summary.pdf\x1b[0m");

        int clickCol = 25;
        TerminalLogicalLine? logical = buffer.GetLogicalLineAt(0, clickCol);
        TerminalStyledSpan? styled = buffer.GetStyledSpanAt(0, clickCol);
        Assert.NotNull(logical);
        Assert.NotNull(styled);
        Assert.True(styled!.IsStyled);

        const string expectedPdf = @"C:\Users\agent\My Reports\Annual Summary.pdf";
        bool ok = TerminalLinkDetector.TryDetectLink(
            logical!,
            styled,
            clickCol,
            workingDirectory: @"C:\Users\agent",
            out TerminalLinkTarget? target,
            pathProbe: p => p.Equals(expectedPdf, StringComparison.OrdinalIgnoreCase)
                ? TerminalPathKind.File
                : TerminalPathKind.None);

        Assert.True(ok);
        Assert.NotNull(target);
        Assert.Equal(expectedPdf, target!.ResolvedTarget);
        Assert.Equal("Annual Summary.pdf", target.DisplayLabel);
    }

    [Fact]
    public void SoftWrappedPathAcrossRows_ResolvesCompleteFilePath()
    {
        // Narrow 40-column terminal forces the PNG path to wrap onto row 1
        var buffer = new TerminalBuffer(40, 5);
        var parser = new VtParser(buffer);

        parser.Feed(@"Image: C:\Users\agent\Pictures\very_long_folder_name\screenshot_preview.png");

        // Click on row 1 (wrapped tail of path)
        TerminalLogicalLine? logical = buffer.GetLogicalLineAt(1, 10);
        Assert.NotNull(logical);

        const string expectedPng = @"C:\Users\agent\Pictures\very_long_folder_name\screenshot_preview.png";
        bool ok = TerminalLinkDetector.TryDetectLink(
            logical!,
            styledSpan: null,
            clickedCol: 10,
            workingDirectory: @"C:\Users\agent",
            out TerminalLinkTarget? target,
            pathProbe: p => p.Equals(expectedPng, StringComparison.OrdinalIgnoreCase)
                ? TerminalPathKind.File
                : TerminalPathKind.None);

        Assert.True(ok);
        Assert.NotNull(target);
        Assert.Equal(expectedPng, target!.ResolvedTarget);
    }

    [Fact]
    public void KhmerTextBeforeFilePath_MapsColumnsAccuratelyAndResolvesRealTempFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "UniShellLinkTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string pdfFile = Path.Combine(tempDir, "report.pdf");
        string pngFile = Path.Combine(tempDir, "preview.png");
        File.WriteAllText(pdfFile, "%PDF-1.4 test");
        File.WriteAllBytes(pngFile, [0x89, 0x50, 0x4E, 0x47]);

        try
        {
            var buffer = new TerminalBuffer(120, 5);
            var parser = new VtParser(buffer);

            // Khmer clusters combine multiple UTF-16 code units into single cells before the link
            parser.Feed($"ឯកសារ៖ \x1b[34;4m{pdfFile}\x1b[0m និង \x1b[34;4mpreview.png\x1b[0m");

            // Find where the PDF path starts in buffer cells
            string line = buffer.GetLineText(0);
            Assert.Contains(pdfFile, line);

            // Click on column inside the PDF path (after "ឯកសារ៖ " which is ~6 cells)
            int pdfCol = 15;
            TerminalLogicalLine? logicalPdf = buffer.GetLogicalLineAt(0, pdfCol);
            Assert.NotNull(logicalPdf);

            bool okPdf = TerminalLinkDetector.TryDetectLink(
                logicalPdf!,
                buffer.GetStyledSpanAt(0, pdfCol),
                pdfCol,
                workingDirectory: tempDir,
                out TerminalLinkTarget? pdfTarget);

            Assert.True(okPdf);
            Assert.NotNull(pdfTarget);
            Assert.Equal(pdfFile, pdfTarget!.ResolvedTarget);
            Assert.True(pdfTarget.Exists);

            // Click on relative "preview.png" at the end of the line
            int pngCol = pdfTarget.EndCol + 6;
            TerminalLogicalLine? logicalPng = buffer.GetLogicalLineAt(0, pngCol);
            Assert.NotNull(logicalPng);

            bool okPng = TerminalLinkDetector.TryDetectLink(
                logicalPng!,
                buffer.GetStyledSpanAt(0, pngCol),
                pngCol,
                workingDirectory: tempDir,
                out TerminalLinkTarget? pngTarget);

            Assert.True(okPng);
            Assert.NotNull(pngTarget);
            Assert.Equal(pngFile, pngTarget!.ResolvedTarget);
            Assert.True(pngTarget.Exists);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
