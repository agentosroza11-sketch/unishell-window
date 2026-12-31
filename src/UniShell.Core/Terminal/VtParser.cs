using System.Text;

namespace UniShell.Core.Terminal;

/// <summary>
/// DEC VT100 / XTerm ANSI escape sequence state machine that feeds a <see cref="TerminalBuffer"/>.
/// Preserves UTF-16 surrogate pairs and full Unicode/Khmer code points without corruption.
/// </summary>
public sealed class VtParser
{
    private enum State
    {
        Ground,
        Escape,
        EscapeIntermediate,
        CsiEntry,
        CsiParam,
        OscString,
        OscEscape,
        IgnoreUntilSt
    }

    private readonly TerminalBuffer _buffer;
    private State _state = State.Ground;
    private readonly StringBuilder _csiParams = new();
    private char _csiPrivateMarker;
    private char _csiIntermediate;
    private readonly StringBuilder _oscBuffer = new();
    private char _pendingHighSurrogate;

    /// <summary>
    /// Raised when the child process queries terminal state (e.g. DSR \x1b[6n cursor position
    /// report, DA \x1b[c, DECRQM \x1b[?2027$p, or OSC 10/11 color queries) and expects a reply.
    /// </summary>
    public event Action<string>? ResponseRequested;

    /// <summary>
    /// Supplies the active terminal foreground RGB for OSC 10;? queries.
    /// </summary>
    public Func<(byte R, byte G, byte B)>? ForegroundColorProvider { get; set; }

    /// <summary>
    /// Supplies the active terminal background RGB for OSC 11;? queries.
    /// </summary>
    public Func<(byte R, byte G, byte B)>? BackgroundColorProvider { get; set; }

    public VtParser(TerminalBuffer buffer)
    {
        _buffer = buffer;
    }

    public void Feed(ReadOnlySpan<char> text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];

            // Reassemble UTF-16 surrogate pairs (e.g. Emoji, supplementary Unicode planes).
            if (_pendingHighSurrogate != '\0')
            {
                char high = _pendingHighSurrogate;
                _pendingHighSurrogate = '\0';
                if (char.IsLowSurrogate(ch))
                {
                    ProcessRune(new Rune(high, ch));
                    continue;
                }

                // Lone high surrogate fallback
                ProcessRune(Rune.ReplacementChar);
            }

            if (char.IsHighSurrogate(ch))
            {
                _pendingHighSurrogate = ch;
                continue;
            }

            if (char.IsLowSurrogate(ch))
            {
                ProcessRune(Rune.ReplacementChar);
                continue;
            }

            ProcessRune(new Rune(ch));
        }

        _buffer.NotifyChanged();
    }

    private void ProcessRune(Rune rune)
    {
        int cp = rune.Value;

        switch (_state)
        {
            case State.Ground:
                HandleGround(rune, cp);
                break;

            case State.Escape:
                HandleEscape(cp);
                break;

            case State.EscapeIntermediate:
                if (cp >= 0x30 && cp <= 0x7E)
                {
                    _state = State.Ground;
                }
                break;

            case State.CsiEntry:
                if (cp == '?' || cp == '>' || cp == '<' || cp == '=')
                {
                    _csiPrivateMarker = (char)cp;
                    _state = State.CsiParam;
                }
                else
                {
                    _state = State.CsiParam;
                    HandleCsiParam(cp);
                }
                break;

            case State.CsiParam:
                HandleCsiParam(cp);
                break;

            case State.OscString:
                if (cp == 0x07) // BEL terminates OSC
                {
                    ExecuteOsc();
                    _state = State.Ground;
                }
                else if (cp == 0x1B) // Possible ST (ESC \)
                {
                    _state = State.OscEscape;
                }
                else
                {
                    _oscBuffer.Append(rune.ToString());
                }
                break;

            case State.OscEscape:
                if (cp == '\\')
                {
                    ExecuteOsc();
                    _state = State.Ground;
                }
                else
                {
                    _state = State.Escape;
                    HandleEscape(cp);
                }
                break;

            case State.IgnoreUntilSt:
                if (cp == 0x07 || cp == '\\')
                {
                    _state = State.Ground;
                }
                break;
        }
    }

    private void HandleGround(Rune rune, int cp)
    {
        switch (cp)
        {
            case 0x1B: // ESC
                _state = State.Escape;
                break;
            case '\r':
                _buffer.CarriageReturn();
                break;
            case '\n':
            case 0x0B:
            case 0x0C:
                _buffer.LineFeed();
                break;
            case '\b':
                _buffer.Backspace();
                break;
            case '\t':
                _buffer.Tab();
                break;
            case 0x07: // BEL
            case 0x00: // NUL
                break;
            default:
                if (cp >= 0x20 || cp >= 0x80)
                {
                    _buffer.WriteRune(rune);
                }
                break;
        }
    }

    private void HandleEscape(int cp)
    {
        switch (cp)
        {
            case '[':
                _csiParams.Clear();
                _csiPrivateMarker = '\0';
                _csiIntermediate = '\0';
                _state = State.CsiEntry;
                break;
            case ']':
                _oscBuffer.Clear();
                _state = State.OscString;
                break;
            case 'P': // DCS
            case '_': // APC
            case '^': // PM
                _state = State.IgnoreUntilSt;
                break;
            case '7':
                _buffer.SaveCursor();
                _state = State.Ground;
                break;
            case '8':
                _buffer.RestoreCursor();
                _state = State.Ground;
                break;
            case 'M': // Reverse Index
                _buffer.ReverseIndex();
                _state = State.Ground;
                break;
            case 'c': // RIS Full Reset
                _buffer.CurrentAttributes = CellAttributes.Default;
                _buffer.CurrentHyperlinkUri = null;
                _buffer.ResetModes();
                _buffer.EraseInDisplay(2);
                _buffer.SetCursorPosition(0, 0);
                _state = State.Ground;
                break;
            case '(' or ')' or '*' or '+' or '#' or ' ':
                _state = State.EscapeIntermediate;
                break;
            default:
                _state = State.Ground;
                break;
        }
    }

    private void HandleCsiParam(int cp)
    {
        if ((cp >= '0' && cp <= '9') || cp == ';' || cp == ':')
        {
            _csiParams.Append((char)cp);
        }
        else if (cp >= 0x20 && cp <= 0x2F)
        {
            _csiIntermediate = (char)cp;
        }
        else if (cp >= 0x40 && cp <= 0x7E)
        {
            ExecuteCsi((char)cp);
            _state = State.Ground;
        }
        else if (cp == 0x1B)
        {
            _state = State.Escape;
        }
    }

    private void ExecuteCsi(char finalChar)
    {
        int[] p = ParseParams(_csiParams.ToString());
        int P(int index, int defaultValue) =>
            index < p.Length && p[index] >= 0 ? p[index] : defaultValue;

        if (_csiPrivateMarker == '?')
        {
            ExecutePrivateMode(finalChar, p);
            return;
        }

        if (_csiPrivateMarker == '>')
        {
            if (finalChar == 'u') // Kitty keyboard protocol push flags
            {
                _buffer.PushKittyKeyboardFlags(P(0, 0));
            }
            else if (finalChar == 'c') // Secondary DA
            {
                ResponseRequested?.Invoke("\x1b[>0;130;0c");
            }
            return;
        }

        if (_csiPrivateMarker == '<')
        {
            if (finalChar == 'u') // Kitty keyboard protocol pop flags
            {
                _buffer.PopKittyKeyboardFlags(Math.Max(1, P(0, 1)));
            }
            return;
        }

        if (_csiPrivateMarker == '=')
        {
            if (finalChar == 'u') // Kitty keyboard protocol set flags: CSI = flags ; mode u
            {
                _buffer.SetKittyKeyboardFlags(P(0, 0), P(1, 1));
            }
            return;
        }

        switch (finalChar)
        {
            case 'A': // CUU - Cursor Up
                _buffer.MoveCursorRelative(-Math.Max(1, P(0, 1)), 0);
                break;
            case 'B': // CUD - Cursor Down
                _buffer.MoveCursorRelative(Math.Max(1, P(0, 1)), 0);
                break;
            case 'C': // CUF - Cursor Forward
                _buffer.MoveCursorRelative(0, Math.Max(1, P(0, 1)));
                break;
            case 'D': // CUB - Cursor Backward
                _buffer.MoveCursorRelative(0, -Math.Max(1, P(0, 1)));
                break;
            case 'E': // CNL - Cursor Next Line
                _buffer.MoveCursorRelative(Math.Max(1, P(0, 1)), 0);
                _buffer.CarriageReturn();
                break;
            case 'F': // CPL - Cursor Preceding Line
                _buffer.MoveCursorRelative(-Math.Max(1, P(0, 1)), 0);
                _buffer.CarriageReturn();
                break;
            case 'G': // CHA - Cursor Horizontal Absolute
                _buffer.SetCursorPosition(_buffer.CursorRow, P(0, 1) - 1);
                break;
            case 'H': // CUP - Cursor Position
            case 'f': // HVP
                _buffer.SetCursorPosition(P(0, 1) - 1, P(1, 1) - 1);
                break;
            case 'd': // VPA - Line Position Absolute
                _buffer.SetCursorPosition(P(0, 1) - 1, _buffer.CursorCol);
                break;
            case 'J': // ED - Erase in Display
                _buffer.EraseInDisplay(P(0, 0));
                break;
            case 'K': // EL - Erase in Line
                _buffer.EraseInLine(P(0, 0));
                break;
            case 'L': // IL - Insert Lines
                _buffer.InsertLines(P(0, 1));
                break;
            case 'M': // DL - Delete Lines
                _buffer.DeleteLines(P(0, 1));
                break;
            case '@': // ICH - Insert Characters
                _buffer.InsertCharacters(P(0, 1));
                break;
            case 'P': // DCH - Delete Characters
                _buffer.DeleteCharacters(P(0, 1));
                break;
            case 'X': // ECH - Erase Characters
                _buffer.EraseCharacters(P(0, 1));
                break;
            case 'S': // SU - Scroll Up
                _buffer.ScrollUp(P(0, 1));
                break;
            case 'T': // SD - Scroll Down
                _buffer.ScrollDown(P(0, 1));
                break;
            case 'r': // DECSTBM - Set Scrolling Region
                _buffer.SetScrollRegion(P(0, 1) - 1, P(1, _buffer.Rows) - 1);
                break;
            case 's':
                _buffer.SaveCursor();
                break;
            case 'u':
                _buffer.RestoreCursor();
                break;
            case 'm': // SGR - Select Graphic Rendition
                ExecuteSgr(p);
                break;
            case 'n': // DSR - Device Status Report (required by PSReadLine!)
                int dsrMode = P(0, 0);
                if (dsrMode == 5)
                {
                    ResponseRequested?.Invoke("\x1b[0n");
                }
                else if (dsrMode == 6)
                {
                    ResponseRequested?.Invoke($"\x1b[{_buffer.CursorRow + 1};{_buffer.CursorCol + 1}R");
                }
                break;
            case 'c': // DA - Device Attributes
                if (P(0, 0) == 0)
                {
                    ResponseRequested?.Invoke("\x1b[?1;0c");
                }
                break;
        }
    }

    private void ExecutePrivateMode(char finalChar, int[] parameters)
    {
        // Kitty keyboard protocol query: CSI ? u
        if (finalChar == 'u')
        {
            ResponseRequested?.Invoke($"\x1b[?{_buffer.KittyKeyboardFlags}u");
            return;
        }

        // DECRQM (Request Mode): CSI ? Ps $ p -> reply CSI ? Ps ; Pm $ y
        // Pm: 0=not recognized, 1=set, 2=reset
        if (finalChar == 'p' && _csiIntermediate == '$')
        {
            int mode = parameters.Length > 0 ? parameters[0] : 0;
            int status = mode switch
            {
                1 => _buffer.ApplicationCursorKeys ? 1 : 2,
                25 => _buffer.CursorVisible ? 1 : 2,
                1000 or 1002 or 1003 => _buffer.MouseTrackingMode == mode ? 1 : 2,
                1006 => _buffer.SgrMouseMode ? 1 : 2,
                47 or 1047 or 1049 => _buffer.IsAlternateScreenActive ? 1 : 2,
                2004 => _buffer.BracketedPasteMode ? 1 : 2,
                2026 => _buffer.SynchronizedOutput ? 1 : 2,
                2027 => _buffer.GraphemeClusteringMode ? 1 : 2,
                _ => 0
            };
            ResponseRequested?.Invoke($"\x1b[?{mode};{status}$y");
            return;
        }

        bool enable = finalChar == 'h';
        if (finalChar != 'h' && finalChar != 'l')
        {
            return;
        }

        foreach (int mode in parameters)
        {
            switch (mode)
            {
                case 1: // DECCKM - Application Cursor Keys (used by nano/vim)
                    _buffer.ApplicationCursorKeys = enable;
                    break;
                case 25: // DECTCEM - Cursor visibility
                    _buffer.CursorVisible = enable;
                    break;
                case 1000 or 1002 or 1003: // XTerm mouse tracking (opencode, superfile, vim, lazygit)
                    if (enable)
                    {
                        _buffer.MouseTrackingMode = mode;
                    }
                    else if (_buffer.MouseTrackingMode == mode)
                    {
                        _buffer.MouseTrackingMode = 0;
                    }
                    break;
                case 1006: // SGR extended mouse reporting
                    _buffer.SgrMouseMode = enable;
                    break;
                case 1049: // Alternate screen buffer + save/restore cursor
                    if (enable)
                    {
                        _buffer.SaveCursor();
                        _buffer.UseAlternateScreen(true);
                    }
                    else
                    {
                        _buffer.UseAlternateScreen(false);
                        _buffer.RestoreCursor();
                    }
                    break;
                case 47 or 1047:
                    _buffer.UseAlternateScreen(enable);
                    break;
                case 2004: // Bracketed paste mode
                    _buffer.BracketedPasteMode = enable;
                    break;
                case 2026: // Synchronized output (opencode / Ghostty / WezTerm flicker-free frames)
                    _buffer.SynchronizedOutput = enable;
                    if (!enable)
                    {
                        _buffer.NotifyChanged();
                    }
                    break;
                case 2027: // Unicode grapheme clustering mode
                    _buffer.GraphemeClusteringMode = enable;
                    break;
            }
        }
    }

    private void ExecuteSgr(int[] p)
    {
        if (p.Length == 0)
        {
            _buffer.CurrentAttributes = CellAttributes.Default;
            return;
        }

        var attrs = _buffer.CurrentAttributes;

        for (int i = 0; i < p.Length; i++)
        {
            int code = p[i] < 0 ? 0 : p[i];
            switch (code)
            {
                case 0:
                    attrs = CellAttributes.Default;
                    break;
                case 1:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Bold };
                    break;
                case 2:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Dim };
                    break;
                case 3:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Italic };
                    break;
                case 4:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Underline };
                    break;
                case 7:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Inverse };
                    break;
                case 8:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Invisible };
                    break;
                case 9:
                    attrs = attrs with { Flags = attrs.Flags | TextStyleFlags.Strikethrough };
                    break;
                case 22:
                    attrs = attrs with { Flags = attrs.Flags & ~(TextStyleFlags.Bold | TextStyleFlags.Dim) };
                    break;
                case 23:
                    attrs = attrs with { Flags = attrs.Flags & ~TextStyleFlags.Italic };
                    break;
                case 24:
                    attrs = attrs with { Flags = attrs.Flags & ~TextStyleFlags.Underline };
                    break;
                case 27:
                    attrs = attrs with { Flags = attrs.Flags & ~TextStyleFlags.Inverse };
                    break;
                case 28:
                    attrs = attrs with { Flags = attrs.Flags & ~TextStyleFlags.Invisible };
                    break;
                case 29:
                    attrs = attrs with { Flags = attrs.Flags & ~TextStyleFlags.Strikethrough };
                    break;
                case >= 30 and <= 37:
                    attrs = attrs with { Foreground = TerminalColor.FromIndex((byte)(code - 30)) };
                    break;
                case 38:
                    attrs = attrs with { Foreground = ParseExtendedColor(p, ref i) };
                    break;
                case 39:
                    attrs = attrs with { Foreground = TerminalColor.Default };
                    break;
                case >= 40 and <= 47:
                    attrs = attrs with { Background = TerminalColor.FromIndex((byte)(code - 40)) };
                    break;
                case 48:
                    attrs = attrs with { Background = ParseExtendedColor(p, ref i) };
                    break;
                case 49:
                    attrs = attrs with { Background = TerminalColor.Default };
                    break;
                case >= 90 and <= 97:
                    attrs = attrs with { Foreground = TerminalColor.FromIndex((byte)(code - 90 + 8)) };
                    break;
                case >= 100 and <= 107:
                    attrs = attrs with { Background = TerminalColor.FromIndex((byte)(code - 100 + 8)) };
                    break;
            }
        }

        _buffer.CurrentAttributes = attrs;
    }

    private static TerminalColor ParseExtendedColor(int[] p, ref int i)
    {
        if (i + 1 >= p.Length)
        {
            return TerminalColor.Default;
        }

        int mode = p[i + 1];
        if (mode == 5 && i + 2 < p.Length)
        {
            byte idx = (byte)Math.Clamp(p[i + 2], 0, 255);
            i += 2;
            return TerminalColor.FromIndex(idx);
        }

        if (mode == 2 && i + 4 < p.Length)
        {
            byte r = (byte)Math.Clamp(p[i + 2], 0, 255);
            byte g = (byte)Math.Clamp(p[i + 3], 0, 255);
            byte b = (byte)Math.Clamp(p[i + 4], 0, 255);
            i += 4;
            return TerminalColor.FromRgb(r, g, b);
        }

        return TerminalColor.Default;
    }

    private void ExecuteOsc()
    {
        string content = _oscBuffer.ToString();
        int sep = content.IndexOf(';');
        if (sep < 0)
        {
            return;
        }

        string cmd = content[..sep];
        string payload = content[(sep + 1)..];

        switch (cmd)
        {
            case "0" or "2":
                _buffer.SetTitle(payload);
                break;
            case "7":
                if (TerminalLinkDetector.TryExtractLocalPathFromFileUri(payload.Trim(), out string localDir, out _, out _)
                    && !string.IsNullOrWhiteSpace(localDir))
                {
                    _buffer.SetWorkingDirectory(localDir);
                }
                break;
            case "8":
                int uriSep = payload.IndexOf(';');
                if (uriSep >= 0)
                {
                    string uri = payload[(uriSep + 1)..].Trim();
                    _buffer.CurrentHyperlinkUri = string.IsNullOrEmpty(uri) ? null : uri;
                }
                else
                {
                    _buffer.CurrentHyperlinkUri = null;
                }
                break;
            case "9" when payload.StartsWith("9;", StringComparison.Ordinal):
                _buffer.SetWorkingDirectory(payload[2..]);
                break;
            case "10" when payload.Trim() == "?": // Foreground color query (opencode, vim, superfile)
                var fg = ForegroundColorProvider?.Invoke() ?? (229, 233, 240);
                ResponseRequested?.Invoke($"\x1b]10;rgb:{fg.R:x2}{fg.R:x2}/{fg.G:x2}{fg.G:x2}/{fg.B:x2}{fg.B:x2}\x1b\\");
                break;
            case "11" when payload.Trim() == "?": // Background color query (Dark/Light TUI auto-detect)
                var bg = BackgroundColorProvider?.Invoke() ?? (15, 17, 23);
                ResponseRequested?.Invoke($"\x1b]11;rgb:{bg.R:x2}{bg.R:x2}/{bg.G:x2}{bg.G:x2}/{bg.B:x2}{bg.B:x2}\x1b\\");
                break;
        }
    }

    private static int[] ParseParams(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return Array.Empty<int>();
        }

        string[] parts = raw.Split(';');
        int[] result = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            int colon = part.IndexOf(':');
            if (colon >= 0)
            {
                part = part[..colon];
            }

            result[i] = int.TryParse(part, out int val) ? val : -1;
        }

        return result;
    }
}
