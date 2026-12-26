using System.Text;

namespace UniShell.Core.ConPty;

/// <summary>
/// Stateful streaming UTF-8 decoder that safely handles multi-byte Unicode sequences
/// (including 3-byte Khmer UTF-8 sequences U+1780..U+17FF and 4-byte emoji) split across
/// arbitrary pipe read chunk boundaries without corrupting characters.
/// </summary>
public sealed class StreamingUtf8Decoder
{
    private readonly Decoder _decoder;
    private char[] _charBuffer = new char[8192];

    public StreamingUtf8Decoder()
    {
        _decoder = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false).GetDecoder();
    }

    public string Decode(ReadOnlySpan<byte> bytes, bool flush = false)
    {
        if (bytes.IsEmpty && !flush)
        {
            return string.Empty;
        }

        // Always invoke _decoder.GetChars even when 0 complete chars are produced,
        // so incomplete multi-byte Khmer/Emoji sequences are retained in the decoder state.
        int requiredChars = Encoding.UTF8.GetMaxCharCount(bytes.Length) + 4;
        if (_charBuffer.Length < requiredChars)
        {
            _charBuffer = new char[Math.Max(requiredChars, _charBuffer.Length * 2)];
        }

        int written = _decoder.GetChars(bytes, _charBuffer, flush);
        return written == 0 ? string.Empty : new string(_charBuffer, 0, written);
    }
}
