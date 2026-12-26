using System.Text;
using UniShell.Core.ConPty;
using Xunit;

namespace UniShell.Tests;

public sealed class StreamingUtf8DecoderTests
{
    [Fact]
    public void Decode_SplitKhmerThreeByteSequencesByteByByte_ReassemblesWithoutCorruption()
    {
        const string expected = "សួស្តីកម្ពុជា! ខ្ញុំស្រឡាញ់ភាសាខ្មែរ ០១២៣៤៥៦៧៨៩";
        byte[] utf8Bytes = Encoding.UTF8.GetBytes(expected);

        var decoder = new StreamingUtf8Decoder();
        var actual = new StringBuilder();

        // Feed 1 byte at a time to stress-test 3-byte Khmer UTF-8 sequence boundaries.
        for (int i = 0; i < utf8Bytes.Length; i++)
        {
            actual.Append(decoder.Decode(utf8Bytes.AsSpan(i, 1)));
        }

        actual.Append(decoder.Decode(ReadOnlySpan<byte>.Empty, flush: true));
        Assert.Equal(expected, actual.ToString());
    }

    [Fact]
    public void Decode_MixedAsciiKhmerEmojiAcrossArbitraryChunks_MatchesOriginal()
    {
        const string expected = "PS C:\\Users\\ខ្មែរ> Write-Host 'ស្ត្រី ប្រាជ្ញា 🚀🇰🇭'";
        byte[] utf8Bytes = Encoding.UTF8.GetBytes(expected);

        var decoder = new StreamingUtf8Decoder();
        var actual = new StringBuilder();

        int offset = 0;
        int chunkSize = 2; // Deliberately misaligned with 3-byte Khmer & 4-byte emoji
        while (offset < utf8Bytes.Length)
        {
            int len = Math.Min(chunkSize, utf8Bytes.Length - offset);
            actual.Append(decoder.Decode(utf8Bytes.AsSpan(offset, len)));
            offset += len;
        }

        Assert.Equal(expected, actual.ToString());
    }
}
