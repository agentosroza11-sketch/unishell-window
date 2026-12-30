using UniShell.Core.Unicode;
using Xunit;

namespace UniShell.Tests;

public class MediaPathFormatterTests
{
    [Fact]
    public void FormatPathsForTerminal_SimplePath_NoQuotesWithTrailingSpace()
    {
        string result = MediaPathFormatter.FormatPathsForTerminal([@"C:\temp\clip_2026.png"]);
        Assert.Equal(@"C:\temp\clip_2026.png ", result);
    }

    [Fact]
    public void FormatPathsForTerminal_PathWithSpaces_QuotedWithTrailingSpace()
    {
        string result = MediaPathFormatter.FormatPathsForTerminal([@"C:\Users\agent\My Screenshots\screen 1.png"]);
        Assert.Equal("\"C:\\Users\\agent\\My Screenshots\\screen 1.png\" ", result);
    }

    [Fact]
    public void FormatPathsForTerminal_KhmerUnicodePathWithSpaces_PreservedAndQuoted()
    {
        string khmerPath = @"C:\Users\agent\Desktop\រូបភាព ខ្មែរ.png";
        string result = MediaPathFormatter.FormatPathsForTerminal([khmerPath]);
        Assert.Equal($"\"{khmerPath}\" ", result);
    }

    [Fact]
    public void FormatPathsForTerminal_MultipleFiles_JoinedWithSpaces()
    {
        string result = MediaPathFormatter.FormatPathsForTerminal([
            @"C:\clips\a.png",
            @"C:\clips\screen recording.mp4"
        ]);
        Assert.Equal("C:\\clips\\a.png \"C:\\clips\\screen recording.mp4\" ", result);
    }

    [Fact]
    public void IsImageAndVideoFile_DetectsSupportedExtensions()
    {
        Assert.True(MediaPathFormatter.IsImageFile("shot.png"));
        Assert.True(MediaPathFormatter.IsImageFile("photo.WEBP"));
        Assert.False(MediaPathFormatter.IsImageFile("video.mp4"));

        Assert.True(MediaPathFormatter.IsVideoFile("recording.mp4"));
        Assert.True(MediaPathFormatter.IsVideoFile("demo.WEBM"));
        Assert.False(MediaPathFormatter.IsVideoFile("image.png"));
    }
}
