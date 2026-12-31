using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using UniShell.App.Services;
using UniShell.Core.Profiles;
using UniShell.Rendering;

namespace UniShell.App.Views;

public sealed partial class SettingsDialog : ContentDialog
{
    private readonly TerminalRenderOptions _options;
    private readonly bool _isInitializing = true;
    private bool _isUpdatingLocale;
    private readonly IReadOnlyList<OhMyPoshThemeInfo> _allOhMyPoshThemes;
    private readonly string _profilePath;
    private string? _initialOhMyPoshFile;

    public string? PendingOhMyPoshReloadCommand { get; private set; }

    public SettingsDialog(TerminalRenderOptions options)
    {
        InitializeComponent();
        _options = options;

        LanguageCombo.ItemsSource = new[] { "ខ្មែរ (Khmer)", "English" };
        LanguageCombo.SelectedIndex = options.Language == AppLanguage.Khmer ? 0 : 1;

        ThemeCombo.ItemsSource = ThemePalette.BuiltInThemes.Select(t => t.Name).ToList();
        ThemeCombo.SelectedItem = options.Theme.Name;

        var uiFonts = FontFallbackManager.GetAvailableUiFonts();
        UiFontCombo.ItemsSource = uiFonts;
        UiFontCombo.SelectedItem = uiFonts.FirstOrDefault(f =>
            string.Equals(f, options.UiFontFamily, StringComparison.OrdinalIgnoreCase)) ?? uiFonts[0];
        FontFamily = new FontFamily(FontFallbackManager.ResolveUiFontStack(options.UiFontFamily));

        var monoFonts = FontFallbackManager.GetAvailableMonospaceFonts();
        PrimaryFontCombo.ItemsSource = monoFonts;
        PrimaryFontCombo.SelectedItem = FontFallbackManager.IsBundledFontName(options.PrimaryFontFamily) && monoFonts.Contains(FontFallbackManager.BundledFontDisplayName)
            ? FontFallbackManager.BundledFontDisplayName
            : FontFallbackManager.ResolvePrimaryFont(options.PrimaryFontFamily);

        var khmerFonts = FontFallbackManager.GetAvailableKhmerFonts();
        KhmerFontCombo.ItemsSource = khmerFonts;
        KhmerFontCombo.SelectedItem = FontFallbackManager.IsBundledFontName(options.KhmerFontFamily) && khmerFonts.Contains(FontFallbackManager.BundledFontDisplayName)
            ? FontFallbackManager.BundledFontDisplayName
            : FontFallbackManager.ResolveKhmerFont(options.KhmerFontFamily);

        FontSizeBox.Value = Math.Round(options.FontSize, 1);
        LineHeightBox.Value = Math.Round(options.LineHeightMultiplier, 2);

        CursorStyleCombo.ItemsSource = Enum.GetNames<CursorStyle>();
        CursorStyleCombo.SelectedItem = options.CursorStyle.ToString();

        _profilePath = OhMyPoshThemeManager.ResolvePowerShellProfilePath();
        _allOhMyPoshThemes = OhMyPoshThemeManager.DiscoverThemes(_profilePath);
        _initialOhMyPoshFile = OhMyPoshThemeManager.GetCurrentThemeFileName(_profilePath);
        PopulateOhMyPoshList(string.Empty);

        ApplyLocalizedStrings(options.Language, options.AppTheme);
        SidebarNav.SelectedItem = NavAppearanceItem;

        _isInitializing = false;
        UpdateThemePreview();
        UpdateKhmerPreview();
    }

    private void ApplyLocalizedStrings(AppLanguage language, AppThemeMode currentThemeMode)
    {
        _isUpdatingLocale = true;
        try
        {
            AppStrings.Current = language;

            DialogTitleText.Text = AppStrings.SettingsTitle;
            PrimaryButtonText = AppStrings.Apply;
            CloseButtonText = AppStrings.Cancel;
            AutomationProperties.SetName(ModalCloseButton, AppStrings.Close);
            AutomationProperties.SetName(SidebarNav, AppStrings.SettingsTitle);

            NavAppearanceText.Text = AppStrings.NavAppearance;
            NavFontsText.Text = AppStrings.NavFonts;
            NavOhMyPoshText.Text = AppStrings.NavOhMyPosh;
            NavUninoText.Text = AppStrings.NavUnino;
            NavAboutText.Text = AppStrings.NavAbout;
            SidebarLanguageText.Text = AppStrings.T("ភាសា៖ ខ្មែរ", "Lang: English");

            SectionAppearanceHeader.Text = AppStrings.SectionAppearanceTitle;
            LanguageRowTitle.Text = AppStrings.LanguageHeader;
            LanguageRowSubtitle.Text = AppStrings.LanguageSubtitle;
            AppThemeRowTitle.Text = AppStrings.AppThemeHeader;
            AppThemeRowSubtitle.Text = AppStrings.AppThemeSubtitle;
            TerminalThemeRowTitle.Text = AppStrings.TerminalThemeHeader;
            TerminalThemeRowSubtitle.Text = AppStrings.TerminalThemeSubtitle;
            CursorStyleRowTitle.Text = AppStrings.CursorStyleHeader;
            CursorStyleRowSubtitle.Text = AppStrings.CursorStyleSubtitle;

            ClipboardMediaTitleText.Text = AppStrings.ClipboardMediaTitle;
            ClipboardMediaDescText.Text = AppStrings.ClipboardMediaDesc;
            ClipboardMediaPathText.Text = ClipboardMediaService.ClipsDirectory;
            OpenClipsFolderText.Text = AppStrings.ClipboardMediaOpenFolder;
            ClearClipsText.Text = AppStrings.ClipboardMediaClear;
            RefreshClipsCount();

            int themeIdx = currentThemeMode switch
            {
                AppThemeMode.Dark => 1,
                AppThemeMode.Light => 2,
                _ => 0
            };
            AppThemeCombo.ItemsSource = new[] { AppStrings.ThemeSystem, AppStrings.ThemeDark, AppStrings.ThemeLight };
            AppThemeCombo.SelectedIndex = themeIdx;

            SectionFontsHeader.Text = AppStrings.SectionFontsTitle;
            UiFontRowTitle.Text = AppStrings.UiFontHeader;
            UiFontRowSubtitle.Text = AppStrings.UiFontSubtitle;
            PrimaryFontRowTitle.Text = AppStrings.PrimaryFontHeader;
            PrimaryFontRowSubtitle.Text = AppStrings.PrimaryFontSubtitle;
            KhmerFontRowTitle.Text = AppStrings.KhmerFontHeader;
            KhmerFontRowSubtitle.Text = AppStrings.KhmerFontSubtitle;
            FontSizeBox.Header = AppStrings.FontSizeHeader;
            LineHeightBox.Header = AppStrings.LineHeightHeader;
            KhmerPreviewHeaderText.Text = AppStrings.KhmerPreviewHeader;

            SectionOmpHeader.Text = AppStrings.SectionOmpTitle;
            OhMyPoshProfilePathText.Text = $"Profile: {_profilePath} ({_allOhMyPoshThemes.Count} themes)";
            OhMyPoshSearchBox.PlaceholderText = AppStrings.OmpSearchPlaceholder;
            ApplyOhMyPoshButton.Content = AppStrings.OmpSaveButton;

            SectionUninoHeader.Text = AppStrings.SectionUninoTitle;
            SectionUninoDescText.Text = AppStrings.SectionUninoDesc;
            UninoHowToLaunchHeader.Text = AppStrings.UninoHowToLaunch;
            UninoLaunchLine1Text.Text = AppStrings.UninoLaunchLine1;
            UninoLaunchLine2Text.Text = AppStrings.UninoLaunchLine2;
            UninoShortcutsHeaderText.Text = AppStrings.UninoShortcutsHeader;

            SectionAboutHeader.Text = AppStrings.SectionAboutTitle;
            AboutSubtitleText.Text = AppStrings.AboutSubtitle;
            AboutDescText.Text = AppStrings.AboutDesc;
            CopyrightLine1Text.Text = AppStrings.CopyrightLine1;
            CopyrightLine2Text.Text = AppStrings.CopyrightLine2;
        }
        finally
        {
            _isUpdatingLocale = false;
        }
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void RefreshClipsCount()
    {
        ClipboardMediaCountText.Text = AppStrings.ClipboardMediaCount(ClipboardMediaService.GetClipsCount());
    }

    private void OpenClipsFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ClipboardMediaService.ClipsDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", ClipboardMediaService.ClipsDirectory)
            {
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private void ClearClipsButton_Click(object sender, RoutedEventArgs e)
    {
        int removed = ClipboardMediaService.ClearAllClips();
        RefreshClipsCount();
        ClipboardMediaInfoBar.Severity = InfoBarSeverity.Success;
        ClipboardMediaInfoBar.Message = AppStrings.ClipboardMediaCleared(removed);
        ClipboardMediaInfoBar.IsOpen = true;
    }

    private void SidebarLanguageButton_Click(object sender, RoutedEventArgs e)
    {
        LanguageCombo.SelectedIndex = LanguageCombo.SelectedIndex == 0 ? 1 : 0;
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        AppLanguage selected = LanguageCombo.SelectedIndex == 1 ? AppLanguage.English : AppLanguage.Khmer;
        AppThemeMode currentTheme = GetSelectedAppTheme();
        ApplyLocalizedStrings(selected, currentTheme);
    }

    private void AppThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _isUpdatingLocale)
        {
            return;
        }

        // Live-preview the WinUI 3 theme directly on the Settings dialog!
        RequestedTheme = GetSelectedAppTheme() switch
        {
            AppThemeMode.Dark => ElementTheme.Dark,
            AppThemeMode.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };
    }

    private AppThemeMode GetSelectedAppTheme() => AppThemeCombo.SelectedIndex switch
    {
        1 => AppThemeMode.Dark,
        2 => AppThemeMode.Light,
        _ => AppThemeMode.System
    };

    private void PopulateOhMyPoshList(string filter)
    {
        var filtered = string.IsNullOrWhiteSpace(filter)
            ? _allOhMyPoshThemes.ToList()
            : _allOhMyPoshThemes
                .Where(t => t.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .ToList();

        OhMyPoshThemeList.ItemsSource = filtered;

        if (!string.IsNullOrEmpty(_initialOhMyPoshFile))
        {
            var match = filtered.FirstOrDefault(t =>
                string.Equals(t.FileName, _initialOhMyPoshFile, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                OhMyPoshThemeList.SelectedItem = match;
                OhMyPoshThemeList.ScrollIntoView(match);
            }
        }
    }

    private void OhMyPoshSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isInitializing)
        {
            PopulateOhMyPoshList(OhMyPoshSearchBox.Text);
        }
    }

    private void ApplyOhMyPoshButton_Click(object sender, RoutedEventArgs e)
    {
        if (OhMyPoshThemeList.SelectedItem is not OhMyPoshThemeInfo selected)
        {
            OhMyPoshInfoBar.Severity = InfoBarSeverity.Warning;
            OhMyPoshInfoBar.Message = AppStrings.T("សូមជ្រើសរើស Theme ជាមុន។", "Select a theme first.");
            OhMyPoshInfoBar.IsOpen = true;
            return;
        }

        OhMyPoshApplyResult result = OhMyPoshThemeManager.ApplyThemeToProfile(selected, _profilePath);
        OhMyPoshInfoBar.Severity = result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        OhMyPoshInfoBar.Message = result.Message;
        OhMyPoshInfoBar.IsOpen = true;
        if (result.Success)
        {
            _initialOhMyPoshFile = selected.FileName;
            PendingOhMyPoshReloadCommand = result.ReloadCommand;
        }
    }

    private void SidebarNav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (AppearanceSection is null)
        {
            return;
        }

        string tag = (args.SelectedItem as NavigationViewItem)?.Tag as string ?? "appearance";
        AppearanceSection.Visibility = tag == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        FontsSection.Visibility = tag == "fonts" ? Visibility.Visible : Visibility.Collapsed;
        OhMyPoshSection.Visibility = tag == "ohmyposh" ? Visibility.Visible : Visibility.Collapsed;
        UninoSection.Visibility = tag == "unino" ? Visibility.Visible : Visibility.Collapsed;
        AboutSection.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing)
        {
            UpdateThemePreview();
        }
    }

    private void UpdateThemePreview()
    {
        if (ThemeCombo.SelectedItem is not string themeName)
        {
            return;
        }

        ThemePalette? palette = ThemePalette.BuiltInThemes.FirstOrDefault(t => t.Name == themeName);
        if (palette is null)
        {
            return;
        }

        ThemePreviewCard.Background = new SolidColorBrush(palette.Background);
        ThemePreviewPrompt.Foreground = new SolidColorBrush(palette.Foreground);

        ThemeSwatchStrip.Children.Clear();
        int[] swatchIndices = [1, 2, 3, 4, 5, 6, 7, 8];
        foreach (int idx in swatchIndices)
        {
            ThemeSwatchStrip.Children.Add(new Ellipse
            {
                Width = 16,
                Height = 16,
                Fill = new SolidColorBrush(palette.Ansi16[idx])
            });
        }
    }

    private void UiFontCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing && UiFontCombo.SelectedItem is string fontName)
        {
            FontFamily = new FontFamily(FontFallbackManager.ResolveUiFontStack(fontName));
        }
    }

    private void KhmerFontCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing)
        {
            UpdateKhmerPreview();
        }
    }

    private void UpdateKhmerPreview()
    {
        try
        {
            if (KhmerFontCombo.SelectedItem is string fontName && !string.IsNullOrWhiteSpace(fontName))
            {
                string resolvedSpec = FontFallbackManager.ResolveKhmerFont(fontName);
                KhmerPreviewText.FontFamily = new FontFamily(resolvedSpec);
                KhmerFontSupportInfo info = FontFallbackManager.CheckKhmerSupport(fontName);
                KhmerSupportInfoBar.Severity = info.IsFullKhmerSupport
                    ? InfoBarSeverity.Success
                    : InfoBarSeverity.Warning;
                KhmerSupportInfoBar.Message = info.Summary;
                KhmerSupportInfoBar.IsOpen = true;
            }
        }
        catch (Exception ex)
        {
            KhmerSupportInfoBar.Severity = InfoBarSeverity.Warning;
            KhmerSupportInfoBar.Message = $"Preview check warning: {ex.Message}";
            KhmerSupportInfoBar.IsOpen = true;
        }
    }

    public void ApplyToOptions()
    {
        _options.Language = LanguageCombo.SelectedIndex == 1 ? AppLanguage.English : AppLanguage.Khmer;

        _options.AppTheme = AppThemeCombo.SelectedIndex switch
        {
            1 => AppThemeMode.Dark,
            2 => AppThemeMode.Light,
            _ => AppThemeMode.System
        };

        if (ThemeCombo.SelectedItem is string themeName)
        {
            var theme = ThemePalette.BuiltInThemes.FirstOrDefault(t => t.Name == themeName);
            if (theme is not null)
            {
                _options.Theme = theme;
            }
        }

        if (UiFontCombo.SelectedItem is string uiFont)
        {
            _options.UiFontFamily = uiFont;
        }

        if (PrimaryFontCombo.SelectedItem is string primaryFont)
        {
            _options.PrimaryFontFamily = primaryFont;
        }

        if (KhmerFontCombo.SelectedItem is string khmerFont)
        {
            _options.KhmerFontFamily = khmerFont;
        }

        if (!double.IsNaN(FontSizeBox.Value))
        {
            _options.FontSize = (float)Math.Clamp(FontSizeBox.Value, 10, 32);
        }

        if (!double.IsNaN(LineHeightBox.Value))
        {
            _options.LineHeightMultiplier = (float)Math.Clamp(LineHeightBox.Value, 1.1, 2.0);
        }

        if (CursorStyleCombo.SelectedItem is string cursorName && Enum.TryParse<CursorStyle>(cursorName, out var style))
        {
            _options.CursorStyle = style;
        }

        if (OhMyPoshThemeList.SelectedItem is OhMyPoshThemeInfo selectedOmp
            && !string.Equals(selectedOmp.FileName, _initialOhMyPoshFile, StringComparison.OrdinalIgnoreCase))
        {
            OhMyPoshApplyResult result = OhMyPoshThemeManager.ApplyThemeToProfile(selectedOmp, _profilePath);
            if (result.Success)
            {
                _initialOhMyPoshFile = selectedOmp.FileName;
                PendingOhMyPoshReloadCommand = result.ReloadCommand;
            }
        }
    }
}
