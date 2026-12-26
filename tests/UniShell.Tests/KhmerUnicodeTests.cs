using System.Text;
using UniShell.Core.Unicode;
using Xunit;

namespace UniShell.Tests;

public sealed class KhmerUnicodeTests
{
    [Fact]
    public void SplitIntoClusters_KhmerCoengSubscriptsStayInSingleCluster()
    {
        // "ខ្មែរ" = ខ + ្ + ម + ែ (cluster 1: ខ្មែ) + រ (cluster 2: រ)
        var clusters = UnicodeHelper.SplitIntoClusters("ខ្មែរ");
        Assert.Equal(2, clusters.Count);
        Assert.Equal("ខ្មែ", clusters[0]);
        Assert.Equal("រ", clusters[1]);
    }

    [Fact]
    public void SplitIntoClusters_DoubleStackedCoeng_SotreiStaysSingleCluster()
    {
        // "ស្ត្រី" = ស + ្ + ត + ្ + រ + ី -> single orthographic syllable cluster
        var clusters = UnicodeHelper.SplitIntoClusters("ស្ត្រី");
        Assert.Single(clusters);
        Assert.Equal("ស្ត្រី", clusters[0]);
    }

    [Fact]
    public void DisplayWidth_KhmerCoengAndDependentVowelsAreZeroWidth()
    {
        Assert.Equal(0, UnicodeHelper.GetDisplayWidth(new Rune(0x17D2))); // Coeng ្
        Assert.Equal(0, UnicodeHelper.GetDisplayWidth(new Rune(0x17C2))); // Vowel ែ
        Assert.Equal(1, UnicodeHelper.GetDisplayWidth(new Rune(0x1780))); // Base consonant ក
    }

    [Fact]
    public void ContainsKhmer_DetectsKhmerTextAccurately()
    {
        Assert.True(UnicodeHelper.ContainsKhmer("Hello ភាសាខ្មែរ"));
        Assert.False(UnicodeHelper.ContainsKhmer("Hello PowerShell 7"));
    }
}
