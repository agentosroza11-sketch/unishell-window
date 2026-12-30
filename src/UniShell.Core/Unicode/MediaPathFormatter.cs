using System.Text;

namespace UniShell.Core.Unicode;

/// <summary>
/// Formats local media file paths (images, videos, Khmer Unicode paths) for clean pasting
/// into PowerShell and AI CLIs (opencode, claude, gemini, etc.).
/// </summary>
public static class MediaPathFormatter
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".tiff", ".ico"
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm", ".mov", ".mkv", ".avi", ".wmv", ".m4v"
    };

    public static bool IsImageFile(string path) => ImageExtensions.Contains(Path.GetExtension(path));
    public static bool IsVideoFile(string path) => VideoExtensions.Contains(Path.GetExtension(path));

    public static string FormatPathsForTerminal(IEnumerable<string> paths)
    {
        var sb = new StringBuilder();
        foreach (string raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string path = raw.Trim();
            bool needsQuotes = path.IndexOfAny([' ', '\t', '(', ')', '&', ';', '\'', '`', '$', '#', '[', ']']) >= 0;
            if (needsQuotes)
            {
                sb.Append('"').Append(path.Replace("\"", "\\\"")).Append('"');
            }
            else
            {
                sb.Append(path);
            }

            sb.Append(' ');
        }

        return sb.ToString();
    }
}
