using System.Text.RegularExpressions;

namespace UniShell.Core.Terminal;

public enum TerminalLinkKind
{
    WebUrl,
    LocalFile,
    LocalDirectory
}

public enum TerminalPathKind
{
    None,
    File,
    Directory
}

public sealed record TerminalStyledSpan(
    string Text,
    int StartCol,
    int EndCol,
    CellAttributes Attributes)
{
    public bool IsStyled =>
        Attributes.Foreground.Kind != TerminalColorKind.Default
        || Attributes.Flags.HasFlag(TextStyleFlags.Underline);
}

public sealed record TerminalLogicalLine(
    string Text,
    int ClickedVisualRow,
    int ClickedCharIndex,
    int[] CharRowMap,
    int[] CharStartColMap,
    int[] CharEndColMap)
{
    public (int StartCol, int EndCol) MapCharRangeToClickedRowColumns(int charStart, int charEnd, int fallbackCol)
    {
        int start = int.MaxValue;
        int end = -1;
        int clampedStart = Math.Clamp(charStart, 0, Text.Length);
        int clampedEnd = Math.Clamp(charEnd, clampedStart, Text.Length);

        for (int i = clampedStart; i < clampedEnd && i < CharRowMap.Length; i++)
        {
            if (CharRowMap[i] == ClickedVisualRow)
            {
                if (CharStartColMap[i] < start)
                {
                    start = CharStartColMap[i];
                }

                if (CharEndColMap[i] > end)
                {
                    end = CharEndColMap[i];
                }
            }
        }

        if (start == int.MaxValue || end <= start)
        {
            return (fallbackCol, fallbackCol + 1);
        }

        return (start, end);
    }
}

public sealed record TerminalLinkTarget(
    TerminalLinkKind Kind,
    string RawText,
    string ResolvedTarget,
    int StartCol,
    int EndCol,
    bool Exists = true,
    int? LineNumber = null,
    int? ColumnNumber = null)
{
    public string DisplayLabel
    {
        get
        {
            if (Kind == TerminalLinkKind.WebUrl)
            {
                return ResolvedTarget;
            }

            string trimmed = ResolvedTarget.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? ResolvedTarget : name;
        }
    }
}

/// <summary>
/// Detects and resolves clickable links in terminal output:
/// - OSC 8 hyperlinks (file://, https://, http://, local paths)
/// - HTTP/HTTPS URLs
/// - file:// URIs
/// - Windows absolute paths, home-relative (~/) paths, relative paths (tests/foo.cs, doc.pdf, image.png),
///   quoted paths with spaces, and styled/blue spans with optional :line:col or #L10-L20 suffixes.
/// </summary>
public static class TerminalLinkDetector
{
    private static readonly Regex HttpUrlRegex = new(
        @"https?://[^\s<>""'\)\]\}`]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FileUriRegex = new(
        @"file://[^\s<>""'\)\]\}`]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HashLineSuffixRegex = new(
        @"#L(?<line>\d+)(?:-L?\d+)?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ColonLineColSuffixRegex = new(
        @":(?<line>\d+)(?::(?<col>\d+))?$",
        RegexOptions.Compiled);

    private static readonly Regex ParenLineColSuffixRegex = new(
        @"\((?<line>\d+)(?:,(?<col>\d+))?\)$",
        RegexOptions.Compiled);

    public static TerminalPathKind DefaultPathProbe(string fullPath)
    {
        try
        {
            if (File.Exists(fullPath))
            {
                return TerminalPathKind.File;
            }

            if (Directory.Exists(fullPath))
            {
                return TerminalPathKind.Directory;
            }
        }
        catch
        {
        }

        return TerminalPathKind.None;
    }

    public static bool TryResolveOsc8Link(
        string uri,
        int startCol,
        int endCol,
        string? workingDirectory,
        out TerminalLinkTarget? target,
        string? fallbackWorkingDirectory = null,
        string? userProfile = null,
        Func<string, TerminalPathKind>? pathProbe = null,
        bool allowUncProbe = true)
    {
        target = null;
        if (string.IsNullOrWhiteSpace(uri))
        {
            return false;
        }

        string trimmed = uri.Trim();
        if (IsWebUrl(trimmed))
        {
            target = new TerminalLinkTarget(
                TerminalLinkKind.WebUrl,
                trimmed,
                trimmed,
                startCol,
                endCol,
                Exists: true);
            return true;
        }

        if (trimmed.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            if (TryExtractLocalPathFromFileUri(trimmed, out string localPath, out int? line, out int? col))
            {
                return TryBuildLocalTarget(
                    trimmed,
                    localPath,
                    startCol,
                    endCol,
                    workingDirectory,
                    fallbackWorkingDirectory,
                    userProfile,
                    pathProbe ?? DefaultPathProbe,
                    allowUncProbe,
                    allowMissingResult: true,
                    line,
                    col,
                    out target);
            }

            return false;
        }

        // Some tools emit raw file paths directly inside OSC 8 without the file:// prefix
        return TryBuildLocalTarget(
            trimmed,
            trimmed,
            startCol,
            endCol,
            workingDirectory,
            fallbackWorkingDirectory,
            userProfile,
            pathProbe ?? DefaultPathProbe,
            allowUncProbe,
            allowMissingResult: false,
            lineNumber: null,
            columnNumber: null,
            out target);
    }

    public static bool TryDetectLink(
        TerminalLogicalLine line,
        TerminalStyledSpan? styledSpan,
        int clickedCol,
        string? workingDirectory,
        out TerminalLinkTarget? target,
        string? fallbackWorkingDirectory = null,
        string? userProfile = null,
        Func<string, TerminalPathKind>? pathProbe = null,
        bool allowUncProbe = true)
    {
        target = null;
        if (string.IsNullOrEmpty(line.Text) || line.ClickedCharIndex < 0 || line.ClickedCharIndex >= line.Text.Length)
        {
            return false;
        }

        Func<string, TerminalPathKind> probe = pathProbe ?? DefaultPathProbe;

        // 1. HTTP / HTTPS URL under cursor
        foreach (Match match in HttpUrlRegex.Matches(line.Text))
        {
            int rawStart = match.Index;
            string cleaned = TrimTrailingUrlPunctuation(match.Value);
            int rawEnd = rawStart + cleaned.Length;
            if (line.ClickedCharIndex >= rawStart && line.ClickedCharIndex < rawEnd
                && Uri.TryCreate(cleaned, UriKind.Absolute, out _))
            {
                (int sCol, int eCol) = line.MapCharRangeToClickedRowColumns(rawStart, rawEnd, clickedCol);
                target = new TerminalLinkTarget(TerminalLinkKind.WebUrl, cleaned, cleaned, sCol, eCol, Exists: true);
                return true;
            }
        }

        // 2. file:// URI under cursor
        foreach (Match match in FileUriRegex.Matches(line.Text))
        {
            int rawStart = match.Index;
            string cleaned = TrimTrailingUrlPunctuation(match.Value);
            int rawEnd = rawStart + cleaned.Length;
            if (line.ClickedCharIndex >= rawStart && line.ClickedCharIndex < rawEnd
                && TryExtractLocalPathFromFileUri(cleaned, out string localPath, out int? lineNo, out int? colNo))
            {
                (int sCol, int eCol) = line.MapCharRangeToClickedRowColumns(rawStart, rawEnd, clickedCol);
                if (TryBuildLocalTarget(
                        cleaned,
                        localPath,
                        sCol,
                        eCol,
                        workingDirectory,
                        fallbackWorkingDirectory,
                        userProfile,
                        probe,
                        allowUncProbe,
                        allowMissingResult: false,
                        lineNo,
                        colNo,
                        out target))
                {
                    return true;
                }
            }
        }

        // 3. Quoted local path covering cursor (supports spaces: "C:\Users\My Docs\file.pdf")
        if (TryExtractQuotedSpan(line.Text, line.ClickedCharIndex, out string quotedText, out int qStart, out int qEnd))
        {
            (int sCol, int eCol) = line.MapCharRangeToClickedRowColumns(qStart, qEnd, clickedCol);
            if (TryBuildLocalTarget(
                    quotedText,
                    quotedText,
                    sCol,
                    eCol,
                    workingDirectory,
                    fallbackWorkingDirectory,
                    userProfile,
                    probe,
                    allowUncProbe,
                    allowMissingResult: false,
                    lineNumber: null,
                    columnNumber: null,
                    out target))
            {
                return true;
            }
        }

        // 4. Unquoted path token at cursor (handles ~/.gemini/.../file.png, tests/foo.cs, C:\a\b.pdf, ./a.png)
        if (TryExtractTokenAt(line.Text, line.ClickedCharIndex, out string token, out int tStart, out int tEnd))
        {
            if (TryResolveUnquotedCandidate(
                    token,
                    tStart,
                    tEnd,
                    line,
                    clickedCol,
                    workingDirectory,
                    fallbackWorkingDirectory,
                    userProfile,
                    probe,
                    allowUncProbe,
                    out target))
            {
                return true;
            }
        }

        // 5. Styled/blue run fallback (e.g. unquoted blue path with spaces: C:\Users\My Docs\report.pdf)
        if (styledSpan is { IsStyled: true } span && !string.IsNullOrWhiteSpace(span.Text))
        {
            string trimmedSpan = TrimWrapperPunctuation(span.Text.Trim(), out int leadTrim, out int trailTrim);
            if (!string.IsNullOrWhiteSpace(trimmedSpan) && LooksLikePathCandidate(trimmedSpan))
            {
                int sCol = Math.Min(span.EndCol, span.StartCol + leadTrim);
                int eCol = Math.Max(sCol + 1, span.EndCol - trailTrim);
                if (TryBuildLocalTarget(
                        trimmedSpan,
                        trimmedSpan,
                        sCol,
                        eCol,
                        workingDirectory,
                        fallbackWorkingDirectory,
                        userProfile,
                        probe,
                        allowUncProbe,
                        allowMissingResult: false,
                        lineNumber: null,
                        columnNumber: null,
                        out target))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool TryExtractLocalPathFromFileUri(
        string uriText,
        out string localPath,
        out int? lineNumber,
        out int? columnNumber)
    {
        localPath = string.Empty;
        lineNumber = null;
        columnNumber = null;

        if (string.IsNullOrWhiteSpace(uriText) || !uriText.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string cleaned = uriText.Trim();
        int hashIdx = cleaned.IndexOf('#');
        if (hashIdx >= 0)
        {
            string fragment = cleaned[hashIdx..];
            Match lm = HashLineSuffixRegex.Match(fragment);
            if (lm.Success && int.TryParse(lm.Groups["line"].Value, out int parsedLine))
            {
                lineNumber = parsedLine;
            }

            cleaned = cleaned[..hashIdx];
        }

        int queryIdx = cleaned.IndexOf('?');
        if (queryIdx >= 0)
        {
            cleaned = cleaned[..queryIdx];
        }

        if (Uri.TryCreate(cleaned, UriKind.Absolute, out Uri? parsed) && parsed.IsFile)
        {
            // OSC 7 / file URIs with a hostname + Windows drive letter (e.g. file://MY-PC/C:/Users/...)
            // must resolve to the local drive path (C:\Users\...) rather than \\MY-PC\C:\Users\...
            string unescapedAbsPath = Uri.UnescapeDataString(parsed.AbsolutePath);
            if (unescapedAbsPath.Length >= 3
                && unescapedAbsPath[0] == '/'
                && char.IsLetter(unescapedAbsPath[1])
                && unescapedAbsPath[2] == ':')
            {
                localPath = NormalizeWindowsPathSlashes(unescapedAbsPath[1..]);
                return true;
            }

            string candidate = parsed.LocalPath;
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                localPath = NormalizeWindowsPathSlashes(candidate);
                return true;
            }
        }

        // Fallback for non-standard file://C:/path or file:///C:/path strings
        string body = cleaned[5..]; // after "file:"
        if (body.StartsWith("///", StringComparison.Ordinal))
        {
            body = body[3..];
        }
        else if (body.StartsWith("//localhost/", StringComparison.OrdinalIgnoreCase))
        {
            body = body["//localhost/".Length..];
        }
        else if (body.StartsWith("//", StringComparison.Ordinal))
        {
            string afterSlashes = body[2..];
            if (afterSlashes.Length >= 2 && char.IsLetter(afterSlashes[0]) && afterSlashes[1] == ':')
            {
                body = afterSlashes;
            }
            else
            {
                // UNC: file://server/share/file.pdf -> \\server\share\file.pdf
                body = @"\\" + afterSlashes.Replace('/', '\\');
            }
        }

        if (body.Length >= 3 && body[0] == '/' && char.IsLetter(body[1]) && body[2] == ':')
        {
            body = body[1..];
        }

        try
        {
            body = Uri.UnescapeDataString(body);
        }
        catch
        {
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return false;
        }

        localPath = NormalizeWindowsPathSlashes(body);
        return true;
    }

    private static bool TryResolveUnquotedCandidate(
        string token,
        int tokenStart,
        int tokenEnd,
        TerminalLogicalLine line,
        int clickedCol,
        string? workingDirectory,
        string? fallbackWorkingDirectory,
        string? userProfile,
        Func<string, TerminalPathKind> probe,
        bool allowUncProbe,
        out TerminalLinkTarget? target)
    {
        target = null;
        string trimmed = TrimWrapperPunctuation(token, out int leadTrim, out int trailTrim);
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return false;
        }

        int adjStart = tokenStart + leadTrim;
        int adjEnd = tokenEnd - trailTrim;

        // Try direct candidate first, then progressively strip trailing punctuation (. , ; : ! ?)
        string candidate = trimmed;
        int candidateEnd = adjEnd;
        while (candidate.Length > 0)
        {
            if (LooksLikePathCandidate(candidate))
            {
                (int sCol, int eCol) = line.MapCharRangeToClickedRowColumns(adjStart, candidateEnd, clickedCol);
                if (TryBuildLocalTarget(
                        candidate,
                        candidate,
                        sCol,
                        eCol,
                        workingDirectory,
                        fallbackWorkingDirectory,
                        userProfile,
                        probe,
                        allowUncProbe,
                        allowMissingResult: false,
                        lineNumber: null,
                        columnNumber: null,
                        out target))
                {
                    return true;
                }
            }

            char last = candidate[^1];
            if (last is '.' or ',' or ';' or ':' or '!' or '?' or ')' or ']' or '}' or '>' or '\'' or '"')
            {
                candidate = candidate[..^1];
                candidateEnd--;
            }
            else
            {
                break;
            }
        }

        return false;
    }

    private static bool TryBuildLocalTarget(
        string rawText,
        string pathInput,
        int startCol,
        int endCol,
        string? workingDirectory,
        string? fallbackWorkingDirectory,
        string? userProfile,
        Func<string, TerminalPathKind> probe,
        bool allowUncProbe,
        bool allowMissingResult,
        int? lineNumber,
        int? columnNumber,
        out TerminalLinkTarget? target)
    {
        target = null;
        string candidate = pathInput.Trim();
        if (string.IsNullOrEmpty(candidate))
        {
            return false;
        }

        // First attempt exact path as-is
        if (TryProbeExpandedPath(candidate, workingDirectory, fallbackWorkingDirectory, userProfile, probe, allowUncProbe, out string resolved, out TerminalPathKind kind))
        {
            target = new TerminalLinkTarget(
                kind == TerminalPathKind.Directory ? TerminalLinkKind.LocalDirectory : TerminalLinkKind.LocalFile,
                rawText,
                resolved,
                startCol,
                endCol,
                Exists: true,
                LineNumber: lineNumber,
                ColumnNumber: columnNumber);
            return true;
        }

        // Attempt stripping #L10-L20, :line:col, or (line,col) suffixes
        string stripped = StripLocationSuffix(candidate, out int? parsedLine, out int? parsedCol);
        if (!string.Equals(stripped, candidate, StringComparison.Ordinal) && !string.IsNullOrEmpty(stripped))
        {
            if (TryProbeExpandedPath(stripped, workingDirectory, fallbackWorkingDirectory, userProfile, probe, allowUncProbe, out resolved, out kind))
            {
                target = new TerminalLinkTarget(
                    kind == TerminalPathKind.Directory ? TerminalLinkKind.LocalDirectory : TerminalLinkKind.LocalFile,
                    rawText,
                    resolved,
                    startCol,
                    endCol,
                    Exists: true,
                    LineNumber: lineNumber ?? parsedLine,
                    ColumnNumber: columnNumber ?? parsedCol);
                return true;
            }

            candidate = stripped;
            lineNumber ??= parsedLine;
            columnNumber ??= parsedCol;
        }

        if (allowMissingResult)
        {
            string expanded = ExpandSinglePath(candidate, workingDirectory ?? fallbackWorkingDirectory, userProfile);
            target = new TerminalLinkTarget(
                TerminalLinkKind.LocalFile,
                rawText,
                expanded,
                startCol,
                endCol,
                Exists: false,
                LineNumber: lineNumber,
                ColumnNumber: columnNumber);
            return true;
        }

        return false;
    }

    private static bool TryProbeExpandedPath(
        string rawPath,
        string? workingDirectory,
        string? fallbackWorkingDirectory,
        string? userProfile,
        Func<string, TerminalPathKind> probe,
        bool allowUncProbe,
        out string resolvedPath,
        out TerminalPathKind kind)
    {
        resolvedPath = string.Empty;
        kind = TerminalPathKind.None;

        string home = !string.IsNullOrWhiteSpace(userProfile)
            ? userProfile
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        string normalized = rawPath.Trim();
        if (normalized.Length == 0 || normalized.IndexOfAny(['<', '>', '|', '"', '*', '?']) >= 0)
        {
            return false;
        }

        // Expand ~ or ~/ or ~\
        if (normalized == "~")
        {
            normalized = home;
        }
        else if (normalized.StartsWith("~/", StringComparison.Ordinal) || normalized.StartsWith(@"~\", StringComparison.Ordinal))
        {
            normalized = Path.Combine(home, normalized[2..]);
        }

        normalized = NormalizeWindowsPathSlashes(normalized);

        // Avoid blocking the UI thread probing UNC network shares on Ctrl+hover
        if (!allowUncProbe && normalized.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return false;
        }

        // Absolute Windows drive path (C:\...) or UNC path (\\server\share\...)
        if (IsWindowsAbsolutePath(normalized))
        {
            try
            {
                string full = Path.GetFullPath(normalized);
                TerminalPathKind k = probe(full);
                if (k != TerminalPathKind.None)
                {
                    resolvedPath = full;
                    kind = k;
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        // Relative path: probe against current working directory, then fallback working directory
        string?[] baseDirs = [workingDirectory, fallbackWorkingDirectory];
        string? lastTried = null;
        foreach (string? baseDir in baseDirs)
        {
            if (string.IsNullOrWhiteSpace(baseDir)
                || string.Equals(baseDir, lastTried, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            lastTried = baseDir;
            try
            {
                string full = Path.GetFullPath(Path.Combine(baseDir, normalized));
                TerminalPathKind k = probe(full);
                if (k != TerminalPathKind.None)
                {
                    resolvedPath = full;
                    kind = k;
                    return true;
                }
            }
            catch
            {
            }
        }

        return false;
    }

    private static string ExpandSinglePath(string rawPath, string? baseDir, string? userProfile)
    {
        string home = !string.IsNullOrWhiteSpace(userProfile)
            ? userProfile
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        string normalized = rawPath.Trim();
        if (normalized == "~")
        {
            normalized = home;
        }
        else if (normalized.StartsWith("~/", StringComparison.Ordinal) || normalized.StartsWith(@"~\", StringComparison.Ordinal))
        {
            normalized = Path.Combine(home, normalized[2..]);
        }

        normalized = NormalizeWindowsPathSlashes(normalized);
        try
        {
            if (IsWindowsAbsolutePath(normalized))
            {
                return Path.GetFullPath(normalized);
            }

            if (!string.IsNullOrWhiteSpace(baseDir))
            {
                return Path.GetFullPath(Path.Combine(baseDir, normalized));
            }
        }
        catch
        {
        }

        return normalized;
    }

    private static string StripLocationSuffix(string path, out int? line, out int? col)
    {
        line = null;
        col = null;

        Match hashMatch = HashLineSuffixRegex.Match(path);
        if (hashMatch.Success)
        {
            if (int.TryParse(hashMatch.Groups["line"].Value, out int l))
            {
                line = l;
            }

            return path[..hashMatch.Index];
        }

        // Guard against stripping the drive colon in "C:"
        Match colonMatch = ColonLineColSuffixRegex.Match(path);
        if (colonMatch.Success && colonMatch.Index > 1)
        {
            if (int.TryParse(colonMatch.Groups["line"].Value, out int l))
            {
                line = l;
            }

            if (colonMatch.Groups["col"].Success && int.TryParse(colonMatch.Groups["col"].Value, out int c))
            {
                col = c;
            }

            return path[..colonMatch.Index];
        }

        Match parenMatch = ParenLineColSuffixRegex.Match(path);
        if (parenMatch.Success && parenMatch.Index > 0)
        {
            if (int.TryParse(parenMatch.Groups["line"].Value, out int l))
            {
                line = l;
            }

            if (parenMatch.Groups["col"].Success && int.TryParse(parenMatch.Groups["col"].Value, out int c))
            {
                col = c;
            }

            return path[..parenMatch.Index];
        }

        return path;
    }

    private static bool TryExtractQuotedSpan(string text, int index, out string content, out int contentStart, out int contentEnd)
    {
        content = string.Empty;
        contentStart = 0;
        contentEnd = 0;

        char[] quotes = ['"', '\'', '`'];
        foreach (char q in quotes)
        {
            int open = text.LastIndexOf(q, index);
            if (open < 0)
            {
                continue;
            }

            int close = text.IndexOf(q, open + 1);
            if (close > index && close > open + 1)
            {
                contentStart = open + 1;
                contentEnd = close;
                content = text[contentStart..contentEnd];
                return true;
            }
        }

        return false;
    }

    private static bool TryExtractTokenAt(string text, int index, out string token, out int start, out int end)
    {
        token = string.Empty;
        start = index;
        end = index;

        if (IsTokenDelimiter(text[index]))
        {
            return false;
        }

        while (start > 0 && !IsTokenDelimiter(text[start - 1]))
        {
            start--;
        }

        end = index + 1;
        while (end < text.Length && !IsTokenDelimiter(text[end]))
        {
            end++;
        }

        token = text[start..end];
        return token.Length > 0;
    }

    private static bool IsTokenDelimiter(char c) =>
        char.IsWhiteSpace(c) || c is '"' or '\'' or '`' or '(' or ')' or '[' or ']' or '{' or '}' or '<' or '>' or ',' or ';' or '|';

    private static string TrimWrapperPunctuation(string text, out int leadTrim, out int trailTrim)
    {
        leadTrim = 0;
        trailTrim = 0;
        int start = 0;
        int end = text.Length;

        while (start < end && text[start] is '(' or '[' or '{' or '<' or '"' or '\'' or '`')
        {
            start++;
            leadTrim++;
        }

        while (end > start && text[end - 1] is ')' or ']' or '}' or '>' or '"' or '\'' or '`' or ',' or ';')
        {
            end--;
            trailTrim++;
        }

        return text[start..end];
    }

    private static string TrimTrailingUrlPunctuation(string url)
    {
        string result = url;
        while (result.Length > 0)
        {
            char last = result[^1];
            if (last is '.' or ',' or ';' or ':' or '!' or '?')
            {
                result = result[..^1];
                continue;
            }

            if (last == ')' && result.Count(c => c == ')') > result.Count(c => c == '('))
            {
                result = result[..^1];
                continue;
            }

            break;
        }

        return result;
    }

    private static bool IsWebUrl(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikePathCandidate(string text)
    {
        if (text.Length < 2)
        {
            return false;
        }

        if (text.StartsWith("~/", StringComparison.Ordinal)
            || text.StartsWith(@"~\", StringComparison.Ordinal)
            || text.StartsWith("./", StringComparison.Ordinal)
            || text.StartsWith(@".\", StringComparison.Ordinal)
            || text.StartsWith("../", StringComparison.Ordinal)
            || text.StartsWith(@"..\", StringComparison.Ordinal)
            || text.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return true;
        }

        // Windows drive letter: C:\... or C:/...
        if (text.Length >= 3 && char.IsLetter(text[0]) && text[1] == ':' && (text[2] == '\\' || text[2] == '/'))
        {
            return true;
        }

        // Contains path separator or file extension dot (e.g. report.pdf, verify_mainwindow.png, tests/a.cs)
        if (text.IndexOf('/') >= 0 || text.IndexOf('\\') >= 0)
        {
            return true;
        }

        int dot = text.LastIndexOf('.');
        return dot > 0 && dot < text.Length - 1;
    }

    private static bool IsWindowsAbsolutePath(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal)
        || (path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/'));

    private static string NormalizeWindowsPathSlashes(string path) =>
        path.Replace('/', '\\');
}
