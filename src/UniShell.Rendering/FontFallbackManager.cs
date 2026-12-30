using Microsoft.Graphics.Canvas.Text;

namespace UniShell.Rendering;

public sealed record KhmerFontSupportInfo(
    string FontFamily,
    bool HasBaseConsonants,
    bool HasCoengSubscript,
    bool HasDependentVowels,
    bool HasKhmerNumerals)
{
    public bool IsFullKhmerSupport =>
        HasBaseConsonants && HasCoengSubscript && HasDependentVowels && HasKhmerNumerals;

    public string Summary => IsFullKhmerSupport
        ? $"Full Khmer Unicode support ({FontFamily}: consonants, Coeng ្, vowels, numerals ០-៩)"
        : $"Partial/No Khmer support ({FontFamily})";
}

/// <summary>
/// Discovers installed system fonts via DirectWrite (CanvasFontSet), resolves
/// JetBrainsMono Nerd Font Mono / monospace + Khmer fallback fonts, and verifies
/// real Khmer Unicode glyph coverage via DirectWrite font faces.
/// </summary>
public static class FontFallbackManager
{
    public const string BundledFontDisplayName = "UniShell Mono Khmer (Bundled)";
    public const string BundledFontFamilyName = "UniShell Mono Khmer";

    public static string? GetBundledFontFilePath()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "UniShellMono-Khmer.ttf");
        return File.Exists(path) ? path : null;
    }

    public static string? GetBundledFontSpec()
    {
        string? path = GetBundledFontFilePath();
        return path is not null ? $"{path}#{BundledFontFamilyName}" : null;
    }

    public static bool IsBundledFontName(string? name) =>
        string.Equals(name, BundledFontDisplayName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, BundledFontFamilyName, StringComparison.OrdinalIgnoreCase);

    private static readonly string[] PreferredMonospaceFonts =
    [
        "JetBrainsMono Nerd Font Mono",
        "JetBrainsMono NFM",
        "JetBrainsMono Nerd Font",
        "JetBrainsMono NF",
        "JetBrainsMonoNL Nerd Font Mono",
        "JetBrainsMonoNL NFM",
        "Cascadia Mono",
        "Cascadia Code",
        "JetBrains Mono",
        "Consolas",
        "Segoe UI",
        "Courier New"
    ];

    private static readonly string[] PreferredKhmerFonts =
    [
        "AgentosUI",
        "AgentosUI-NumKh",
        "AgKhmerUI",
        "Noto Sans Khmer",
        "Kantumruy Pro",
        "Khmer OS Siemreap",
        "Khmer OS Battambang",
        "Khmer OS Content",
        "Khmer OS System",
        "Khmer OS",
        "Battambang",
        "Leelawadee UI",
        "Khmer UI",
        "DaunPenh",
        "MoolBoran"
    ];

    private static HashSet<string>? _installedFamilies;
    private static readonly Dictionary<string, KhmerFontSupportInfo> _khmerSupportCache = new(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlySet<string> GetInstalledFontFamilies()
    {
        if (_installedFamilies is not null)
        {
            return _installedFamilies;
        }

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using CanvasFontSet fontSet = CanvasFontSet.GetSystemFontSet();
            foreach (CanvasFontFace face in fontSet.Fonts)
            {
                foreach (var kv in face.FamilyNames)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value))
                    {
                        set.Add(kv.Value);
                    }
                }
            }
        }
        catch
        {
            set.Add("Consolas");
            set.Add("Leelawadee UI");
        }

        _installedFamilies = set;
        return set;
    }

    public static string ResolvePrimaryFont(string? preferred)
    {
        if (IsBundledFontName(preferred) && GetBundledFontSpec() is { } bundledSpec)
        {
            return bundledSpec;
        }

        var installed = GetInstalledFontFamilies();
        if (!string.IsNullOrWhiteSpace(preferred) && installed.Contains(preferred))
        {
            return preferred;
        }

        // Alias Nerd Font v3 long name <-> short Windows GDI/DirectWrite name
        if (string.Equals(preferred, "JetBrainsMono Nerd Font Mono", StringComparison.OrdinalIgnoreCase))
        {
            if (installed.Contains("JetBrainsMono NFM")) return "JetBrainsMono NFM";
            if (installed.Contains("JetBrainsMono NF")) return "JetBrainsMono NF";
            if (installed.Contains("JetBrainsMonoNL NFM")) return "JetBrainsMonoNL NFM";
        }

        foreach (string candidate in PreferredMonospaceFonts)
        {
            if (installed.Contains(candidate))
            {
                return candidate;
            }
        }

        return "Consolas";
    }

    public static string ResolveKhmerFont(string? preferred)
    {
        if (IsBundledFontName(preferred) && GetBundledFontSpec() is { } bundledSpec)
        {
            return bundledSpec;
        }

        var installed = GetInstalledFontFamilies();
        if (!string.IsNullOrWhiteSpace(preferred) && installed.Contains(preferred))
        {
            return preferred;
        }

        foreach (string candidate in PreferredKhmerFonts)
        {
            if (installed.Contains(candidate))
            {
                return candidate;
            }
        }

        return "Leelawadee UI";
    }

    public static IReadOnlyList<string> GetAvailableMonospaceFonts()
    {
        var installed = GetInstalledFontFamilies();
        var list = new List<string>();

        if (GetBundledFontFilePath() is not null)
        {
            list.Add(BundledFontDisplayName);
        }

        foreach (string candidate in PreferredMonospaceFonts)
        {
            if (installed.Contains(candidate) && !list.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(candidate);
            }
        }

        foreach (string family in installed.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            if ((family.Contains("JetBrains", StringComparison.OrdinalIgnoreCase)
                 || family.Contains("Nerd", StringComparison.OrdinalIgnoreCase)
                 || family.Contains("Mono", StringComparison.OrdinalIgnoreCase))
                && !list.Contains(family, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(family);
            }
        }

        if (list.Count == 0)
        {
            list.Add("Consolas");
        }

        return list;
    }

    public static IReadOnlyList<string> GetAvailableUiFonts()
    {
        var installed = GetInstalledFontFamilies();
        var list = new List<string>();
        string[] preferred =
        [
            "AgentosUI",
            "AgentosUI-NumKh",
            "Segoe UI Variable",
            "Segoe UI",
            "Noto Sans Khmer",
            "Kantumruy Pro",
            "Khmer OS Siemreap",
            "Khmer OS Battambang",
            "Leelawadee UI"
        ];

        foreach (string candidate in preferred)
        {
            if (installed.Contains(candidate) && !list.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(candidate);
            }
        }

        if (list.Count == 0)
        {
            list.Add("Segoe UI");
        }

        return list;
    }

    public static string ResolveUiFontStack(string? preferred)
    {
        string primary = string.IsNullOrWhiteSpace(preferred) ? "AgentosUI" : preferred.Trim();
        return $"{primary}, Segoe UI Variable, Segoe UI";
    }

    public static IReadOnlyList<string> GetAvailableKhmerFonts()
    {
        var installed = GetInstalledFontFamilies();
        var list = new List<string>();

        if (GetBundledFontFilePath() is not null)
        {
            list.Add(BundledFontDisplayName);
        }

        foreach (string candidate in PreferredKhmerFonts)
        {
            if (installed.Contains(candidate) && !list.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(candidate);
            }
        }

        foreach (string family in installed.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            if ((family.Contains("Khmer", StringComparison.OrdinalIgnoreCase)
                 || family.Contains("Agentos", StringComparison.OrdinalIgnoreCase))
                && !list.Contains(family, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(family);
            }
        }

        if (list.Count == 0)
        {
            list.Add("Leelawadee UI");
        }

        return list;
    }

    /// <summary>
    /// Verifies actual Khmer Unicode glyph coverage (U+1780 consonant, U+17D2 Coeng subscript,
    /// U+17C2 dependent vowel, U+17E0 Khmer digit) directly against DirectWrite font faces.
    /// </summary>
    public static KhmerFontSupportInfo CheckKhmerSupport(string fontFamily)
    {
        if (_khmerSupportCache.TryGetValue(fontFamily, out KhmerFontSupportInfo? cached))
        {
            return cached;
        }

        bool hasConsonant = false;
        bool hasCoeng = false;
        bool hasVowel = false;
        bool hasNumeral = false;

        try
        {
            if (IsBundledFontName(fontFamily) && GetBundledFontFilePath() is { } bundledPath)
            {
                using var bundledSet = new CanvasFontSet(new Uri(bundledPath));
                foreach (CanvasFontFace face in bundledSet.Fonts)
                {
                    hasConsonant |= face.HasCharacter(0x1780);
                    hasCoeng |= face.HasCharacter(0x17D2);
                    hasVowel |= face.HasCharacter(0x17C2);
                    hasNumeral |= face.HasCharacter(0x17E0);
                }
            }
            else
            {
                using CanvasFontSet fontSet = CanvasFontSet.GetSystemFontSet();
                foreach (CanvasFontFace face in fontSet.Fonts)
                {
                    bool matches = face.FamilyNames.Values.Any(v =>
                        string.Equals(v, fontFamily, StringComparison.OrdinalIgnoreCase));
                    if (!matches)
                    {
                        continue;
                    }

                    hasConsonant |= face.HasCharacter(0x1780); // ក
                    hasCoeng |= face.HasCharacter(0x17D2);     // ្ (Coeng)
                    hasVowel |= face.HasCharacter(0x17C2);     // ែ
                    hasNumeral |= face.HasCharacter(0x17E0);   // ០

                    if (hasConsonant && hasCoeng && hasVowel && hasNumeral)
                    {
                        break;
                    }
                }
            }
        }
        catch
        {
        }

        var result = new KhmerFontSupportInfo(fontFamily, hasConsonant, hasCoeng, hasVowel, hasNumeral);
        _khmerSupportCache[fontFamily] = result;
        return result;
    }
}
