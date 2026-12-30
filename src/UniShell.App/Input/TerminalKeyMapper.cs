using Windows.System;

namespace UniShell.App.Input;

/// <summary>
/// Translates WinUI VirtualKey + modifier combinations into VT100/XTerm escape sequences,
/// including DECCKM application cursor keys and Alt/Meta combos used by nano and other TUIs.
/// </summary>
public static class TerminalKeyMapper
{
    public static string? MapKey(VirtualKey key, bool ctrl, bool alt, bool shift, bool applicationCursorKeys = false)
    {
        // Ctrl + A..Z -> ASCII control codes 0x01..0x1A (nano Ctrl+O/X/K/U/W/G, SIGINT Ctrl+C, etc.)
        if (ctrl && !alt && !shift && key >= VirtualKey.A && key <= VirtualKey.Z)
        {
            char ctrlChar = (char)(key - VirtualKey.A + 1);
            return ctrlChar.ToString();
        }

        // Alt/Meta + A..Z or 0..9 -> ESC + char (nano M-U Undo, M-E Redo, M-6 Copy, M-A Mark)
        if (alt && !ctrl)
        {
            if (key >= VirtualKey.A && key <= VirtualKey.Z)
            {
                char ch = (char)((shift ? 'A' : 'a') + (key - VirtualKey.A));
                return $"\x1b{ch}";
            }

            if (key >= VirtualKey.Number0 && key <= VirtualKey.Number9)
            {
                char ch = (char)('0' + (key - VirtualKey.Number0));
                return $"\x1b{ch}";
            }
        }

        if (ctrl && !alt && !shift)
        {
            switch (key)
            {
                case (VirtualKey)219: return "\x1b"; // Ctrl+[
                case (VirtualKey)220: return "\x1c"; // Ctrl+\
                case (VirtualKey)221: return "\x1d"; // Ctrl+]
                case VirtualKey.Space: return "\x00";
                case VirtualKey.Back: return "\x17";  // Ctrl+Backspace -> delete word
            }
        }

        string cursorPrefix = applicationCursorKeys ? "\x1bO" : "\x1b[";

        return key switch
        {
            VirtualKey.Enter => shift ? "\n" : "\r",
            VirtualKey.Back => "\x7f",
            VirtualKey.Tab => shift ? "\x1b[Z" : "\t",
            VirtualKey.Escape => "\x1b",
            VirtualKey.Up => $"{cursorPrefix}A",
            VirtualKey.Down => $"{cursorPrefix}B",
            VirtualKey.Right => $"{cursorPrefix}C",
            VirtualKey.Left => $"{cursorPrefix}D",
            VirtualKey.Home => "\x1b[H",
            VirtualKey.End => "\x1b[F",
            VirtualKey.Insert => "\x1b[2~",
            VirtualKey.Delete => "\x1b[3~",
            VirtualKey.PageUp => "\x1b[5~",
            VirtualKey.PageDown => "\x1b[6~",
            VirtualKey.F1 => "\x1bOP",
            VirtualKey.F2 => "\x1bOQ",
            VirtualKey.F3 => "\x1bOR",
            VirtualKey.F4 => "\x1bOS",
            VirtualKey.F5 => "\x1b[15~",
            VirtualKey.F6 => "\x1b[17~",
            VirtualKey.F7 => "\x1b[18~",
            VirtualKey.F8 => "\x1b[19~",
            VirtualKey.F9 => "\x1b[20~",
            VirtualKey.F10 => "\x1b[21~",
            VirtualKey.F11 => "\x1b[23~",
            VirtualKey.F12 => "\x1b[24~",
            _ => null
        };
    }
}
