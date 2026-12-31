using System.Globalization;
using System.Text;

namespace UniShell.Core.Unicode;

/// <summary>
/// Unicode and Khmer script helpers for grapheme clustering, Coeng subscript binding,
/// and terminal cell display width calculation.
/// </summary>
public static class UnicodeHelper
{
    public const int KhmerCoeng = 0x17D2; // ្ (Khmer Sign Coeng — forms subscript consonants)
    public const int ZeroWidthSpace = 0x200B;
    public const int ZeroWidthNonJoiner = 0x200C;
    public const int ZeroWidthJoiner = 0x200D;

    public static bool IsKhmer(Rune rune)
    {
        int v = rune.Value;
        return (v >= 0x1780 && v <= 0x17FF) || (v >= 0x19E0 && v <= 0x19FF);
    }

    public static bool IsKhmerBaseLetter(Rune rune)
    {
        int v = rune.Value;
        // Khmer consonants (U+1780..U+17A2) and independent vowels (U+17A3..U+17B3)
        return v >= 0x1780 && v <= 0x17B3;
    }

    public static bool IsKhmerCombiningOrDependent(Rune rune)
    {
        int v = rune.Value;
        // Inherent vowels, dependent vowels, signs, robat, coeng, atthacan
        return (v >= 0x17B4 && v <= 0x17D3) || v == 0x17DD;
    }

    public static bool IsCombiningMark(Rune rune)
    {
        UnicodeCategory cat = Rune.GetUnicodeCategory(rune);
        return cat == UnicodeCategory.NonSpacingMark
            || cat == UnicodeCategory.EnclosingMark
            || cat == UnicodeCategory.SpacingCombiningMark;
    }

    public static bool IsVariationSelector(Rune rune)
    {
        int v = rune.Value;
        return (v >= 0xFE00 && v <= 0xFE0F) || (v >= 0xE0100 && v <= 0xE01EF);
    }

    /// <summary>
    /// Determines whether <paramref name="nextRune"/> should attach to <paramref name="previousCluster"/>
    /// rather than occupying a new terminal cell. Handles Khmer Coeng + subscript consonant sequences
    /// (e.g. ក + ្ + ម -> ក្ម), Khmer dependent vowels/diacritics, Unicode combining marks,
    /// variation selectors, and Emoji ZWJ sequences.
    /// </summary>
    public static bool ShouldAttachToPreviousCluster(string previousCluster, Rune nextRune)
    {
        if (string.IsNullOrEmpty(previousCluster))
        {
            return false;
        }

        int v = nextRune.Value;

        // Zero-width space is a word break opportunity in Khmer; keep it attached or zero-width.
        if (v == ZeroWidthSpace || v == ZeroWidthNonJoiner || v == ZeroWidthJoiner)
        {
            return true;
        }

        if (v == KhmerCoeng || IsKhmerCombiningOrDependent(nextRune))
        {
            return true;
        }

        if (IsCombiningMark(nextRune) || IsVariationSelector(nextRune))
        {
            return true;
        }

        // Check the last rune of previousCluster.
        if (Rune.DecodeLastFromUtf16(previousCluster.AsSpan(), out Rune lastRune, out _) == System.Buffers.OperationStatus.Done)
        {
            // Khmer Coeng binds the immediately following consonant/independent vowel as a subscript.
            if (lastRune.Value == KhmerCoeng && IsKhmerBaseLetter(nextRune))
            {
                return true;
            }

            // Emoji ZWJ sequence continuation.
            if (lastRune.Value == ZeroWidthJoiner)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the terminal column width of a rune: 0 for combining/zero-width, 2 for wide CJK/Emoji, 1 otherwise.
    /// </summary>
    public static byte GetDisplayWidth(Rune rune)
    {
        int v = rune.Value;

        if (v == 0 || v == ZeroWidthSpace || v == ZeroWidthNonJoiner || v == ZeroWidthJoiner)
        {
            return 0;
        }

        if (v < 0x20 || (v >= 0x7F && v < 0xA0))
        {
            return 0;
        }

        if (IsCombiningMark(rune) || IsVariationSelector(rune) || v == KhmerCoeng)
        {
            return 0;
        }

        // East Asian Wide / Fullwidth and common Emoji blocks.
        if (IsWideRune(v))
        {
            return 2;
        }

        return 1;
    }

    /// <summary>
    /// Width of a rune when stored in the terminal screen grid. This follows the same
    /// wcwidth model used by ConPTY/Vim: non-spacing marks (Mn/Me) and Coeng are
    /// zero-width, while Khmer dependent vowels (Mc) and subscript consonants occupy
    /// their own cells. This keeps cursor addressing and partial redraws aligned with CLI TUIs.
    /// </summary>
    public static byte GetTerminalCellWidth(Rune rune)
    {
        int v = rune.Value;

        if (v == 0 || v == ZeroWidthSpace || v == ZeroWidthNonJoiner || v == ZeroWidthJoiner)
        {
            return 0;
        }

        if (v < 0x20 || (v >= 0x7F && v < 0xA0))
        {
            return 0;
        }

        UnicodeCategory cat = Rune.GetUnicodeCategory(rune);
        if (cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            || IsVariationSelector(rune) || v == KhmerCoeng)
        {
            return 0;
        }

        if (IsWideRune(v))
        {
            return 2;
        }

        return 1;
    }

    /// <summary>
    /// Determines whether a rune should be attached to the previous terminal cell.
    /// Spacing combining marks (Khmer dependent vowels) and subscript consonants are
    /// deliberately NOT attached so their cell width matches CLI/TUI cursor columns.
    /// </summary>
    public static bool ShouldAttachToPreviousTerminalCell(string previousCluster, Rune nextRune)
    {
        if (string.IsNullOrEmpty(previousCluster))
        {
            return false;
        }

        int v = nextRune.Value;
        if (v == ZeroWidthSpace || v == ZeroWidthNonJoiner || v == ZeroWidthJoiner)
        {
            return true;
        }

        if (v == KhmerCoeng)
        {
            return true;
        }

        UnicodeCategory cat = Rune.GetUnicodeCategory(nextRune);
        if (cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            || IsVariationSelector(nextRune))
        {
            return true;
        }

        if (Rune.DecodeLastFromUtf16(previousCluster.AsSpan(), out Rune lastRune, out _) == System.Buffers.OperationStatus.Done
            && lastRune.Value == ZeroWidthJoiner)
        {
            return true;
        }

        return false;
    }

    private static bool IsWideRune(int v)
    {
        return (v >= 0x1100 && v <= 0x115F)
            || v == 0x2329 || v == 0x232A
            || (v >= 0x2E80 && v <= 0xA4CF && v != 0x303F)
            || (v >= 0xAC00 && v <= 0xD7A3)
            || (v >= 0xF900 && v <= 0xFAFF)
            || (v >= 0xFE10 && v <= 0xFE19)
            || (v >= 0xFE30 && v <= 0xFE6F)
            || (v >= 0xFF00 && v <= 0xFF60)
            || (v >= 0xFFE0 && v <= 0xFFE6)
            || (v >= 0x1F300 && v <= 0x1FAFF)
            || (v >= 0x20000 && v <= 0x3FFFD);
    }

    /// <summary>
    /// Splits a string into Khmer-aware extended grapheme clusters.
    /// </summary>
    public static List<string> SplitIntoClusters(string text)
    {
        var clusters = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return clusters;
        }

        var current = new StringBuilder();
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (current.Length > 0 && ShouldAttachToPreviousCluster(current.ToString(), rune))
            {
                current.Append(rune.ToString());
            }
            else
            {
                if (current.Length > 0)
                {
                    clusters.Add(current.ToString());
                    current.Clear();
                }

                current.Append(rune.ToString());
            }
        }

        if (current.Length > 0)
        {
            clusters.Add(current.ToString());
        }

        return clusters;
    }

    public static bool ContainsKhmer(string text)
    {
        foreach (char c in text)
        {
            if ((c >= '\u1780' && c <= '\u17FF') || (c >= '\u19E0' && c <= '\u19FF'))
            {
                return true;
            }
        }

        return false;
    }
}
