using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Text;
using UniShell.Core.Terminal;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;

namespace UniShell.Rendering;

public readonly record struct TerminalLinkHighlight(int Row, int StartCol, int EndCol)
{
    public bool IsEmpty => EndCol <= StartCol;
}

public readonly record struct TerminalSelection(int StartRow, int StartCol, int EndRow, int EndCol)
{
    public bool IsEmpty => StartRow == EndRow && StartCol == EndCol;

    public TerminalSelection Normalize()
    {
        if (StartRow > EndRow || (StartRow == EndRow && StartCol > EndCol))
        {
            return new TerminalSelection(EndRow, EndCol, StartRow, StartCol);
        }

        return this;
    }
}

/// <summary>
/// Win2D / DirectWrite terminal renderer that renders styled text runs through DirectWrite's
/// OpenType shaping engine, explicitly assigning the configured Khmer font to Khmer Unicode ranges
/// (U+1780..U+17FF, U+19E0..U+19FF) so Coeng subscripts, split vowels, and diacritics shape cleanly.
/// </summary>
public sealed class TerminalRenderer : IDisposable
{
    private readonly TerminalRenderOptions _options;
    private CanvasTextFormat? _baseFormat;
    private string _resolvedPrimaryFont = "Consolas";
    private string _resolvedKhmerFont = "Leelawadee UI";
    private float _cachedFontSize;
    private float _cachedLineMultiplier;

    public float CellWidth { get; private set; } = 9f;
    public float CellHeight { get; private set; } = 22f;

    public TerminalRenderer(TerminalRenderOptions options)
    {
        _options = options;
    }

    public void EnsureMetrics(ICanvasResourceCreator creator)
    {
        string primary = FontFallbackManager.ResolvePrimaryFont(_options.PrimaryFontFamily);
        string khmer = FontFallbackManager.ResolveKhmerFont(_options.KhmerFontFamily);

        if (_baseFormat is not null
            && _resolvedPrimaryFont == primary
            && _resolvedKhmerFont == khmer
            && Math.Abs(_cachedFontSize - _options.FontSize) < 0.01f
            && Math.Abs(_cachedLineMultiplier - _options.LineHeightMultiplier) < 0.01f)
        {
            return;
        }

        _baseFormat?.Dispose();
        _resolvedPrimaryFont = primary;
        _resolvedKhmerFont = khmer;
        _cachedFontSize = _options.FontSize;
        _cachedLineMultiplier = _options.LineHeightMultiplier;

        _baseFormat = new CanvasTextFormat
        {
            FontFamily = _resolvedPrimaryFont,
            FontSize = _options.FontSize,
            WordWrapping = CanvasWordWrapping.NoWrap,
            Options = CanvasDrawTextOptions.EnableColorFont
        };

        using var measureLayout = new CanvasTextLayout(creator, "MMMMMMMMMM", _baseFormat, 10000f, 1000f);
        CellWidth = Math.Max(4f, (float)(measureLayout.LayoutBounds.Width / 10.0));
        float baseLineHeight = Math.Max(_options.FontSize, (float)measureLayout.LayoutBounds.Height);
        CellHeight = MathF.Ceiling(baseLineHeight * Math.Clamp(_options.LineHeightMultiplier, 1.0f, 2.2f));
    }

    public (short Cols, short Rows) CalculateGridSize(float viewportWidth, float viewportHeight)
    {
        float usableW = Math.Max(CellWidth, viewportWidth - _options.HorizontalPadding * 2f);
        float usableH = Math.Max(CellHeight, viewportHeight - _options.VerticalPadding * 2f);
        short cols = (short)Math.Clamp((int)(usableW / CellWidth), 20, 400);
        short rows = (short)Math.Clamp((int)(usableH / CellHeight), 5, 200);
        return (cols, rows);
    }

    public (int Row, int Col) HitTestCell(float x, float y, int maxRows, int maxCols)
    {
        int col = Math.Clamp((int)((x - _options.HorizontalPadding) / CellWidth), 0, Math.Max(0, maxCols - 1));
        int row = Math.Clamp((int)((y - _options.VerticalPadding) / CellHeight), 0, Math.Max(0, maxRows - 1));
        return (row, col);
    }

    /// <summary>
    /// Maps a pointer coordinate to a selection boundary column (0..maxCols inclusive) using
    /// half-cell midpoint snapping so dragging across a word selects and copies every highlighted character.
    /// </summary>
    public (int Row, int Col) HitTestSelectionBoundary(float x, float y, int maxRows, int maxCols)
    {
        int col = Math.Clamp((int)MathF.Round((x - _options.HorizontalPadding) / CellWidth), 0, Math.Max(0, maxCols));
        int row = Math.Clamp((int)((y - _options.VerticalPadding) / CellHeight), 0, Math.Max(0, maxRows - 1));
        return (row, col);
    }

    public void Render(
        CanvasDrawingSession ds,
        ICanvasResourceCreator creator,
        TerminalSnapshot snapshot,
        TerminalSelection? selection,
        bool cursorBlinkOn,
        TerminalLinkHighlight? hoveredLink = null)
    {
        EnsureMetrics(creator);

        ThemePalette theme = _options.Theme;
        ds.Clear(theme.Background);

        if (_baseFormat is null)
        {
            return;
        }

        TerminalSelection? normSel = selection is { IsEmpty: false } s ? s.Normalize() : null;
        float padX = _options.HorizontalPadding;
        float padY = _options.VerticalPadding;

        for (int r = 0; r < snapshot.Rows; r++)
        {
            float y = padY + r * CellHeight;
            var runs = snapshot.RowRuns[r];

            // 1. Draw run backgrounds
            foreach (StyledTextRun run in runs)
            {
                bool inverse = run.Attributes.Flags.HasFlag(TextStyleFlags.Inverse);
                TerminalColor bgColor = inverse ? run.Attributes.Foreground : run.Attributes.Background;
                if (inverse || bgColor.Kind != TerminalColorKind.Default)
                {
                    Color resolvedBg = theme.Resolve(bgColor, isForeground: inverse);
                    float x = padX + run.StartCol * CellWidth;
                    float w = run.CellCount * CellWidth;
                    ds.FillRectangle(new Rect(x, y, w, CellHeight), resolvedBg);
                }
            }

            // 2. Draw selection highlight for this row
            if (normSel is { } sel && r >= sel.StartRow && r <= sel.EndRow)
            {
                int cStart = r == sel.StartRow ? sel.StartCol : 0;
                int cEnd = r == sel.EndRow ? sel.EndCol : snapshot.Columns;
                if (cEnd > cStart)
                {
                    float sx = padX + cStart * CellWidth;
                    float sw = (cEnd - cStart) * CellWidth;
                    ds.FillRectangle(new Rect(sx, y, sw, CellHeight), theme.Selection);
                }
            }

            // 3. Draw shaped text runs via DirectWrite
            foreach (StyledTextRun run in runs)
            {
                if (string.IsNullOrWhiteSpace(run.Text) || run.Attributes.Flags.HasFlag(TextStyleFlags.Invisible))
                {
                    continue;
                }

                bool inverse = run.Attributes.Flags.HasFlag(TextStyleFlags.Inverse);
                TerminalColor fgColor = inverse ? run.Attributes.Background : run.Attributes.Foreground;
                Color resolvedFg = theme.Resolve(fgColor, isForeground: !inverse);

                if (run.Attributes.Flags.HasFlag(TextStyleFlags.Dim))
                {
                    resolvedFg = Color.FromArgb(160, resolvedFg.R, resolvedFg.G, resolvedFg.B);
                }

                float x = padX + run.StartCol * CellWidth;
                DrawShapedRun(ds, creator, run, x, y, resolvedFg);
            }

            // 3b. Draw Ctrl+Hover link underline indicator
            if (hoveredLink is { IsEmpty: false } link && link.Row == r)
            {
                int lStart = Math.Clamp(link.StartCol, 0, snapshot.Columns);
                int lEnd = Math.Clamp(link.EndCol, lStart, snapshot.Columns);
                if (lEnd > lStart)
                {
                    float lx = padX + lStart * CellWidth;
                    float lw = (lEnd - lStart) * CellWidth;
                    Color underlineColor = theme.Resolve(TerminalColor.FromIndex(12), isForeground: true);
                    ds.FillRectangle(new Rect(lx, y + CellHeight - 2.5f, lw, 1.5f), underlineColor);
                }
            }
        }

        // 4. Draw cursor
        if (snapshot.CursorVisible && cursorBlinkOn)
        {
            float cx = padX + snapshot.CursorCol * CellWidth;
            float cy = padY + snapshot.CursorRow * CellHeight;
            DrawCursor(ds, cx, cy, theme.Cursor);
        }
    }

    private void DrawShapedRun(
        CanvasDrawingSession ds,
        ICanvasResourceCreator creator,
        StyledTextRun run,
        float x,
        float y,
        Color fgColor)
    {
        if (_baseFormat is null)
        {
            return;
        }

        using var layout = new CanvasTextLayout(creator, run.Text, _baseFormat, 100000f, CellHeight * 2f);
        layout.Options = CanvasDrawTextOptions.EnableColorFont;

        if (run.Attributes.Flags.HasFlag(TextStyleFlags.Bold))
        {
            layout.SetFontWeight(0, run.Text.Length, FontWeights.Bold);
        }

        if (run.Attributes.Flags.HasFlag(TextStyleFlags.Italic))
        {
            layout.SetFontStyle(0, run.Text.Length, FontStyle.Italic);
        }

        if (run.Attributes.Flags.HasFlag(TextStyleFlags.Underline))
        {
            layout.SetUnderline(0, run.Text.Length, true);
        }

        if (run.Attributes.Flags.HasFlag(TextStyleFlags.Strikethrough))
        {
            layout.SetStrikethrough(0, run.Text.Length, true);
        }

        // Apply Khmer font explicitly to Khmer Unicode spans (U+1780..U+17FF, U+19E0..U+19FF)
        // so DirectWrite invokes Khmer OpenType GSUB/GPOS shaping (Coeng subscripts, split vowels).
        if (run.ContainsComplexScript)
        {
            ApplyKhmerFontSpans(layout, run.Text, _resolvedKhmerFont);
        }

        // Vertically center baseline inside the padded cell height so Khmer stacked glyphs don't clip.
        float textY = y + Math.Max(0f, (CellHeight - _options.FontSize * 1.25f) * 0.35f);
        ds.DrawTextLayout(layout, new Vector2(x, textY), fgColor);
    }

    private static void ApplyKhmerFontSpans(CanvasTextLayout layout, string text, string khmerFont)
    {
        int i = 0;
        while (i < text.Length)
        {
            if (IsKhmerChar(text[i]))
            {
                int start = i;
                while (i < text.Length && (IsKhmerChar(text[i]) || text[i] == '\u200B' || text[i] == '\u200C' || text[i] == '\u200D'))
                {
                    i++;
                }

                layout.SetFontFamily(start, i - start, khmerFont);
            }
            else
            {
                i++;
            }
        }
    }

    private static bool IsKhmerChar(char c) =>
        (c >= '\u1780' && c <= '\u17FF') || (c >= '\u19E0' && c <= '\u19FF');

    private void DrawCursor(CanvasDrawingSession ds, float x, float y, Color cursorColor)
    {
        switch (_options.CursorStyle)
        {
            case CursorStyle.Bar:
                ds.FillRectangle(new Rect(x, y + 2, 2.5f, CellHeight - 4), cursorColor);
                break;
            case CursorStyle.Underline:
                ds.FillRectangle(new Rect(x, y + CellHeight - 3, CellWidth, 2.5f), cursorColor);
                break;
            case CursorStyle.Block:
                var semi = Color.FromArgb(140, cursorColor.R, cursorColor.G, cursorColor.B);
                ds.FillRectangle(new Rect(x, y, CellWidth, CellHeight), semi);
                break;
        }
    }

    public void Dispose()
    {
        _baseFormat?.Dispose();
        _baseFormat = null;
    }
}
