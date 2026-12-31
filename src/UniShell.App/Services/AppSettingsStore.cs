using System.Text.Json;
using UniShell.Rendering;

namespace UniShell.App.Services;

/// <summary>
/// Persists UniShell user settings (WinUI 3 App Theme, Terminal Theme, Fonts, Khmer Line Height)
/// to %LOCALAPPDATA%\UniShell\settings.json.
/// </summary>
public static class AppSettingsStore
{
    private sealed class PersistedSettings
    {
        public string AppTheme { get; set; } = "System";
        public string Language { get; set; } = "Khmer";
        public bool ShowShortcutHintsBar { get; set; } = true;
        public string TerminalTheme { get; set; } = "UniShell Dark";
        public string UiFontFamily { get; set; } = "Segoe UI";
        public string PrimaryFontFamily { get; set; } = "JetBrainsMono Nerd Font Mono";
        public string KhmerFontFamily { get; set; } = "AgentosUI";
        public float FontSize { get; set; } = 11f;
        public float LineHeightMultiplier { get; set; } = 1.25f;
        public string CursorStyle { get; set; } = "Bar";
    }

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UniShell",
        "settings.json");

    public static void LoadInto(TerminalRenderOptions options)
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return;
            }

            string json = File.ReadAllText(SettingsPath);
            PersistedSettings? data = JsonSerializer.Deserialize<PersistedSettings>(json);
            if (data is null)
            {
                return;
            }

            if (Enum.TryParse<AppThemeMode>(data.AppTheme, ignoreCase: true, out var appTheme))
            {
                options.AppTheme = appTheme;
            }

            if (Enum.TryParse<AppLanguage>(data.Language, ignoreCase: true, out var lang))
            {
                options.Language = lang;
            }

            var palette = ThemePalette.BuiltInThemes.FirstOrDefault(t =>
                string.Equals(t.Name, data.TerminalTheme, StringComparison.OrdinalIgnoreCase));
            if (palette is not null)
            {
                options.Theme = palette;
            }

            if (!string.IsNullOrWhiteSpace(data.UiFontFamily))
            {
                options.UiFontFamily = data.UiFontFamily;
            }

            if (!string.IsNullOrWhiteSpace(data.PrimaryFontFamily))
            {
                options.PrimaryFontFamily = data.PrimaryFontFamily;
            }

            if (!string.IsNullOrWhiteSpace(data.KhmerFontFamily))
            {
                options.KhmerFontFamily = data.KhmerFontFamily;
            }

            options.ShowShortcutHintsBar = data.ShowShortcutHintsBar;
            options.FontSize = Math.Clamp(data.FontSize, 8f, 24f);
            options.LineHeightMultiplier = Math.Clamp(data.LineHeightMultiplier, 1.0f, 2.2f);

            if (Enum.TryParse<CursorStyle>(data.CursorStyle, ignoreCase: true, out var cursor))
            {
                options.CursorStyle = cursor;
            }
        }
        catch
        {
        }
    }

    public static void Save(TerminalRenderOptions options)
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsPath);
            if (dir is not null)
            {
                Directory.CreateDirectory(dir);
            }

            var data = new PersistedSettings
            {
                AppTheme = options.AppTheme.ToString(),
                Language = options.Language.ToString(),
                ShowShortcutHintsBar = options.ShowShortcutHintsBar,
                TerminalTheme = options.Theme.Name,
                UiFontFamily = options.UiFontFamily,
                PrimaryFontFamily = options.PrimaryFontFamily,
                KhmerFontFamily = options.KhmerFontFamily,
                FontSize = options.FontSize,
                LineHeightMultiplier = options.LineHeightMultiplier,
                CursorStyle = options.CursorStyle.ToString()
            };

            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
        }
    }
}
