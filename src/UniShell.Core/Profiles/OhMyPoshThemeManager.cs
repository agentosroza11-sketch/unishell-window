using System.Text;
using System.Text.RegularExpressions;

namespace UniShell.Core.Profiles;

public sealed record OhMyPoshThemeInfo(string DisplayName, string FileName, string FullPath);

public sealed record OhMyPoshApplyResult(
    bool Success,
    string Message,
    string? ProfilePath = null,
    string? ReloadCommand = null);

/// <summary>
/// Discovers locally installed Oh My Posh themes and updates the user's
/// PowerShell profile (Microsoft.PowerShell_profile.ps1) when switching themes.
/// </summary>
public static partial class OhMyPoshThemeManager
{
    [GeneratedRegex(@"themes[\\/](?<file>[^'""\s\)]+\.omp\.(?:json|yaml))", RegexOptions.IgnoreCase)]
    private static partial Regex ThemesFolderRegex();

    [GeneratedRegex(@"--config\s+['""]?(?<path>[^'""\r\n|]+\.omp\.(?:json|yaml))['""]?", RegexOptions.IgnoreCase)]
    private static partial Regex ConfigFlagRegex();

    public static string ResolvePowerShellProfilePath()
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        string[] candidates =
        [
            Path.Combine(myDocs, "PowerShell", "Microsoft.PowerShell_profile.ps1"),
            Path.Combine(userProfile, "OneDrive", "Documents", "PowerShell", "Microsoft.PowerShell_profile.ps1"),
            Path.Combine(userProfile, "Documents", "PowerShell", "Microsoft.PowerShell_profile.ps1")
        ];

        foreach (string path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        // Default to MyDocuments\PowerShell\Microsoft.PowerShell_profile.ps1 if none exists yet.
        return candidates[0];
    }

    public static IReadOnlyList<OhMyPoshThemeInfo> DiscoverThemes(string? profilePath = null)
    {
        string resolvedProfile = profilePath ?? ResolvePowerShellProfilePath();
        string? profileDir = Path.GetDirectoryName(resolvedProfile);

        var searchDirs = new List<string>();
        if (!string.IsNullOrEmpty(profileDir))
        {
            searchDirs.Add(Path.Combine(profileDir, "themes"));
        }

        string? poshThemesEnv = Environment.GetEnvironmentVariable("POSH_THEMES_PATH");
        if (!string.IsNullOrWhiteSpace(poshThemesEnv))
        {
            searchDirs.Add(poshThemesEnv);
        }

        var results = new List<OhMyPoshThemeInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string dir in searchDirs)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (string file in Directory.EnumerateFiles(dir, "*.omp.*"))
            {
                string fileName = Path.GetFileName(file);
                if (!fileName.EndsWith(".omp.json", StringComparison.OrdinalIgnoreCase)
                    && !fileName.EndsWith(".omp.yaml", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!seen.Add(fileName))
                {
                    continue;
                }

                string displayName = StripOmpExtension(fileName);
                results.Add(new OhMyPoshThemeInfo(displayName, fileName, file));
            }
        }

        results.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.DisplayName, b.DisplayName));
        return results;
    }

    public static string? GetCurrentThemeFileName(string? profilePath = null)
    {
        string resolvedProfile = profilePath ?? ResolvePowerShellProfilePath();
        if (!File.Exists(resolvedProfile))
        {
            return null;
        }

        try
        {
            string content = File.ReadAllText(resolvedProfile, Encoding.UTF8);
            Match m = ThemesFolderRegex().Match(content);
            if (m.Success)
            {
                return m.Groups["file"].Value;
            }

            Match c = ConfigFlagRegex().Match(content);
            if (c.Success)
            {
                return Path.GetFileName(c.Groups["path"].Value);
            }
        }
        catch
        {
        }

        return null;
    }

    public static OhMyPoshApplyResult ApplyThemeToProfile(OhMyPoshThemeInfo theme, string? profilePath = null)
    {
        string resolvedProfile = profilePath ?? ResolvePowerShellProfilePath();

        try
        {
            string? dir = Path.GetDirectoryName(resolvedProfile);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string content = string.Empty;
            if (File.Exists(resolvedProfile))
            {
                File.Copy(resolvedProfile, resolvedProfile + ".unishell.bak", overwrite: true);
                content = File.ReadAllText(resolvedProfile, Encoding.UTF8);
            }

            string updated = UpdateProfileContent(content, theme);
            File.WriteAllText(resolvedProfile, updated, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            string reloadCmd = $"oh-my-posh init pwsh --config \"{theme.FullPath}\" | Invoke-Expression";
            return new OhMyPoshApplyResult(
                true,
                $"Updated {Path.GetFileName(resolvedProfile)} to '{theme.DisplayName}'.",
                resolvedProfile,
                reloadCmd);
        }
        catch (Exception ex)
        {
            return new OhMyPoshApplyResult(false, $"Failed to update profile: {ex.Message}", resolvedProfile);
        }
    }

    public static string UpdateProfileContent(string content, OhMyPoshThemeInfo theme)
    {
        // Case 1: Existing Join-Path / themes\<file>.omp.json pattern (preserves user's exact profile structure)
        if (ThemesFolderRegex().IsMatch(content))
        {
            return ThemesFolderRegex().Replace(content, $"themes\\{theme.FileName}", 1);
        }

        // Case 2: Existing --config <path>.omp.json pattern
        if (ConfigFlagRegex().IsMatch(content))
        {
            return ConfigFlagRegex().Replace(content, $"--config \"{theme.FullPath}\"", 1);
        }

        // Case 3: Append clean Oh My Posh init block
        string block = $$"""
            $themeDir = Split-Path $PROFILE -Parent
            $themePath = Join-Path $themeDir -ChildPath 'themes\{{theme.FileName}}'
            if (Test-Path $themePath) {
                oh-my-posh init pwsh --config $themePath | Invoke-Expression
            } else {
                oh-my-posh init pwsh --config "{{theme.FullPath}}" | Invoke-Expression
            }
            """;

        return string.IsNullOrWhiteSpace(content)
            ? block + Environment.NewLine
            : content.TrimEnd() + Environment.NewLine + Environment.NewLine + block + Environment.NewLine;
    }

    private static string StripOmpExtension(string fileName)
    {
        if (fileName.EndsWith(".omp.json", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^".omp.json".Length];
        }

        if (fileName.EndsWith(".omp.yaml", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^".omp.yaml".Length];
        }

        return fileName;
    }
}
