using UniShell.Core.Profiles;
using Xunit;

namespace UniShell.Tests;

public sealed class OhMyPoshThemeManagerTests
{
    [Fact]
    public void UpdateProfileContent_ReplacesExistingThemeInPlace()
    {
        const string original = """
            oh-my-posh init pwsh | Invoke-Expression
            $themeDir = Split-Path $PROFILE -Parent
            $themePath = Join-Path $themeDir -ChildPath 'themes\clean-detailed.omp.json'
            if (Test-Path $themePath) {
                oh-my-posh init pwsh --config $themePath | Invoke-Expression
            }
            """;

        var newTheme = new OhMyPoshThemeInfo("catppuccin_mocha", "catppuccin_mocha.omp.json", @"C:\themes\catppuccin_mocha.omp.json");
        string updated = OhMyPoshThemeManager.UpdateProfileContent(original, newTheme);

        Assert.Contains(@"themes\catppuccin_mocha.omp.json", updated);
        Assert.DoesNotContain("clean-detailed.omp.json", updated);
    }

    [Fact]
    public void GetCurrentThemeFileName_ReadsActiveThemeFromProfileFile()
    {
        string tempProfile = Path.Combine(Path.GetTempPath(), $"omp-profile-{Guid.NewGuid():N}.ps1");
        try
        {
            File.WriteAllText(tempProfile, "$themePath = Join-Path $themeDir -ChildPath 'themes\\tokyo.omp.json'");
            string? current = OhMyPoshThemeManager.GetCurrentThemeFileName(tempProfile);
            Assert.Equal("tokyo.omp.json", current);
        }
        finally
        {
            if (File.Exists(tempProfile))
            {
                File.Delete(tempProfile);
            }
        }
    }
}
