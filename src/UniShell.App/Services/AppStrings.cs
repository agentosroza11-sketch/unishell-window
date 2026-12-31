using UniShell.Rendering;

namespace UniShell.App.Services;

/// <summary>
/// Centralized Khmer (default) and English localization strings for UniShell UI.
/// </summary>
public static class AppStrings
{
    public static AppLanguage Current { get; set; } = AppLanguage.Khmer;

    public static bool IsKhmer => Current == AppLanguage.Khmer;

    public static string T(string km, string en) => IsKhmer ? km : en;

    // Top bar & Window
    public static string WindowTitle => T("UniShell — PowerShell យូនីកូដ និងភាសាខ្មែរ", "UniShell — PowerShell Unicode & Khmer Terminal");
    public static string LanguageButtonLabel => IsKhmer ? "ខ្មែរ" : "EN";
    public static string LanguageTooltip => T("ប្តូរភាសា: ខ្មែរ / English", "Switch Language: Khmer / English");
    public static string GridLabel => T("ក្រឡា", "Grid");
    public static string GridTooltip => T("ក្រឡា Terminal ច្រើន (Ctrl+Shift+G)", "Multi-Terminal Grid (Ctrl+Shift+G)");
    public static string GridFlyoutTitle => T("ក្រឡា Terminal ច្រើន (ផ្ទាំងបច្ចុប្បន្ន)", "Multi-Terminal Grid (Current Tab)");
    public static string RowsHeader => T("ជួរដេក", "Rows");
    public static string ColsHeader => T("ជួរឈរ", "Cols");
    public static string ApplyCustomGrid => T("អនុវត្តក្រឡាផ្ទាល់ខ្លួន", "Apply Custom Grid");
    public static string ProfileMenuTooltip => T("ផ្ទាំងថ្មីតាម Profile (Ctrl+Shift+T)", "New Tab with Shell Profile (Ctrl+Shift+T)");
    public static string CommandPaletteTooltip => T("បញ្ជីពាក្យបញ្ជា (Ctrl+Shift+P)", "Command Palette (Ctrl+Shift+P)");
    public static string ShortcutsTooltip => T("ផ្លូវកាត់ក្តារចុច (Ctrl+Shift+?)", "Keyboard Shortcuts (Ctrl+Shift+?)");
    public static string SettingsTooltip => T("ការកំណត់ UniShell (Ctrl+,)", "UniShell Settings (Ctrl+,)");
    public static string FullscreenTooltip(bool isFull) => isFull
        ? T("ចាកចេញពីពេញអេក្រង់ (F11 / Alt+Enter)", "Exit Fullscreen (F11 / Alt+Enter)")
        : T("បង្ហាញពេញអេក្រង់ (F11 / Alt+Enter)", "Toggle Fullscreen (F11 / Alt+Enter)");
    public static string CommandPaletteTitle => T("បញ្ជីពាក្យបញ្ជា (Command Palette)", "Command Palette");
    public static string CommandPalettePlaceholder => T("ស្វែងរកពាក្យបញ្ជា ឬ Theme...", "Search commands or themes...");
    public static string HideHintsTooltip => T("លាក់របារជំនួយផ្លូវកាត់ (Ctrl+Shift+H)", "Hide hints bar (Ctrl+Shift+H to toggle)");

    // Bottom shortcut hints bar (paired with rounded keycap badges)
    public static string HintPalette => T("ពាក្យបញ្ជា", "Palette");
    public static string HintNewTab => T("ផ្ទាំងថ្មី", "New Tab");
    public static string HintGrid => T("ក្រឡា", "Grid");
    public static string HintSearch => T("ស្វែងរក", "Search");
    public static string HintUnino => T("unino ខ្មែរ", "unino Khmer");
    public static string HintFullscreen => T("ពេញអេក្រង់", "Fullscreen");
    public static string HintSettings => T("ការកំណត់", "Settings");

    // Theme tooltip
    public static string ThemeTooltip(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Dark => T("ផ្ទៃកម្មវិធី: ងងឹត (ចុចដើម្បីប្តូរ)", "App Theme: Dark (click to switch)"),
        AppThemeMode.Light => T("ផ្ទៃកម្មវិធី: ភ្លឺ (ចុចដើម្បីប្តូរ)", "App Theme: Light (click to switch)"),
        _ => T("ផ្ទៃកម្មវិធី: តាមប្រព័ន្ធ (ចុចដើម្បីប្តូរ)", "App Theme: System Default (click to switch)")
    };

    // Settings Dialog
    public static string SettingsTitle => T("ការកំណត់ UniShell", "UniShell Settings");
    public static string Apply => T("អនុវត្ត", "Apply");
    public static string Cancel => T("បោះបង់", "Cancel");
    public static string Close => T("បិទ", "Close");

    public static string NavAppearance => T("រូបរាង", "Appearance");
    public static string NavFonts => T("ពុម្ពអក្សរ និងខ្មែរ", "Fonts & Khmer");
    public static string NavCliTools => T("កម្មវិធី CLI", "CLI Tools");
    public static string NavOhMyPosh => "Oh My Posh";
    public static string NavUnino => T("កម្មវិធី UniNo", "UniNo Editor");
    public static string NavAbout => T("អំពីកម្មវិធី", "About");

    public static string CliToolsDesc => T(
        "UniShell គាំទ្រ UTF-8, DECRQM ?2027 (Khmer Grapheme Clustering), SGR Mouse, OSC 10/11 និង Kitty Shift+Enter សម្រាប់ AI & TUI CLIs ទាំងអស់នេះ។",
        "UniShell enables UTF-8, DECRQM ?2027 (Khmer Grapheme Clustering), SGR Mouse, OSC 10/11 theme sync, and Kitty Shift+Enter for all these AI & TUI CLIs.");
    public static string CliInstalled => T("បានដំឡើង", "Installed");
    public static string CliNotInstalled => T("មិនទាន់ដំឡើង", "Not Installed");
    public static string CliLaunch => T("បើកប្រើ", "Launch");
    public static string CliInstall => T("ដំឡើង", "Install");

    public static string SectionAppearanceTitle => T("រូបរាង និងពណ៌", "Appearance & Themes");
    public static string LanguageHeader => T("ភាសាកម្មវិធី (Language)", "App Language");
    public static string LanguageSubtitle => T("ប្តូរភាសាចំណុចប្រទាក់រវាង ខ្មែរ និង English", "Switch interface language between Khmer and English");
    public static string AppThemeHeader => T("ផ្ទៃកម្មវិធី (WinUI 3)", "App Theme (WinUI 3)");
    public static string AppThemeSubtitle => T("ធ្វើសមកាលកម្ម Mica និងបង្អួចតាម Windows", "Sync Mica backdrop and dialogs with Windows");
    public static string ThemeSystem => T("តាមប្រព័ន្ធ", "System Default");
    public static string ThemeDark => T("ងងឹត", "Dark");
    public static string ThemeLight => T("ភ្លឺ", "Light");
    public static string TerminalThemeHeader => T("ពណ៌ Terminal និង UniNo", "Terminal & UniNo Color Theme");
    public static string TerminalThemeSubtitle => T("ពណ៌ ១៤ ប្រភេទសម្រាប់ Terminal និងកម្មវិធី UniNo", "14 built-in palettes shared by Terminal & UniNo");
    public static string CursorStyleHeader => T("រូបរាងទស្សន៍ទ្រនិច", "Cursor Style");
    public static string CursorStyleSubtitle => T("ជ្រើសរើស Bar, Block ឬ Underline", "Choose Bar, Block, or Underline cursor");
    public static string ShowHintsBarTitle => T("បង្ហាញរបារជំនួយផ្លូវកាត់ខាងក្រោម", "Show Shortcut Hints Bar");
    public static string ShowHintsBarSubtitle => T("បិទ/បើករបារជំនួយខាងក្រោម (Ctrl+Shift+H)", "Toggle the floating bottom shortcut hints bar (Ctrl+Shift+H)");
    public static string TypographySectionTitle => T("ពុម្ពអក្សរ និងទំហំអក្សរ (Live Preview)", "Typography & Khmer Shaping");
    public static string ResetDefaults => T("កំណត់លំនាំដើមវិញ", "Reset Defaults");

    // AI Clipboard Media (Snipping Tool)
    public static string ClipboardMediaTitle => T("បិទភ្ជាប់រូបភាព និងវីដេអូសម្រាប់ AI (Snipping Tool)", "AI Clipboard Media (Snipping Tool)");
    public static string ClipboardMediaDesc => T(
        "ចុច Ctrl+V ឬអូសទម្លាក់រូបភាព/វីដេអូពី Snipping Tool ដើម្បីបញ្ចូលទីតាំងឯកសារសម្រាប់ AI CLI (opencode, Claude, Gemini)។",
        "Press Ctrl+V or drag-drop screenshots/videos from Snipping Tool to paste file paths for AI CLIs (opencode, Claude, Gemini).");
    public static string ClipboardMediaOpenFolder => T("បើកថតរូបភាព", "Open Folder");
    public static string ClipboardMediaClear => T("សម្អាតឯកសារបណ្តោះអាសន្ន", "Clear Temp Clips");
    public static string ClipboardMediaCount(int count) => T($"{count} ឯកសារ", $"{count} clip(s)");
    public static string ClipboardMediaCleared(int count) => T($"បានសម្អាតឯកសារបណ្តោះអាសន្នចំនួន {count}។", $"Cleared {count} temporary clip(s).");

    public static string SectionFontsTitle => T("ពុម្ពអក្សរ និងភាសាខ្មែរ", "Fonts & Khmer Unicode");
    public static string UiFontHeader => T("ពុម្ពអក្សរ UI និងរបារជំនួយ (Settings & Hints)", "UI & Hints Font (Settings & Hints)");
    public static string UiFontSubtitle => T("ប្រើសម្រាប់ផ្ទាំង Settings, ផ្លូវកាត់ និងរបារជំនួយខាងក្រោម", "Used for Settings modal, Shortcuts & bottom Hints dock");
    public static string PrimaryFontHeader => T("ពុម្ពអក្សរកូដចម្បង", "Primary Monospace / Nerd Font");
    public static string PrimaryFontSubtitle => T("សម្រាប់អក្សរឡាតាំង និងនិមិត្តសញ្ញា Nerd Font", "Used for Latin code, Powerline & Nerd Font icons");
    public static string KhmerFontHeader => T("ពុម្ពអក្សរខ្មែរ (OpenType)", "Khmer Fallback Font");
    public static string KhmerFontSubtitle => T("គាំទ្រជើងព្យញ្ជនៈ និងស្រៈខ្មែរពេញលេញ", "OpenType shaping for Khmer Coeng & split vowels");
    public static string FontSizeHeader => T("ទំហំអក្សរ (px)", "Font Size (px)");
    public static string LineHeightHeader => T("កម្ពស់បន្ទាត់ (ខ្មែរ)", "Line Height (Khmer)");
    public static string KhmerPreviewHeader => T("ការផ្ទៀងផ្ទាត់ និងមើលពុម្ពអក្សរខ្មែរ", "Khmer Unicode Verification & Preview");

    public static string SectionOmpTitle => T("ពណ៌ Prompt របស់ Oh My Posh", "Oh My Posh Prompt Themes");
    public static string OmpSearchPlaceholder => T("ស្វែងរក Theme ជាង ១២៥ (ឧ. clean, catppuccin, tokyo)...", "Search 125+ themes (e.g. clean, catppuccin, tokyo, dracula)...");
    public static string OmpSaveButton => T("រក្សាទុកក្នុង PowerShell Profile", "Save to PowerShell Profile");

    public static string SectionUninoTitle => T("UniNo — កម្មវិធីកែអត្ថបទភាសាខ្មែរ", "UniNo — Khmer Unicode Terminal Editor");
    public static string SectionUninoDesc => T(
        "UniNo គឺជាកម្មវិធីកែអត្ថបទបែប nano ដែលបង្កើតឡើងក្នុង C# ដោយគាំទ្រយូនីកូដ UTF-8 និងអក្សរខ្មែរពេញលេញ (ជើងព្យញ្ជនៈ ស្រៈ និងលេខខ្មែរ) ព្រមទាំងប្រើពណ៌តាម Terminal Theme របស់អ្នកដោយស្វ័យប្រវត្តិ។",
        "UniNo is UniShell's built-in nano-style editor written in C# with native UTF-8 and Khmer orthographic cluster support (Coeng subscripts, split vowels, and Khmer numerals). It automatically uses your selected Terminal Color Theme.");
    public static string UninoHowToLaunch => T("របៀបបើកប្រើ", "How to Launch");
    public static string UninoLaunchLine1 => T("• ចុច Ctrl + Shift + N ក្នុង UniShell", "• Press Ctrl + Shift + N inside UniShell");
    public static string UninoLaunchLine2 => T("• ឬវាយ៖ unino myfile.txt  (ឬ unino ឯកសារ.txt)", "• Or type: unino myfile.txt  (or unino ឯកសារ.txt)");
    public static string UninoShortcutsHeader => T("ផ្លូវកាត់ក្នុង UniNo", "UniNo Shortcuts");

    public static string SectionAboutTitle => T("អំពី UniShell", "About UniShell");
    public static string AboutSubtitle => T("UniShell 1.4 — PowerShell Terminal បង្កើតដោយ C# + WinUI 3", "UniShell 1.4 — C# + WinUI 3 PowerShell Terminal");
    public static string AboutDesc => T(
        "បង្កើតឡើងដោយប្រើ Windows ConPTY, Win2D / DirectWrite OpenType សម្រាប់អក្សរខ្មែរ (U+1780–U+17FF), ក្រឡា Terminal ច្រើនក្នុងផ្ទាំងតែមួយ, ពណ៌ Theme ចំនួន ១៤, កម្មវិធីប្តូរ Oh My Posh និងកម្មវិធីកែអត្ថបទ UniNo។",
        "Built with Windows ConPTY, Win2D / DirectWrite OpenType shaping for Khmer Unicode (U+1780–U+17FF), multi-terminal Rows × Cols grid tabs, 14 built-in color themes, Oh My Posh theme switcher, and the UniNo Khmer text editor.");
    public static string CopyrightLine1 => T("រក្សាសិទ្ធិ © ដោយ agentech", "Copyright © by agentech");
    public static string CopyrightLine2 => T("អភិវឌ្ឍដោយ agentos", "Developed by agentos");

    // Shortcuts Dialog
    public static string ShortcutsTitle => T("ផ្លូវកាត់ក្តារចុច UniShell", "UniShell Keyboard Shortcuts");
    public static string ShortcutsCatTabs => T("ផ្ទាំង និងក្រឡា Terminal ច្រើន", "Tabs & Multi-Terminal Grid");
    public static string ShortcutsCatTools => T("ការចម្លង ពង្រីក និងឧបករណ៍", "Clipboard, Zoom & Tools");
    public static string ShortcutsCatUnino => T("កម្មវិធីកែអត្ថបទ UniNo (ភាសាខ្មែរ)", "UniNo Editor (Khmer Unicode, nano-style)");
}
