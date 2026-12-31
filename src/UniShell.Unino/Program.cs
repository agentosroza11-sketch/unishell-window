using System.Text;

namespace UniShell.Unino;

internal static class Program
{
    private enum Mode
    {
        Edit,
        PromptSave,
        PromptSearch,
        PromptExitConfirm,
        Help
    }

    public static int Main(string[] args)
    {
        string? filePath = args.Length > 0 ? args[0] : null;
        UninoDocument doc = UninoDocument.LoadOrCreate(filePath);

        using var vt = new VtConsole();
        int topRow = 0;
        Mode mode = Mode.Edit;
        bool exitAfterSave = false;
        string statusMessage = filePath is not null
            ? $"[ Opened {filePath} — UTF-8 & Khmer Unicode Ready ]"
            : "[ New Buffer — UTF-8 & Khmer Unicode Ready ]";
        string statusColor = "\x1b[36m"; // ANSI Cyan from active terminal theme
        var promptInput = new StringBuilder();
        bool running = true;

        while (running)
        {
            int width = vt.Width;
            int height = vt.Height;
            int bodyRows = Math.Max(1, height - 4); // 1 header + 1 status + 2 shortcut rows

            if (doc.Row < topRow) topRow = doc.Row;
            if (doc.Row >= topRow + bodyRows) topRow = doc.Row - bodyRows + 1;

            RenderScreen(vt, doc, topRow, width, height, bodyRows, mode, statusMessage, statusColor, promptInput.ToString());

            string chunk = vt.ReadChunk();
            if (string.IsNullOrEmpty(chunk))
            {
                break;
            }

            if (mode == Mode.Help)
            {
                mode = Mode.Edit;
                statusMessage = string.Empty;
                continue;
            }

            if (mode == Mode.PromptExitConfirm)
            {
                char c = char.ToUpperInvariant(chunk[0]);
                if (c == 'Y')
                {
                    if (string.IsNullOrWhiteSpace(doc.FilePath))
                    {
                        exitAfterSave = true;
                        mode = Mode.PromptSave;
                        promptInput.Clear();
                        statusMessage = "File Name to Write: ";
                    }
                    else
                    {
                        try
                        {
                            doc.Save();
                            running = false;
                        }
                        catch (Exception ex)
                        {
                            mode = Mode.Edit;
                            statusColor = "\x1b[31m";
                            statusMessage = $"[ Save error: {ex.Message} ]";
                        }
                    }
                }
                else if (c == 'N')
                {
                    running = false;
                }
                else if (c == 'C' || chunk[0] == '\x03' || chunk[0] == '\x1b')
                {
                    exitAfterSave = false;
                    mode = Mode.Edit;
                    statusColor = "\x1b[33m";
                    statusMessage = "[ Cancelled ]";
                }
                continue;
            }

            if (mode is Mode.PromptSave or Mode.PromptSearch)
            {
                HandlePromptInput(chunk, ref mode, ref running, ref exitAfterSave, promptInput, doc, ref statusMessage, ref statusColor);
                continue;
            }

            // Standard Edit Mode input parsing
            statusMessage = string.Empty;
            int i = 0;
            while (i < chunk.Length && running && mode == Mode.Edit)
            {
                char ch = chunk[i];

                // Escape sequences (Arrows, Home, End, Delete, PageUp, PageDown, Alt+U/E)
                if (ch == '\x1b')
                {
                    i += HandleEscapeSequence(chunk.AsSpan(i), doc, bodyRows, ref statusMessage, ref statusColor);
                    continue;
                }

                switch (ch)
                {
                    case '\x18': // Ctrl+X Exit
                        if (doc.IsModified)
                        {
                            mode = Mode.PromptExitConfirm;
                            statusColor = "\x1b[33m";
                            statusMessage = "Save modified buffer? (Y)es / (N)o / (C)ancel";
                        }
                        else
                        {
                            running = false;
                        }
                        i++;
                        break;

                    case '\x0f': // Ctrl+O Write Out (Save As)
                        exitAfterSave = false;
                        mode = Mode.PromptSave;
                        promptInput.Clear();
                        if (!string.IsNullOrWhiteSpace(doc.FilePath))
                        {
                            promptInput.Append(doc.FilePath);
                        }
                        statusMessage = "File Name to Write: ";
                        i++;
                        break;

                    case '\x13': // Ctrl+S Quick Save
                        if (string.IsNullOrWhiteSpace(doc.FilePath))
                        {
                            exitAfterSave = false;
                            mode = Mode.PromptSave;
                            promptInput.Clear();
                            statusMessage = "File Name to Write: ";
                        }
                        else
                        {
                            try
                            {
                                doc.Save();
                                statusColor = "\x1b[32m";
                                statusMessage = $"[ Saved {doc.Lines.Count} lines to {doc.FilePath} ]";
                            }
                            catch (Exception ex)
                            {
                                statusColor = "\x1b[31m";
                                statusMessage = $"[ Save error: {ex.Message} ]";
                            }
                        }
                        i++;
                        break;

                    case '\x17': // Ctrl+W Where Is (Search)
                        mode = Mode.PromptSearch;
                        promptInput.Clear();
                        statusMessage = "Search (UTF-8/Khmer): ";
                        i++;
                        break;

                    case '\x0b': // Ctrl+K Cut Line
                        doc.CutLine();
                        statusColor = "\x1b[33m";
                        statusMessage = "[ Cut line ]";
                        i++;
                        break;

                    case '\x15': // Ctrl+U Paste Line
                        doc.PasteLine();
                        statusColor = "\x1b[33m";
                        statusMessage = "[ Pasted line ]";
                        i++;
                        break;

                    case '\x07': // Ctrl+G Help
                        mode = Mode.Help;
                        i++;
                        break;

                    case '\x01': // Ctrl+A Home
                        doc.MoveHome();
                        i++;
                        break;

                    case '\x05': // Ctrl+E End
                        doc.MoveEnd();
                        i++;
                        break;

                    case '\x0c': // Ctrl+L Redraw
                        statusColor = "\x1b[36m";
                        statusMessage = "[ Refreshed ]";
                        i++;
                        break;

                    case '\r' or '\n':
                        doc.InsertNewLine();
                        i++;
                        break;

                    case '\x7f' or '\b': // Backspace
                        doc.Backspace();
                        i++;
                        break;

                    case '\t':
                        doc.InsertText("\t");
                        i++;
                        break;

                    default:
                        if (ch >= 0x20)
                        {
                            int start = i;
                            while (i < chunk.Length && chunk[i] >= 0x20 && chunk[i] != '\x7f')
                            {
                                i++;
                            }
                            doc.InsertText(chunk[start..i]);
                        }
                        else
                        {
                            i++;
                        }
                        break;
                }
            }
        }

        return 0;
    }

    private static void HandlePromptInput(
        string chunk,
        ref Mode mode,
        ref bool running,
        ref bool exitAfterSave,
        StringBuilder promptInput,
        UninoDocument doc,
        ref string statusMessage,
        ref string statusColor)
    {
        for (int i = 0; i < chunk.Length; i++)
        {
            char ch = chunk[i];

            // Ignore CSI/SS3 arrow escape sequences inside prompt instead of cancelling save
            if (ch == '\x1b')
            {
                if (i + 1 < chunk.Length && (chunk[i + 1] == '[' || chunk[i + 1] == 'O'))
                {
                    int k = i + 2;
                    while (k < chunk.Length && (chunk[k] < 0x40 || chunk[k] > 0x7E)) k++;
                    i = Math.Min(chunk.Length - 1, k);
                    continue;
                }

                // Standalone Escape cancels prompt
                exitAfterSave = false;
                mode = Mode.Edit;
                statusColor = "\x1b[33m";
                statusMessage = "[ Cancelled ]";
                return;
            }

            if (ch == '\x03') // Ctrl+C cancels prompt
            {
                exitAfterSave = false;
                mode = Mode.Edit;
                statusColor = "\x1b[33m";
                statusMessage = "[ Cancelled ]";
                return;
            }

            if (ch == '\r' || ch == '\n')
            {
                string val = promptInput.ToString().Trim();
                if (mode == Mode.PromptSave)
                {
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        try
                        {
                            doc.Save(val);
                            statusColor = "\x1b[32m";
                            statusMessage = $"[ Wrote {doc.Lines.Count} lines to {val} ]";
                            if (exitAfterSave)
                            {
                                running = false;
                            }
                        }
                        catch (Exception ex)
                        {
                            exitAfterSave = false;
                            statusColor = "\x1b[31m";
                            statusMessage = $"[ Save error: {ex.Message} ]";
                        }
                    }
                    else
                    {
                        exitAfterSave = false;
                        statusColor = "\x1b[33m";
                        statusMessage = "[ Cancelled ]";
                    }
                }
                else if (mode == Mode.PromptSearch)
                {
                    if (doc.Search(val))
                    {
                        statusColor = "\x1b[32m";
                        statusMessage = $"[ Found '{val}' at line {doc.Row + 1} ]";
                    }
                    else
                    {
                        statusColor = "\x1b[31m";
                        statusMessage = $"[ '{val}' not found ]";
                    }
                }

                mode = Mode.Edit;
                return;
            }

            if (ch == '\x7f' || ch == '\b')
            {
                if (promptInput.Length > 0)
                {
                    promptInput.Length--;
                }
            }
            else if (ch >= 0x20)
            {
                promptInput.Append(ch);
            }
        }
    }

    private static int HandleEscapeSequence(
        ReadOnlySpan<char> span,
        UninoDocument doc,
        int bodyRows,
        ref string statusMessage,
        ref string statusColor)
    {
        if (span.Length < 2)
        {
            return 1;
        }

        char second = span[1];

        // Alt + U (Undo) / Alt + E (Redo)
        if (second is 'u' or 'U')
        {
            statusColor = "\x1b[33m";
            statusMessage = doc.Undo() ? "[ Undo ]" : "[ Nothing to undo ]";
            return 2;
        }
        if (second is 'e' or 'E')
        {
            statusColor = "\x1b[33m";
            statusMessage = doc.Redo() ? "[ Redo ]" : "[ Nothing to redo ]";
            return 2;
        }

        // CSI (\x1b[...) or SS3 (\x1bO...)
        if (second == '[' || second == 'O')
        {
            if (span.Length < 3)
            {
                return span.Length;
            }

            switch (span[2])
            {
                case 'A': doc.MoveUp(); return 3;
                case 'B': doc.MoveDown(); return 3;
                case 'C': doc.MoveRight(); return 3;
                case 'D': doc.MoveLeft(); return 3;
                case 'H': doc.MoveHome(); return 3;
                case 'F': doc.MoveEnd(); return 3;
                case '3' when span.Length >= 4 && span[3] == '~':
                    doc.DeleteForward();
                    return 4;
                case '5' when span.Length >= 4 && span[3] == '~':
                    doc.MovePageUp(bodyRows);
                    return 4;
                case '6' when span.Length >= 4 && span[3] == '~':
                    doc.MovePageDown(bodyRows);
                    return 4;
            }

            int k = 2;
            while (k < span.Length && (span[k] < 0x40 || span[k] > 0x7E))
            {
                k++;
            }
            return Math.Min(span.Length, k + 1);
        }

        return 2;
    }

    private static void RenderScreen(
        VtConsole vt,
        UninoDocument doc,
        int topRow,
        int width,
        int height,
        int bodyRows,
        Mode mode,
        string statusMessage,
        string statusColor,
        string promptInput)
    {
        var sb = new StringBuilder(4096);
        sb.Append("\x1b[?2026h\x1b[?25l\x1b[H"); // Synchronized output + hide cursor & home

        // 1. Top Title Bar (uses terminal theme Inverse colors, Khmer visual width safe)
        string titleLeft = "  UniNo 1.3 (Khmer Unicode)";
        string titleCenter = string.IsNullOrWhiteSpace(doc.FilePath) ? "New Buffer" : Path.GetFileName(doc.FilePath);
        string titleRight = doc.IsModified ? "Modified  " : "UTF-8     ";
        string header = FormatHeader(titleLeft, titleCenter, titleRight, width);
        sb.Append("\x1b[7m").Append(header).Append("\x1b[0m\x1b[K\r\n");

        if (mode == Mode.Help)
        {
            RenderHelpBody(sb, bodyRows);
        }
        else
        {
            int gutterWidth = Math.Max(4, doc.Lines.Count.ToString().Length + 2);
            int maxLineWidth = Math.Max(1, width - gutterWidth);
            for (int r = 0; r < bodyRows; r++)
            {
                int docRow = topRow + r;
                if (docRow < doc.Lines.Count)
                {
                    string num = (docRow + 1).ToString().PadLeft(gutterWidth - 1);
                    // Uses ANSI Bright Black (90) from active terminal theme for line numbers
                    sb.Append("\x1b[90m").Append(num).Append(" \x1b[0m");
                    sb.Append(UninoDocument.ClipToVisualWidth(doc.Lines[docRow], maxLineWidth));
                }
                else
                {
                    sb.Append("\x1b[90m~\x1b[0m");
                }
                sb.Append("\x1b[K");
                if (r < bodyRows - 1)
                {
                    sb.Append("\r\n");
                }
            }
        }

        // 3. Status / Prompt Line (uses ANSI theme colors)
        sb.Append($"\x1b[{height - 2};1H\x1b[K");
        if (mode is Mode.PromptSave or Mode.PromptSearch)
        {
            sb.Append("\x1b[7m").Append(statusMessage).Append(promptInput).Append("\x1b[0m");
        }
        else if (!string.IsNullOrEmpty(statusMessage))
        {
            sb.Append(statusColor).Append(statusMessage).Append("\x1b[0m");
        }
        else
        {
            sb.Append($"\x1b[90mLn {doc.Row + 1}/{doc.Lines.Count}, Col {doc.ClusterCol + 1}  (UTF-8 Khmer)\x1b[0m");
        }

        // 4. Bottom 2-Row nano Shortcut Bar (uses terminal theme Inverse + Foreground)
        sb.Append($"\x1b[{height - 1};1H\x1b[K");
        sb.Append(ShortcutPill("^G", "Help")).Append("  ")
          .Append(ShortcutPill("^O", "Write Out")).Append("  ")
          .Append(ShortcutPill("^S", "Save")).Append("  ")
          .Append(ShortcutPill("^W", "Search")).Append("  ")
          .Append(ShortcutPill("^K", "Cut Line")).Append("  ")
          .Append(ShortcutPill("^U", "Paste"));

        sb.Append($"\x1b[{height};1H\x1b[K");
        sb.Append(ShortcutPill("^X", "Exit")).Append("  ")
          .Append(ShortcutPill("^A", "Line Start")).Append("  ")
          .Append(ShortcutPill("^E", "Line End")).Append("  ")
          .Append(ShortcutPill("M-U", "Undo")).Append("  ")
          .Append(ShortcutPill("M-E", "Redo"));

        // 5. Position Cursor (Khmer visual width aware in prompts & editor)
        if (mode is Mode.PromptSave or Mode.PromptSearch)
        {
            int promptCol = UninoDocument.GetVisualWidth(statusMessage) + UninoDocument.GetVisualWidth(promptInput) + 1;
            sb.Append($"\x1b[{height - 2};{Math.Clamp(promptCol, 1, width)}H");
        }
        else if (mode == Mode.Edit)
        {
            int gutterWidth = Math.Max(4, doc.Lines.Count.ToString().Length + 2);
            int screenRow = (doc.Row - topRow) + 2;
            int screenCol = gutterWidth + doc.GetVisualColumn(doc.Row, doc.ClusterCol) + 1;
            sb.Append($"\x1b[{Math.Clamp(screenRow, 2, height - 3)};{Math.Clamp(screenCol, 1, width)}H");
        }

        sb.Append("\x1b[?25h\x1b[?2026l"); // Show cursor + end synchronized output
        vt.Write(sb.ToString());
    }

    private static void RenderHelpBody(StringBuilder sb, int bodyRows)
    {
        string[] lines =
        [
            "\x1b[1;36m  UniNo 1.3 — Khmer Unicode Terminal Editor (nano-compatible)\x1b[0m",
            "",
            "  ^O / ^S     Save file (Write Out / Quick Save, UTF-8 without BOM)",
            "  ^X          Exit UniNo (prompts to save if modified)",
            "  ^W          Search text (supports Khmer Unicode & English)",
            "  ^K / ^U     Cut current line / Paste cut line",
            "  ^A / ^E     Jump to start / end of line",
            "  Alt+U / E   Undo / Redo",
            "  Arrows      Navigate smoothly across Khmer Coeng & vowel clusters",
            "",
            "  Copyright © by agentech — Developed by agentos",
            "",
            "\x1b[33m  Press any key to return to editing...\x1b[0m"
        ];

        for (int r = 0; r < bodyRows; r++)
        {
            if (r < lines.Length)
            {
                sb.Append(lines[r]);
            }
            sb.Append("\x1b[K");
            if (r < bodyRows - 1)
            {
                sb.Append("\r\n");
            }
        }
    }

    private static string ShortcutPill(string key, string label) =>
        $"\x1b[7m {key} \x1b[0m {label}";

    private static string FormatHeader(string left, string center, string right, int width)
    {
        int leftW = UninoDocument.GetVisualWidth(left);
        int centerW = UninoDocument.GetVisualWidth(center);
        int rightW = UninoDocument.GetVisualWidth(right);
        int remaining = Math.Max(0, width - leftW - centerW - rightW);
        int leftPad = remaining / 2;
        int rightPad = remaining - leftPad;
        string combined = left + new string(' ', leftPad) + center + new string(' ', rightPad) + right;
        return UninoDocument.ClipToVisualWidth(combined, width);
    }
}
