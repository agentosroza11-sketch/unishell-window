using System.Text;
using UniShell.Core.Unicode;

namespace UniShell.Core.Terminal;

/// <summary>
/// Thread-safe, Unicode &amp; Khmer grapheme-cluster-aware terminal screen buffer with scrollback
/// and alternate screen support.
/// </summary>
public sealed class TerminalBuffer
{
    private readonly object _lock = new();
    private readonly int _maxScrollback;

    private TerminalCell[][] _primaryGrid;
    private TerminalCell[][] _altGrid;
    private readonly List<TerminalCell[]> _scrollback = new();
    private bool _usingAltScreen;

    private int _savedRow;
    private int _savedCol;
    private CellAttributes _savedAttributes = CellAttributes.Default;

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public int CursorRow { get; private set; }
    public int CursorCol { get; private set; }
    public bool CursorVisible { get; set; } = true;
    public bool BracketedPasteMode { get; set; }
    public bool ApplicationCursorKeys { get; set; }
    /// <summary>
    /// DEC Private Mode ?2026 (Synchronized Output): batches redraw notifications until disabled
    /// so modern TUIs (opencode, unino, vim) render flicker-free.
    /// </summary>
    public bool SynchronizedOutput { get; set; }
    /// <summary>
    /// DEC Private Mode ?2027 (Unicode Grapheme Clustering): advertised to modern TUIs.
    /// </summary>
    public bool GraphemeClusteringMode { get; set; } = true;
    /// <summary>
    /// XTerm mouse tracking mode (0 = off, 1000 = normal, 1002 = button, 1003 = any).
    /// </summary>
    public int MouseTrackingMode { get; set; }
    /// <summary>
    /// DEC Private Mode ?1006 (SGR extended mouse coordinates).
    /// </summary>
    public bool SgrMouseMode { get; set; }
    public bool IsMouseReportingEnabled => MouseTrackingMode != 0;

    // Kitty keyboard protocol requires independent stacks for the main and alternate screens.
    private const int MaxKittyKeyboardStackDepth = 16;
    private readonly List<int> _primaryKittyKeyboardStack = new();
    private readonly List<int> _altKittyKeyboardStack = new();
    private List<int> ActiveKittyKeyboardStack => _usingAltScreen ? _altKittyKeyboardStack : _primaryKittyKeyboardStack;

    public int KittyKeyboardFlags
    {
        get
        {
            List<int> stack = ActiveKittyKeyboardStack;
            return stack.Count > 0 ? stack[^1] : 0;
        }
    }

    public bool IsAlternateScreenActive => _usingAltScreen;

    public void PushKittyKeyboardFlags(int flags)
    {
        List<int> stack = ActiveKittyKeyboardStack;
        // Stack is full: evict the OLDEST entry (index 0), not the most recent one.
        if (stack.Count >= MaxKittyKeyboardStackDepth)
        {
            stack.RemoveAt(0);
        }

        stack.Add(flags);
    }

    public void PopKittyKeyboardFlags(int count = 1)
    {
        List<int> stack = ActiveKittyKeyboardStack;
        for (int i = 0; i < count && stack.Count > 0; i++)
        {
            stack.RemoveAt(stack.Count - 1);
        }
    }

    /// <summary>
    /// Applies CSI = flags ; mode u without modifying the push/pop stack.
    /// mode 1 replaces all flags, mode 2 sets the given bits, mode 3 clears the given bits.
    /// </summary>
    public void SetKittyKeyboardFlags(int flags, int mode = 1)
    {
        int current = KittyKeyboardFlags;
        int next = mode switch
        {
            2 => current | flags,
            3 => current & ~flags,
            _ => flags
        };

        List<int> stack = ActiveKittyKeyboardStack;
        if (stack.Count == 0)
        {
            stack.Add(next);
        }
        else
        {
            stack[^1] = next;
        }
    }

    /// <summary>
    /// Resets transient terminal modes (RIS). Called by VtParser on ESC c.
    /// </summary>
    public void ResetModes()
    {
        CursorVisible = true;
        ApplicationCursorKeys = false;
        BracketedPasteMode = false;
        SynchronizedOutput = false;
        GraphemeClusteringMode = true;
        MouseTrackingMode = 0;
        SgrMouseMode = false;
        _primaryKittyKeyboardStack.Clear();
        _altKittyKeyboardStack.Clear();
    }
    public int ScrollTop { get; private set; }
    public int ScrollBottom { get; private set; }
    public CellAttributes CurrentAttributes { get; set; } = CellAttributes.Default;
    public string? CurrentHyperlinkUri { get; set; }
    public string Title { get; private set; } = "UniShell — PowerShell";
    public string? WorkingDirectory { get; private set; }

    public int ScrollbackCount
    {
        get
        {
            lock (_lock)
            {
                return _usingAltScreen ? 0 : _scrollback.Count;
            }
        }
    }

    public event Action? BufferChanged;
    public event Action<string>? TitleChanged;
    public event Action<string>? WorkingDirectoryChanged;

    public TerminalBuffer(int columns = 120, int rows = 30, int maxScrollback = 2000)
    {
        Columns = Math.Max(1, columns);
        Rows = Math.Max(1, rows);
        _maxScrollback = Math.Max(0, maxScrollback);
        ScrollTop = 0;
        ScrollBottom = Rows - 1;

        _primaryGrid = CreateGrid(Rows, Columns);
        _altGrid = CreateGrid(Rows, Columns);
    }

    private TerminalCell[][] ActiveGrid => _usingAltScreen ? _altGrid : _primaryGrid;

    private static TerminalCell[][] CreateGrid(int rows, int cols)
    {
        var grid = new TerminalCell[rows][];
        for (int r = 0; r < rows; r++)
        {
            grid[r] = CreateEmptyRow(cols, CellAttributes.Default);
        }

        return grid;
    }

    private static TerminalCell[] CreateEmptyRow(int cols, CellAttributes attrs)
    {
        var row = new TerminalCell[cols];
        for (int c = 0; c < cols; c++)
        {
            row[c] = TerminalCell.Empty(attrs);
        }

        return row;
    }

    public void Resize(int newCols, int newRows)
    {
        newCols = Math.Max(1, newCols);
        newRows = Math.Max(1, newRows);

        lock (_lock)
        {
            if (newCols == Columns && newRows == Rows)
            {
                return;
            }

            _primaryGrid = ResizeGrid(_primaryGrid, newRows, newCols);
            _altGrid = ResizeGrid(_altGrid, newRows, newCols);

            Columns = newCols;
            Rows = newRows;
            ScrollTop = 0;
            ScrollBottom = Rows - 1;
            CursorRow = Math.Clamp(CursorRow, 0, Rows - 1);
            CursorCol = Math.Clamp(CursorCol, 0, Columns - 1);
        }

        BufferChanged?.Invoke();
    }

    private static TerminalCell[][] ResizeGrid(TerminalCell[][] oldGrid, int newRows, int newCols)
    {
        var next = CreateGrid(newRows, newCols);
        int copyRows = Math.Min(oldGrid.Length, newRows);
        for (int r = 0; r < copyRows; r++)
        {
            int copyCols = Math.Min(oldGrid[r].Length, newCols);
            Array.Copy(oldGrid[r], next[r], copyCols);
        }

        return next;
    }

    public void WriteRune(Rune rune)
    {
        lock (_lock)
        {
            var grid = ActiveGrid;

            // Attach zero-width combining marks (Mn/Me, variation selectors, ZWJ) to the
            // previous cell. Khmer Coeng stays zero-width here, while dependent vowels (Mc)
            // and subscript consonants occupy their own cells to match ConPTY/Vim wcwidth
            // and keep cursor addressing / partial redraws aligned. DirectWrite still shapes
            // the contiguous terminal run so Khmer syllables render as one orthographic unit.
            if (TryAttachToPreviousCell(grid, rune))
            {
                return;
            }

            byte width = UnicodeHelper.GetTerminalCellWidth(rune);
            if (width == 0)
            {
                return;
            }

            if (CursorCol >= Columns || (width == 2 && CursorCol + 1 >= Columns))
            {
                CursorCol = 0;
                LineFeedInternal();
            }

            grid[CursorRow][CursorCol] = new TerminalCell
            {
                Text = rune.ToString(),
                Attributes = CurrentAttributes,
                Width = width,
                HyperlinkUri = CurrentHyperlinkUri
            };

            if (width == 2 && CursorCol + 1 < Columns)
            {
                grid[CursorRow][CursorCol + 1] = TerminalCell.Continuation(CurrentAttributes, CurrentHyperlinkUri);
            }

            CursorCol += width;
        }
    }

    private bool TryAttachToPreviousCell(TerminalCell[][] grid, Rune rune)
    {
        int prevCol = CursorCol - 1;
        int prevRow = CursorRow;

        if (prevCol < 0)
        {
            return false;
        }

        if (prevCol >= Columns)
        {
            prevCol = Columns - 1;
        }

        // If previous cell is a wide-char continuation, step back to its lead cell.
        if (grid[prevRow][prevCol].Width == 0 && prevCol > 0)
        {
            prevCol--;
        }

        string prevText = grid[prevRow][prevCol].Text;
        if (string.IsNullOrEmpty(prevText) || prevText == " ")
        {
            return false;
        }

        if (!UnicodeHelper.ShouldAttachToPreviousTerminalCell(prevText, rune))
        {
            return false;
        }

        grid[prevRow][prevCol].Text = prevText + rune.ToString();
        return true;
    }

    public void CarriageReturn()
    {
        lock (_lock)
        {
            CursorCol = 0;
        }
    }

    public void LineFeed()
    {
        lock (_lock)
        {
            LineFeedInternal();
        }
    }

    private void LineFeedInternal()
    {
        if (CursorRow == ScrollBottom)
        {
            ScrollUpInternal(1);
        }
        else if (CursorRow < Rows - 1)
        {
            CursorRow++;
        }
    }

    public void ReverseIndex()
    {
        lock (_lock)
        {
            if (CursorRow == ScrollTop)
            {
                ScrollDownInternal(1);
            }
            else if (CursorRow > 0)
            {
                CursorRow--;
            }
        }
    }

    public void Backspace()
    {
        lock (_lock)
        {
            if (CursorCol > 0)
            {
                CursorCol--;
            }
        }
    }

    public void Tab()
    {
        lock (_lock)
        {
            int nextTab = ((CursorCol / 8) + 1) * 8;
            CursorCol = Math.Min(nextTab, Columns - 1);
        }
    }

    public void SetCursorPosition(int row, int col)
    {
        lock (_lock)
        {
            CursorRow = Math.Clamp(row, 0, Rows - 1);
            CursorCol = Math.Clamp(col, 0, Columns - 1);
        }
    }

    public void MoveCursorRelative(int dRow, int dCol)
    {
        lock (_lock)
        {
            CursorRow = Math.Clamp(CursorRow + dRow, 0, Rows - 1);
            CursorCol = Math.Clamp(CursorCol + dCol, 0, Columns - 1);
        }
    }

    public void SaveCursor()
    {
        lock (_lock)
        {
            _savedRow = CursorRow;
            _savedCol = CursorCol;
            _savedAttributes = CurrentAttributes;
        }
    }

    public void RestoreCursor()
    {
        lock (_lock)
        {
            CursorRow = Math.Clamp(_savedRow, 0, Rows - 1);
            CursorCol = Math.Clamp(_savedCol, 0, Columns - 1);
            CurrentAttributes = _savedAttributes;
        }
    }

    public void SetScrollRegion(int top, int bottom)
    {
        lock (_lock)
        {
            top = Math.Clamp(top, 0, Rows - 1);
            bottom = Math.Clamp(bottom, 0, Rows - 1);
            if (top < bottom)
            {
                ScrollTop = top;
                ScrollBottom = bottom;
                CursorRow = 0;
                CursorCol = 0;
            }
        }
    }

    public void EraseInDisplay(int mode)
    {
        lock (_lock)
        {
            var grid = ActiveGrid;
            switch (mode)
            {
                case 0: // Cursor to end
                    ClearRange(grid[CursorRow], CursorCol, Columns);
                    for (int r = CursorRow + 1; r < Rows; r++)
                    {
                        grid[r] = CreateEmptyRow(Columns, CurrentAttributes);
                    }
                    break;
                case 1: // Start to cursor
                    for (int r = 0; r < CursorRow; r++)
                    {
                        grid[r] = CreateEmptyRow(Columns, CurrentAttributes);
                    }
                    ClearRange(grid[CursorRow], 0, Math.Min(CursorCol + 1, Columns));
                    break;
                case 2: // Entire display
                    for (int r = 0; r < Rows; r++)
                    {
                        grid[r] = CreateEmptyRow(Columns, CurrentAttributes);
                    }
                    break;
                case 3: // Entire display + scrollback
                    for (int r = 0; r < Rows; r++)
                    {
                        grid[r] = CreateEmptyRow(Columns, CurrentAttributes);
                    }
                    if (!_usingAltScreen)
                    {
                        _scrollback.Clear();
                    }
                    break;
            }
        }
    }

    public void EraseInLine(int mode)
    {
        lock (_lock)
        {
            var row = ActiveGrid[CursorRow];
            switch (mode)
            {
                case 0:
                    ClearRange(row, CursorCol, Columns);
                    break;
                case 1:
                    ClearRange(row, 0, Math.Min(CursorCol + 1, Columns));
                    break;
                case 2:
                    ClearRange(row, 0, Columns);
                    break;
            }
        }
    }

    public void EraseCharacters(int count)
    {
        lock (_lock)
        {
            int end = Math.Min(Columns, CursorCol + Math.Max(1, count));
            ClearRange(ActiveGrid[CursorRow], CursorCol, end);
        }
    }

    public void InsertCharacters(int count)
    {
        lock (_lock)
        {
            count = Math.Max(1, count);
            var row = ActiveGrid[CursorRow];
            for (int c = Columns - 1; c >= CursorCol + count; c--)
            {
                row[c] = row[c - count];
            }
            ClearRange(row, CursorCol, Math.Min(Columns, CursorCol + count));
        }
    }

    public void DeleteCharacters(int count)
    {
        lock (_lock)
        {
            count = Math.Max(1, count);
            var row = ActiveGrid[CursorRow];
            for (int c = CursorCol; c < Columns - count; c++)
            {
                row[c] = row[c + count];
            }
            ClearRange(row, Math.Max(CursorCol, Columns - count), Columns);
        }
    }

    public void ScrollUp(int lines)
    {
        lock (_lock)
        {
            ScrollUpInternal(Math.Max(1, lines));
        }
    }

    public void ScrollDown(int lines)
    {
        lock (_lock)
        {
            ScrollDownInternal(Math.Max(1, lines));
        }
    }

    public void InsertLines(int count)
    {
        lock (_lock)
        {
            if (CursorRow < ScrollTop || CursorRow > ScrollBottom)
            {
                return;
            }

            count = Math.Max(1, count);
            var grid = ActiveGrid;
            for (int r = ScrollBottom; r >= CursorRow + count; r--)
            {
                grid[r] = grid[r - count];
            }
            for (int r = CursorRow; r < Math.Min(ScrollBottom + 1, CursorRow + count); r++)
            {
                grid[r] = CreateEmptyRow(Columns, CurrentAttributes);
            }
        }
    }

    public void DeleteLines(int count)
    {
        lock (_lock)
        {
            if (CursorRow < ScrollTop || CursorRow > ScrollBottom)
            {
                return;
            }

            count = Math.Max(1, count);
            var grid = ActiveGrid;
            for (int r = CursorRow; r <= ScrollBottom - count; r++)
            {
                grid[r] = grid[r + count];
            }
            for (int r = Math.Max(CursorRow, ScrollBottom - count + 1); r <= ScrollBottom; r++)
            {
                grid[r] = CreateEmptyRow(Columns, CurrentAttributes);
            }
        }
    }

    public void UseAlternateScreen(bool enable)
    {
        lock (_lock)
        {
            if (_usingAltScreen == enable)
            {
                return;
            }

            _usingAltScreen = enable;
            if (enable)
            {
                _altGrid = CreateGrid(Rows, Columns);
                CursorRow = 0;
                CursorCol = 0;
            }
        }
    }

    public void SetTitle(string title)
    {
        lock (_lock)
        {
            Title = title;
        }

        TitleChanged?.Invoke(title);
    }

    public void SetWorkingDirectory(string path)
    {
        lock (_lock)
        {
            WorkingDirectory = path;
        }

        WorkingDirectoryChanged?.Invoke(path);
    }

    public void NotifyChanged()
    {
        if (!SynchronizedOutput)
        {
            BufferChanged?.Invoke();
        }
    }

    public void ClearAll()
    {
        lock (_lock)
        {
            _scrollback.Clear();
            for (int r = 0; r < Rows; r++)
            {
                ActiveGrid[r] = CreateEmptyRow(Columns, CurrentAttributes);
            }
            CursorRow = 0;
            CursorCol = 0;
        }
        BufferChanged?.Invoke();
    }

    /// <summary>
    /// Searches scrollback + active screen for all lines containing <paramref name="query"/> (case-insensitive, UTF-8/Khmer safe).
    /// Returns list of (ScrollOffsetFromBottom, VisualRow) matches from newest to oldest.
    /// </summary>
    public List<(int ScrollOffsetFromBottom, int VisualRow)> FindMatches(string query)
    {
        var matches = new List<(int ScrollOffsetFromBottom, int VisualRow)>();
        if (string.IsNullOrEmpty(query))
        {
            return matches;
        }

        lock (_lock)
        {
            int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
            int totalLines = sbCount + Rows;
            var sb = new StringBuilder(Columns);

            for (int virtualIdx = totalLines - 1; virtualIdx >= 0; virtualIdx--)
            {
                TerminalCell[] row = virtualIdx < sbCount
                    ? _scrollback[virtualIdx]
                    : ActiveGrid[virtualIdx - sbCount];

                sb.Clear();
                for (int c = 0; c < row.Length; c++)
                {
                    if (row[c].Width == 0) continue;
                    sb.Append(row[c].Text);
                }

                if (sb.ToString().Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    int desiredOffset = Math.Clamp(sbCount - Math.Max(0, virtualIdx - Rows / 2), 0, sbCount);
                    int visualRow = Math.Clamp(virtualIdx - (sbCount - desiredOffset), 0, Rows - 1);
                    matches.Add((desiredOffset, visualRow));
                }
            }
        }

        return matches;
    }

    private void ScrollUpInternal(int lines)
    {
        var grid = ActiveGrid;
        bool fullScreenScroll = !_usingAltScreen && ScrollTop == 0 && ScrollBottom == Rows - 1;

        for (int i = 0; i < lines; i++)
        {
            if (fullScreenScroll && _maxScrollback > 0)
            {
                _scrollback.Add(grid[0]);
                if (_scrollback.Count > _maxScrollback)
                {
                    _scrollback.RemoveAt(0);
                }
            }

            for (int r = ScrollTop; r < ScrollBottom; r++)
            {
                grid[r] = grid[r + 1];
            }

            grid[ScrollBottom] = CreateEmptyRow(Columns, CurrentAttributes);
        }
    }

    private void ScrollDownInternal(int lines)
    {
        var grid = ActiveGrid;
        for (int i = 0; i < lines; i++)
        {
            for (int r = ScrollBottom; r > ScrollTop; r--)
            {
                grid[r] = grid[r - 1];
            }

            grid[ScrollTop] = CreateEmptyRow(Columns, CurrentAttributes);
        }
    }

    private void ClearRange(TerminalCell[] row, int startCol, int endCol)
    {
        startCol = Math.Clamp(startCol, 0, Columns);
        endCol = Math.Clamp(endCol, 0, Columns);
        for (int c = startCol; c < endCol; c++)
        {
            row[c] = TerminalCell.Empty(CurrentAttributes);
        }
    }

    /// <summary>
    /// Captures a snapshot of visible rows (accounting for scrollback offset) as styled text runs
    /// ready for DirectWrite / Win2D complex script shaping.
    /// </summary>
    public TerminalSnapshot CreateSnapshot(int scrollOffsetFromBottom = 0)
    {
        lock (_lock)
        {
            var grid = ActiveGrid;
            int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
            int clampedOffset = Math.Clamp(scrollOffsetFromBottom, 0, sbCount);

            var rowRuns = new List<StyledTextRun>[Rows];
            var sb = new StringBuilder(Columns * 2);

            for (int visualRow = 0; visualRow < Rows; visualRow++)
            {
                int virtualIndex = sbCount - clampedOffset + visualRow;
                TerminalCell[] row = virtualIndex < sbCount
                    ? _scrollback[virtualIndex]
                    : grid[virtualIndex - sbCount];

                rowRuns[visualRow] = BuildRunsForRow(row, sb);
            }

            return new TerminalSnapshot(
                Columns,
                Rows,
                CursorRow,
                CursorCol,
                CursorVisible && clampedOffset == 0,
                sbCount,
                clampedOffset,
                rowRuns);
        }
    }

    public string GetLineText(int visualRow, int scrollOffsetFromBottom = 0)
    {
        lock (_lock)
        {
            int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
            int clampedOffset = Math.Clamp(scrollOffsetFromBottom, 0, sbCount);
            int virtualIndex = sbCount - clampedOffset + visualRow;
            if (virtualIndex < 0 || virtualIndex >= sbCount + Rows)
            {
                return string.Empty;
            }

            TerminalCell[] row = virtualIndex < sbCount
                ? _scrollback[virtualIndex]
                : ActiveGrid[virtualIndex - sbCount];

            var sb = new StringBuilder(row.Length);
            for (int c = 0; c < row.Length; c++)
            {
                if (row[c].Width == 0)
                {
                    continue;
                }

                sb.Append(row[c].Text);
            }

            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// Returns the OSC 8 hyperlink URI and inclusive-start / exclusive-end column span on the
    /// clicked visual row if the cell is part of an OSC 8 hyperlink.
    /// </summary>
    public (string Uri, int StartCol, int EndCol)? GetHyperlinkAt(int visualRow, int col, int scrollOffsetFromBottom = 0)
    {
        lock (_lock)
        {
            TerminalCell[]? row = TryGetRowInternal(visualRow, scrollOffsetFromBottom);
            if (row is null || row.Length == 0)
            {
                return null;
            }

            int idx = Math.Clamp(col, 0, row.Length - 1);
            if (row[idx].Width == 0 && idx > 0)
            {
                idx--;
            }

            string? uri = row[idx].HyperlinkUri;
            if (string.IsNullOrEmpty(uri))
            {
                return null;
            }

            int start = idx;
            while (start > 0 && string.Equals(row[start - 1].HyperlinkUri, uri, StringComparison.Ordinal))
            {
                start--;
            }

            int end = idx + Math.Max(1, (int)row[idx].Width);
            while (end < row.Length && string.Equals(row[end].HyperlinkUri, uri, StringComparison.Ordinal))
            {
                end++;
            }

            return (uri, start, Math.Min(end, row.Length));
        }
    }

    /// <summary>
    /// Returns the contiguous styled run (identical foreground/background/flags, e.g. blue underlined text)
    /// containing the clicked cell, useful for resolving unquoted styled file paths that contain spaces.
    /// </summary>
    public TerminalStyledSpan? GetStyledSpanAt(int visualRow, int col, int scrollOffsetFromBottom = 0)
    {
        lock (_lock)
        {
            TerminalCell[]? row = TryGetRowInternal(visualRow, scrollOffsetFromBottom);
            if (row is null || row.Length == 0)
            {
                return null;
            }

            int idx = Math.Clamp(col, 0, row.Length - 1);
            if (row[idx].Width == 0 && idx > 0)
            {
                idx--;
            }

            CellAttributes attrs = row[idx].Attributes;
            int start = idx;
            while (start > 0 && row[start - 1].Attributes == attrs)
            {
                start--;
            }

            int end = idx + Math.Max(1, (int)row[idx].Width);
            while (end < row.Length && row[end].Attributes == attrs)
            {
                end++;
            }

            var sb = new StringBuilder(end - start);
            for (int c = start; c < Math.Min(end, row.Length); c++)
            {
                if (row[c].Width == 0)
                {
                    continue;
                }

                sb.Append(row[c].Text);
            }

            return new TerminalStyledSpan(sb.ToString(), start, Math.Min(end, row.Length), attrs);
        }
    }

    /// <summary>
    /// Builds a logical line around the clicked cell, joining soft-wrapped adjacent rows when text
    /// runs flush against the terminal margin, and records exact char-to-cell mappings so Khmer
    /// multi-code-unit clusters and wrapped file paths map accurately back to columns.
    /// </summary>
    public TerminalLogicalLine? GetLogicalLineAt(int visualRow, int col, int scrollOffsetFromBottom = 0)
    {
        lock (_lock)
        {
            int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
            int clampedOffset = Math.Clamp(scrollOffsetFromBottom, 0, sbCount);
            int totalLines = sbCount + Rows;
            int centerVirtual = sbCount - clampedOffset + visualRow;
            if (centerVirtual < 0 || centerVirtual >= totalLines)
            {
                return null;
            }

            int firstVirtual = centerVirtual;
            for (int step = 0; step < 4 && firstVirtual > 0; step++)
            {
                TerminalCell[] prevRow = GetVirtualRowInternal(firstVirtual - 1, sbCount);
                TerminalCell[] currRow = GetVirtualRowInternal(firstVirtual, sbCount);
                if (IsLikelySoftWrapped(prevRow, currRow))
                {
                    firstVirtual--;
                }
                else
                {
                    break;
                }
            }

            int lastVirtual = centerVirtual;
            for (int step = 0; step < 4 && lastVirtual + 1 < totalLines; step++)
            {
                TerminalCell[] currRow = GetVirtualRowInternal(lastVirtual, sbCount);
                TerminalCell[] nextRow = GetVirtualRowInternal(lastVirtual + 1, sbCount);
                if (IsLikelySoftWrapped(currRow, nextRow))
                {
                    lastVirtual++;
                }
                else
                {
                    break;
                }
            }

            var sb = new StringBuilder(Columns * (lastVirtual - firstVirtual + 1));
            var charRows = new List<int>(Columns);
            var charStartCols = new List<int>(Columns);
            var charEndCols = new List<int>(Columns);
            int clickedCharIndex = -1;

            for (int vIdx = firstVirtual; vIdx <= lastVirtual; vIdx++)
            {
                TerminalCell[] row = GetVirtualRowInternal(vIdx, sbCount);
                int vRow = vIdx - (sbCount - clampedOffset);
                int limit = vIdx == lastVirtual ? FindTrimmedRowLength(row) : row.Length;

                for (int c = 0; c < limit; c++)
                {
                    if (row[c].Width == 0)
                    {
                        continue;
                    }

                    int cellWidth = Math.Max(1, (int)row[c].Width);
                    int cellEnd = Math.Min(row.Length, c + cellWidth);
                    string cellText = string.IsNullOrEmpty(row[c].Text) ? " " : row[c].Text;

                    if (vRow == visualRow && clickedCharIndex < 0 && col >= c && col < cellEnd)
                    {
                        clickedCharIndex = sb.Length;
                    }

                    for (int k = 0; k < cellText.Length; k++)
                    {
                        sb.Append(cellText[k]);
                        charRows.Add(vRow);
                        charStartCols.Add(c);
                        charEndCols.Add(cellEnd);
                    }
                }
            }

            if (sb.Length == 0)
            {
                return null;
            }

            if (clickedCharIndex < 0)
            {
                return null;
            }

            return new TerminalLogicalLine(
                sb.ToString(),
                visualRow,
                clickedCharIndex,
                charRows.ToArray(),
                charStartCols.ToArray(),
                charEndCols.ToArray());
        }
    }

    private TerminalCell[]? TryGetRowInternal(int visualRow, int scrollOffsetFromBottom)
    {
        int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
        int clampedOffset = Math.Clamp(scrollOffsetFromBottom, 0, sbCount);
        int virtualIndex = sbCount - clampedOffset + visualRow;
        if (virtualIndex < 0 || virtualIndex >= sbCount + Rows)
        {
            return null;
        }

        return GetVirtualRowInternal(virtualIndex, sbCount);
    }

    private TerminalCell[] GetVirtualRowInternal(int virtualIndex, int sbCount) =>
        virtualIndex < sbCount
            ? _scrollback[virtualIndex]
            : ActiveGrid[virtualIndex - sbCount];

    private static bool IsLikelySoftWrapped(TerminalCell[] upperRow, TerminalCell[] lowerRow)
    {
        if (upperRow.Length == 0 || lowerRow.Length == 0)
        {
            return false;
        }

        int lastIdx = upperRow.Length - 1;
        if (upperRow[lastIdx].Width == 0 && lastIdx > 0)
        {
            lastIdx--;
        }

        bool upperEndsNonSpace = !string.IsNullOrWhiteSpace(upperRow[lastIdx].Text);
        bool lowerStartsNonSpace = !string.IsNullOrWhiteSpace(lowerRow[0].Text);
        return upperEndsNonSpace && lowerStartsNonSpace;
    }

    private static int FindTrimmedRowLength(TerminalCell[] row)
    {
        int end = row.Length;
        while (end > 0)
        {
            if (row[end - 1].Width == 0)
            {
                end--;
                continue;
            }

            if (string.IsNullOrWhiteSpace(row[end - 1].Text))
            {
                end--;
                continue;
            }

            break;
        }

        return end;
    }

    /// <summary>
    /// Returns the inclusive-start, exclusive-end column bounds (startCol, endCol) of the word/token
    /// at the clicked cell, for double-click word selection (English, paths, and Khmer tokens).
    /// </summary>
    public (int StartCol, int EndCol) GetWordBoundsAt(int visualRow, int col, int scrollOffsetFromBottom = 0)
    {
        lock (_lock)
        {
            int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
            int clampedOffset = Math.Clamp(scrollOffsetFromBottom, 0, sbCount);
            int virtualIndex = sbCount - clampedOffset + visualRow;
            if (virtualIndex < 0 || virtualIndex >= sbCount + Rows)
            {
                return (0, 0);
            }

            TerminalCell[] row = virtualIndex < sbCount
                ? _scrollback[virtualIndex]
                : ActiveGrid[virtualIndex - sbCount];

            if (row.Length == 0)
            {
                return (0, 0);
            }

            int idx = Math.Clamp(col, 0, row.Length - 1);
            if (row[idx].Width == 0 && idx > 0)
            {
                idx--;
            }

            bool clickedSeparator = IsWordSeparator(row[idx].Text);
            int start = idx;
            while (start > 0)
            {
                int prev = start - 1;
                if (row[prev].Width == 0 && prev > 0) prev--;
                if (IsWordSeparator(row[prev].Text) != clickedSeparator) break;
                start = prev;
            }

            int end = idx + Math.Max(1, (int)row[idx].Width);
            while (end < row.Length)
            {
                if (row[end].Width == 0)
                {
                    end++;
                    continue;
                }
                if (IsWordSeparator(row[end].Text) != clickedSeparator) break;
                end += Math.Max(1, (int)row[end].Width);
            }

            return (start, Math.Min(end, row.Length));
        }
    }

    private static bool IsWordSeparator(string cellText)
    {
        if (string.IsNullOrWhiteSpace(cellText))
        {
            return true;
        }

        if (cellText.Length == 1)
        {
            char c = cellText[0];
            return c is ' ' or '\t' or '"' or '\'' or '(' or ')' or '[' or ']' or '{' or '}' or '<' or '>' or ',' or ';' or '|';
        }

        return false;
    }

    public string ExtractSelectionText(int startRow, int startCol, int endRow, int endCol, int scrollOffsetFromBottom = 0)
    {
        if (startRow > endRow || (startRow == endRow && startCol > endCol))
        {
            (startRow, endRow) = (endRow, startRow);
            (startCol, endCol) = (endCol, startCol);
        }

        lock (_lock)
        {
            int sbCount = _usingAltScreen ? 0 : _scrollback.Count;
            int clampedOffset = Math.Clamp(scrollOffsetFromBottom, 0, sbCount);
            var result = new StringBuilder();

            for (int r = Math.Max(0, startRow); r <= Math.Min(Rows - 1, endRow); r++)
            {
                int virtualIndex = sbCount - clampedOffset + r;
                if (virtualIndex < 0 || virtualIndex >= sbCount + Rows)
                {
                    continue;
                }

                TerminalCell[] row = virtualIndex < sbCount
                    ? _scrollback[virtualIndex]
                    : ActiveGrid[virtualIndex - sbCount];

                int cStart = r == startRow ? Math.Clamp(startCol, 0, row.Length) : 0;
                int cEnd = r == endRow ? Math.Clamp(endCol, 0, row.Length) : row.Length;

                var line = new StringBuilder();
                for (int c = cStart; c < cEnd; c++)
                {
                    if (row[c].Width == 0)
                    {
                        continue;
                    }

                    line.Append(row[c].Text);
                }

                result.Append(line.ToString().TrimEnd());
                if (r < endRow)
                {
                    result.AppendLine();
                }
            }

            return result.ToString();
        }
    }

    private static List<StyledTextRun> BuildRunsForRow(TerminalCell[] row, StringBuilder sb)
    {
        var runs = new List<StyledTextRun>();
        if (row.Length == 0)
        {
            return runs;
        }

        int runStart = 0;
        CellAttributes runAttrs = row[0].Attributes;
        bool hasComplex = false;
        sb.Clear();

        for (int c = 0; c < row.Length; c++)
        {
            ref readonly TerminalCell cell = ref row[c];
            if (cell.Width == 0)
            {
                continue;
            }

            if (cell.Attributes != runAttrs && sb.Length > 0)
            {
                runs.Add(new StyledTextRun(runStart, c - runStart, sb.ToString(), runAttrs, hasComplex));
                sb.Clear();
                runStart = c;
                runAttrs = cell.Attributes;
                hasComplex = false;
            }
            else if (sb.Length == 0)
            {
                runStart = c;
                runAttrs = cell.Attributes;
            }

            string text = cell.Text;
            if (!hasComplex && (text.Length > 1 || UnicodeHelper.ContainsKhmer(text)))
            {
                hasComplex = true;
            }

            sb.Append(text);
        }

        if (sb.Length > 0)
        {
            runs.Add(new StyledTextRun(runStart, row.Length - runStart, sb.ToString(), runAttrs, hasComplex));
        }

        return runs;
    }
}

public sealed record TerminalSnapshot(
    int Columns,
    int Rows,
    int CursorRow,
    int CursorCol,
    bool CursorVisible,
    int ScrollbackCount,
    int ScrollOffset,
    List<StyledTextRun>[] RowRuns);
