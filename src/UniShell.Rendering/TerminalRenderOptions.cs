namespace UniShell.Rendering;

public enum AppThemeMode
{
    System,
    Dark,
    Light
}

public enum AppLanguage
{
    Khmer,
    English
}

public enum CursorStyle
{
    Bar,
    Block,
    Underline
}

public sealed class TerminalRenderOptions
{
    public AppThemeMode AppTheme { get; set; } = AppThemeMode.System;
    public AppLanguage Language { get; set; } = AppLanguage.Khmer;
    public bool ShowShortcutHintsBar { get; set; } = true;
    public string UiFontFamily { get; set; } = "Segoe UI";
    public string PrimaryFontFamily { get; set; } = "JetBrainsMono Nerd Font Mono";
    public string KhmerFontFamily { get; set; } = "AgentosUI";
    public float FontSize { get; set; } = 11f;
    /// <summary>
    /// Extra vertical line-height multiplier so stacked Khmer Coeng subscripts and above/below
    /// vowels render without top or bottom clipping.
    /// </summary>
    public float LineHeightMultiplier { get; set; } = 1.25f;
    public CursorStyle CursorStyle { get; set; } = CursorStyle.Bar;
    public ThemePalette Theme { get; set; } = ThemePalette.UniShellDark;
    public float HorizontalPadding { get; set; } = 10f;
    public float VerticalPadding { get; set; } = 8f;
}
