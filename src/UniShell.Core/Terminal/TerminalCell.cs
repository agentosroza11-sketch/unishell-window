namespace UniShell.Core.Terminal;

public enum TerminalColorKind : byte
{
    Default = 0,
    Indexed = 1,
    Rgb = 2
}

public readonly record struct TerminalColor(TerminalColorKind Kind, byte R, byte G, byte B)
{
    public static readonly TerminalColor Default = new(TerminalColorKind.Default, 0, 0, 0);

    public static TerminalColor FromIndex(byte index) => new(TerminalColorKind.Indexed, index, 0, 0);
    public static TerminalColor FromRgb(byte r, byte g, byte b) => new(TerminalColorKind.Rgb, r, g, b);

    public byte Index => R;
}

[Flags]
public enum TextStyleFlags : ushort
{
    None = 0,
    Bold = 1 << 0,
    Dim = 1 << 1,
    Italic = 1 << 2,
    Underline = 1 << 3,
    Inverse = 1 << 4,
    Invisible = 1 << 5,
    Strikethrough = 1 << 6
}

public readonly record struct CellAttributes(
    TerminalColor Foreground,
    TerminalColor Background,
    TextStyleFlags Flags)
{
    public static readonly CellAttributes Default = new(TerminalColor.Default, TerminalColor.Default, TextStyleFlags.None);
}

public struct TerminalCell
{
    public string Text;
    public CellAttributes Attributes;
    /// <summary>
    /// 1 = standard cell, 2 = lead cell of wide char, 0 = trailing continuation cell of wide char.
    /// </summary>
    public byte Width;
    /// <summary>
    /// Optional OSC 8 hyperlink URI associated with this cell (e.g. file:///... or https://...).
    /// </summary>
    public string? HyperlinkUri;

    public static TerminalCell Empty(CellAttributes attributes) => new()
    {
        Text = " ",
        Attributes = attributes,
        Width = 1,
        HyperlinkUri = null
    };

    public static TerminalCell Continuation(CellAttributes attributes, string? hyperlinkUri = null) => new()
    {
        Text = string.Empty,
        Attributes = attributes,
        Width = 0,
        HyperlinkUri = hyperlinkUri
    };
}

/// <summary>
/// A contiguous run of terminal cells sharing identical visual attributes, passed directly
/// to DirectWrite so complex scripts like Khmer shape cleanly across cell boundaries.
/// </summary>
public readonly record struct StyledTextRun(
    int StartCol,
    int CellCount,
    string Text,
    CellAttributes Attributes,
    bool ContainsComplexScript);
