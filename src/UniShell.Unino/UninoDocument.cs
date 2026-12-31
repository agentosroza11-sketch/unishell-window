using System.Text;
using UniShell.Core.Unicode;

namespace UniShell.Unino;

/// <summary>
/// Khmer-Unicode-aware text buffer for UniNo (nano-style editor).
/// Cursor navigation operates on Khmer orthographic clusters (keeping Coeng subscripts
/// and dependent vowels intact), while Backspace removes one Unicode scalar value at a time
/// so mistyped Khmer vowels can be corrected naturally.
/// </summary>
public sealed class UninoDocument
{
    private readonly List<string> _lines = [string.Empty];
    private readonly Stack<(List<string> Lines, int Row, int Col)> _undoStack = new();
    private readonly Stack<(List<string> Lines, int Row, int Col)> _redoStack = new();
    private string _cutBuffer = string.Empty;

    public IReadOnlyList<string> Lines => _lines;
    public int Row { get; private set; }
    public int ClusterCol { get; private set; }
    public string? FilePath { get; private set; }
    public bool IsModified { get; private set; }

    public static UninoDocument LoadOrCreate(string? path)
    {
        var doc = new UninoDocument { FilePath = path };
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            string content = File.ReadAllText(path, Encoding.UTF8);
            string[] split = content.Replace("\r\n", "\n").Split('\n');
            doc._lines.Clear();
            doc._lines.AddRange(split);
            if (doc._lines.Count == 0)
            {
                doc._lines.Add(string.Empty);
            }
            doc.IsModified = false;
        }

        return doc;
    }

    public void Save(string? targetPath = null)
    {
        string path = !string.IsNullOrWhiteSpace(targetPath) ? targetPath : FilePath
            ?? throw new InvalidOperationException("No file path specified.");

        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(path, string.Join(Environment.NewLine, _lines), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        FilePath = path;
        IsModified = false;
    }

    public List<string> GetClusters(int row) => UnicodeHelper.SplitIntoClusters(_lines[row]);

    public int GetVisualColumn(int row, int clusterCol)
    {
        var clusters = GetClusters(row);
        int count = Math.Clamp(clusterCol, 0, clusters.Count);
        int width = 0;
        for (int i = 0; i < count; i++)
        {
            width += GetClusterWidth(clusters[i]);
        }
        return width;
    }

    public static int GetClusterWidth(string cluster)
    {
        if (string.IsNullOrEmpty(cluster))
        {
            return 0;
        }

        foreach (Rune r in cluster.EnumerateRunes())
        {
            byte w = UnicodeHelper.GetDisplayWidth(r);
            if (w > 0)
            {
                return w;
            }
        }

        return 1;
    }

    public static int GetVisualWidth(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int width = 0;
        foreach (string cluster in UnicodeHelper.SplitIntoClusters(text))
        {
            width += GetClusterWidth(cluster);
        }
        return width;
    }

    public static string ClipToVisualWidth(string text, int maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(text.Length);
        int used = 0;
        foreach (string cluster in UnicodeHelper.SplitIntoClusters(text))
        {
            int w = GetClusterWidth(cluster);
            if (used + w > maxWidth)
            {
                break;
            }
            sb.Append(cluster);
            used += w;
        }
        return sb.ToString();
    }

    public void InsertText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        PushUndo();
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value == '\r' || rune.Value == '\n')
            {
                InsertNewLineInternal();
                continue;
            }

            if (rune.Value == '\t')
            {
                InsertTextInternal("    ");
                continue;
            }

            InsertRuneInternal(rune);
        }

        IsModified = true;
    }

    private void InsertTextInternal(string ascii)
    {
        foreach (Rune r in ascii.EnumerateRunes())
        {
            InsertRuneInternal(r);
        }
    }

    private void InsertRuneInternal(Rune rune)
    {
        var clusters = GetClusters(Row);
        ClusterCol = Math.Clamp(ClusterCol, 0, clusters.Count);

        // If this rune is a Khmer Coeng (្), subscript consonant after Coeng, or dependent vowel,
        // attach it directly to the preceding cluster so Khmer syllables stay intact.
        if (ClusterCol > 0 && UnicodeHelper.ShouldAttachToPreviousCluster(clusters[ClusterCol - 1], rune))
        {
            clusters[ClusterCol - 1] += rune.ToString();
        }
        else
        {
            clusters.Insert(ClusterCol, rune.ToString());
            ClusterCol++;
        }

        _lines[Row] = string.Concat(clusters);
    }

    public void InsertNewLine()
    {
        PushUndo();
        InsertNewLineInternal();
        IsModified = true;
    }

    private void InsertNewLineInternal()
    {
        var clusters = GetClusters(Row);
        ClusterCol = Math.Clamp(ClusterCol, 0, clusters.Count);
        string left = string.Concat(clusters.Take(ClusterCol));
        string right = string.Concat(clusters.Skip(ClusterCol));
        _lines[Row] = left;
        _lines.Insert(Row + 1, right);
        Row++;
        ClusterCol = 0;
    }

    public void Backspace()
    {
        if (ClusterCol == 0 && Row == 0)
        {
            return;
        }

        PushUndo();
        if (ClusterCol > 0)
        {
            var clusters = GetClusters(Row);
            int idx = Math.Clamp(ClusterCol - 1, 0, clusters.Count - 1);
            string target = clusters[idx];

            // Remove the last Unicode scalar value (Rune) so mistyped Khmer vowels/signs
            // can be corrected without deleting the entire consonant + Coeng cluster.
            var runes = target.EnumerateRunes().ToList();
            if (runes.Count > 1)
            {
                clusters[idx] = string.Concat(runes.Take(runes.Count - 1).Select(r => r.ToString()));
            }
            else
            {
                clusters.RemoveAt(idx);
                ClusterCol--;
            }

            _lines[Row] = string.Concat(clusters);
        }
        else
        {
            string current = _lines[Row];
            _lines.RemoveAt(Row);
            Row--;
            ClusterCol = GetClusters(Row).Count;
            _lines[Row] += current;
        }

        IsModified = true;
    }

    public void DeleteForward()
    {
        var clusters = GetClusters(Row);
        if (ClusterCol < clusters.Count)
        {
            PushUndo();
            clusters.RemoveAt(ClusterCol);
            _lines[Row] = string.Concat(clusters);
            IsModified = true;
        }
        else if (Row < _lines.Count - 1)
        {
            PushUndo();
            _lines[Row] += _lines[Row + 1];
            _lines.RemoveAt(Row + 1);
            IsModified = true;
        }
    }

    public void MoveLeft()
    {
        if (ClusterCol > 0)
        {
            ClusterCol--;
        }
        else if (Row > 0)
        {
            Row--;
            ClusterCol = GetClusters(Row).Count;
        }
    }

    public void MoveRight()
    {
        int len = GetClusters(Row).Count;
        if (ClusterCol < len)
        {
            ClusterCol++;
        }
        else if (Row < _lines.Count - 1)
        {
            Row++;
            ClusterCol = 0;
        }
    }

    public void MoveUp()
    {
        if (Row > 0)
        {
            Row--;
            ClusterCol = Math.Min(ClusterCol, GetClusters(Row).Count);
        }
    }

    public void MoveDown()
    {
        if (Row < _lines.Count - 1)
        {
            Row++;
            ClusterCol = Math.Min(ClusterCol, GetClusters(Row).Count);
        }
    }

    public void MoveHome() => ClusterCol = 0;
    public void MoveEnd() => ClusterCol = GetClusters(Row).Count;

    public void MovePageUp(int pageLines)
    {
        Row = Math.Max(0, Row - Math.Max(1, pageLines));
        ClusterCol = Math.Min(ClusterCol, GetClusters(Row).Count);
    }

    public void MovePageDown(int pageLines)
    {
        Row = Math.Min(_lines.Count - 1, Row + Math.Max(1, pageLines));
        ClusterCol = Math.Min(ClusterCol, GetClusters(Row).Count);
    }

    public void CutLine()
    {
        PushUndo();
        _cutBuffer = _lines[Row];
        if (_lines.Count > 1)
        {
            _lines.RemoveAt(Row);
            if (Row >= _lines.Count)
            {
                Row = _lines.Count - 1;
            }
        }
        else
        {
            _lines[0] = string.Empty;
        }

        ClusterCol = Math.Min(ClusterCol, GetClusters(Row).Count);
        IsModified = true;
    }

    public void PasteLine()
    {
        if (_cutBuffer.Length == 0)
        {
            return;
        }

        PushUndo();
        _lines.Insert(Row, _cutBuffer);
        Row = Math.Min(_lines.Count - 1, Row + 1);
        ClusterCol = Math.Min(ClusterCol, GetClusters(Row).Count);
        IsModified = true;
    }

    public bool Search(string query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return false;
        }

        for (int offset = 0; offset < _lines.Count; offset++)
        {
            int r = (Row + offset) % _lines.Count;
            string line = _lines[r];
            int startCharIndex = offset == 0 ? GetCharIndexForCluster(r, ClusterCol + 1) : 0;
            if (startCharIndex > line.Length)
            {
                startCharIndex = line.Length;
            }

            int found = line.IndexOf(query, startCharIndex, StringComparison.OrdinalIgnoreCase);
            if (found >= 0)
            {
                Row = r;
                ClusterCol = GetClusterIndexForCharOffset(r, found);
                return true;
            }
        }

        return false;
    }

    public bool Undo()
    {
        if (_undoStack.Count == 0)
        {
            return false;
        }

        _redoStack.Push((new List<string>(_lines), Row, ClusterCol));
        var prev = _undoStack.Pop();
        _lines.Clear();
        _lines.AddRange(prev.Lines);
        Row = Math.Clamp(prev.Row, 0, _lines.Count - 1);
        ClusterCol = Math.Clamp(prev.Col, 0, GetClusters(Row).Count);
        IsModified = true;
        return true;
    }

    public bool Redo()
    {
        if (_redoStack.Count == 0)
        {
            return false;
        }

        _undoStack.Push((new List<string>(_lines), Row, ClusterCol));
        var next = _redoStack.Pop();
        _lines.Clear();
        _lines.AddRange(next.Lines);
        Row = Math.Clamp(next.Row, 0, _lines.Count - 1);
        ClusterCol = Math.Clamp(next.Col, 0, GetClusters(Row).Count);
        IsModified = true;
        return true;
    }

    private void PushUndo()
    {
        _undoStack.Push((new List<string>(_lines), Row, ClusterCol));
        _redoStack.Clear();
        if (_undoStack.Count > 200)
        {
            var trimmed = _undoStack.Take(150).Reverse().ToList();
            _undoStack.Clear();
            foreach (var item in trimmed)
            {
                _undoStack.Push(item);
            }
        }
    }

    private int GetCharIndexForCluster(int row, int clusterCol)
    {
        var clusters = GetClusters(row);
        int count = Math.Clamp(clusterCol, 0, clusters.Count);
        int chars = 0;
        for (int i = 0; i < count; i++)
        {
            chars += clusters[i].Length;
        }
        return chars;
    }

    private int GetClusterIndexForCharOffset(int row, int charOffset)
    {
        var clusters = GetClusters(row);
        int chars = 0;
        for (int i = 0; i < clusters.Count; i++)
        {
            if (chars >= charOffset)
            {
                return i;
            }
            chars += clusters[i].Length;
        }
        return clusters.Count;
    }
}
