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
    private readonly IReadOnlyList<OhMyPoshThemeInfo> _allOhMyPoshThemes;
    private readonly string _profilePath;
    private string? _initialOhMyPoshFile;

    public string? PendingOhMyPoshReloadCommand { get; private set; }
    public string? PendingTerminalCommand { get; private set; }

    public SettingsDialog(TerminalRenderOptions options)
    {
        InitializeComponent();
        _options = options;

        LanguageCombo.ItemsSource = new[] { "ខ្មែរ (Khmer)", "English" };
        LanguageCombo.SelectedIndex = options.Language == AppLanguage.Khmer ? 0 : 1;

        ThemeCombo.ItemsSource = ThemePalette.BuiltInThemes.Select(t => t.Name).ToList();
        ThemeCombo.SelectedItem = options.Theme.Name;

        ShowHintsBarToggle.IsOn = options.ShowShortcutHintsBar;

        var uiFonts = FontFallbackManager.GetAvailableUiFonts();
        UiFontCombo.ItemsSource = uiFonts;
        UiFontCombo.SelectedItem = uiFonts.FirstOrDefault(f =>
            string.Equals(f, options.UiFontFamily, StringComparison.OrdinalIgnoreCase)) ?? uiFonts[0];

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

        _isInitializing = false;
        UpdateThemePreview();
        UpdateTypographyPreview();
    }

    private void ApplyLocalizedStrings(AppLanguage language, AppThemeMode currentThemeMode)
    {
        AppStrings.Current = language;

        DialogTitleText.Text = AppStrings.SettingsTitle;
        PrimaryButtonText = AppStrings.Apply;
        CloseButtonText = AppStrings.Cancel;
        AutomationProperties.SetName(ModalCloseButton, AppStrings.Close);

        TabAppearance.Text = AppStrings.NavAppearance;
        TabCliTools.Text = AppStrings.NavCliTools;
        TabOhMyPosh.Text = AppStrings.NavOhMyPosh;
        TabUnino.Text = AppStrings.NavUnino;
        TabAbout.Text = AppStrings.NavAbout;
        CliToolsDescText.Text = AppStrings.CliToolsDesc;
        PopulateCliToolsPanel();

        LanguageRowTitle.Text = AppStrings.LanguageHeader;
        LanguageRowSubtitle.Text = AppStrings.LanguageSubtitle;
        AppThemeRowTitle.Text = AppStrings.AppThemeHeader;
        AppThemeRowSubtitle.Text = AppStrings.AppThemeSubtitle;
        TerminalThemeRowTitle.Text = AppStrings.TerminalThemeHeader;
        TerminalThemeRowSubtitle.Text = AppStrings.TerminalThemeSubtitle;
        CursorStyleRowTitle.Text = AppStrings.CursorStyleHeader;
        CursorStyleRowSubtitle.Text = AppStrings.CursorStyleSubtitle;
        ShowHintsBarTitleText.Text = AppStrings.ShowHintsBarTitle;
        ShowHintsBarSubtitleText.Text = AppStrings.ShowHintsBarSubtitle;

        TypographySectionHeader.Text = AppStrings.TypographySectionTitle;
        UiFontCombo.Header = AppStrings.UiFontHeader;
        PrimaryFontCombo.Header = AppStrings.PrimaryFontHeader;
        KhmerFontCombo.Header = AppStrings.KhmerFontHeader;
        FontSizeBox.Header = AppStrings.FontSizeHeader;
        LineHeightBox.Header = AppStrings.LineHeightHeader;
        ResetTypographyText.Text = AppStrings.ResetDefaults;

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

        OhMyPoshProfilePathText.Text = $"Profile: {_profilePath} ({_allOhMyPoshThemes.Count} themes)";
        OhMyPoshSearchBox.PlaceholderText = AppStrings.OmpSearchPlaceholder;
        ApplyOhMyPoshButton.Content = AppStrings.OmpSaveButton;

        SectionUninoDescText.Text = AppStrings.SectionUninoDesc;
        UninoHowToLaunchHeader.Text = AppStrings.UninoHowToLaunch;
        UninoLaunchLine1Text.Text = AppStrings.UninoLaunchLine1;
        UninoLaunchLine2Text.Text = AppStrings.UninoLaunchLine2;
        UninoShortcutsHeaderText.Text = AppStrings.UninoShortcutsHeader;

        AboutSubtitleText.Text = AppStrings.AboutSubtitle;
        AboutDescText.Text = AppStrings.AboutDesc;
        CopyrightLine1Text.Text = AppStrings.CopyrightLine1;
        CopyrightLine2Text.Text = AppStrings.CopyrightLine2;
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void SettingsSelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (AppearanceSection is null)
        {
            return;
        }

        string tag = sender.SelectedItem?.Tag as string ?? "appearance";
        AppearanceSection.Visibility = tag == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        CliToolsSection.Visibility = tag == "clitools" ? Visibility.Visible : Visibility.Collapsed;
        OhMyPoshSection.Visibility = tag == "ohmyposh" ? Visibility.Visible : Visibility.Collapsed;
        UninoSection.Visibility = tag == "unino" ? Visibility.Visible : Visibility.Collapsed;
        AboutSection.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PopulateCliToolsPanel()
    {
        CliToolsListPanel.Children.Clear();
        var tools = CliToolRegistry.DiscoverAll();
        var rowStyle = Application.Current.Resources["AppSettingsRowStyle"] as Style;
        var badgeStyle = Application.Current.Resources["AppBadgeStyle"] as Style;
        var captionStyle = Application.Current.Resources["AppCaptionStyle"] as Style;

        foreach (CliToolInfo tool in tools)
        {
            var grid = new Grid { ColumnSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            titleRow.Children.Add(new TextBlock { Text = tool.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            var catBadge = new Border { Style = badgeStyle };
            catBadge.Child = new TextBlock { Text = tool.Category, Style = captionStyle };
            titleRow.Children.Add(catBadge);

            var leftStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            leftStack.Children.Add(titleRow);
            leftStack.Children.Add(new TextBlock
            {
                Text = AppStrings.IsKhmer ? tool.DescriptionKm : tool.DescriptionEn,
                Style = captionStyle,
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(leftStack, 0);
            grid.Children.Add(leftStack);

            var statusBadge = new Border { Style = badgeStyle, VerticalAlignment = VerticalAlignment.Center };
            statusBadge.Child = new TextBlock
            {
                Text = tool.IsInstalled ? AppStrings.CliInstalled : AppStrings.CliNotInstalled,
                Style = captionStyle,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = tool.IsInstalled
                    ? (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"]
                    : (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
            };
            Grid.SetColumn(statusBadge, 1);
            grid.Children.Add(statusBadge);

            if (tool.IsInstalled)
            {
                string cmd = tool.LaunchCommand;
                var launchBtn = new Button { Content = AppStrings.CliLaunch, Padding = new Thickness(10, 4, 10, 4) };
                launchBtn.Click += (_, _) =>
                {
                    PendingTerminalCommand = cmd;
                    Hide();
                };
                Grid.SetColumn(launchBtn, 2);
                grid.Children.Add(launchBtn);
            }
            else if (!string.IsNullOrWhiteSpace(tool.InstallCommand))
            {
                string installCmd = tool.InstallCommand;
                var installBtn = new Button { Content = AppStrings.CliInstall, Padding = new Thickness(10, 4, 10, 4) };
                installBtn.Click += (_, _) =>
                {
                    PendingTerminalCommand = installCmd;
                    Hide();
                };
                Grid.SetColumn(installBtn, 2);
                grid.Children.Add(installBtn);
            }

            CliToolsListPanel.Children.Add(new Border { Style = rowStyle, Child = grid });
        }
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

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        AppLanguage selected = LanguageCombo.SelectedIndex == 1 ? AppLanguage.English : AppLanguage.Khmer;
        ApplyLocalizedStrings(selected, GetSelectedAppTheme());
    }

    private void AppThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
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

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing) UpdateThemePreview();
    }

    private void UpdateThemePreview()
    {
        if (ThemeCombo.SelectedItem is not string themeName) return;
        ThemePalette? palette = ThemePalette.BuiltInThemes.FirstOrDefault(t => t.Name == themeName);
        if (palette is null) return;

        ThemePreviewStrip.Background = new SolidColorBrush(palette.Background);
        ThemePreviewPrompt.Foreground = new SolidColorBrush(palette.Foreground);

        ThemeSwatchStrip.Children.Clear();
        int[] swatchIndices = [1, 2, 3, 4, 5, 6, 7, 8];
        foreach (int idx in swatchIndices)
        {
            ThemeSwatchStrip.Children.Add(new Ellipse
            {
                Width = 14,
                Height = 14,
                Fill = new SolidColorBrush(palette.Ansi16[idx])
            });
        }
    }

    private void TypographyControl_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing) UpdateTypographyPreview();
    }

    private void TypographyNumber_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_isInitializing) UpdateTypographyPreview();
    }

    private void ResetTypographyButton_Click(object sender, RoutedEventArgs e)
    {
        var uiFonts = UiFontCombo.ItemsSource as IReadOnlyList<string>;
        UiFontCombo.SelectedItem = uiFonts?.FirstOrDefault(f => string.Equals(f, "Segoe UI", StringComparison.OrdinalIgnoreCase)) ?? UiFontCombo.SelectedItem;

        var monoFonts = PrimaryFontCombo.ItemsSource as IReadOnlyList<string>;
        PrimaryFontCombo.SelectedItem = monoFonts?.FirstOrDefault(f => string.Equals(f, "JetBrainsMono Nerd Font Mono", StringComparison.OrdinalIgnoreCase)) ?? PrimaryFontCombo.SelectedItem;

        var khmerFonts = KhmerFontCombo.ItemsSource as IReadOnlyList<string>;
        KhmerFontCombo.SelectedItem = khmerFonts?.FirstOrDefault(f => string.Equals(f, "AgentosUI", StringComparison.OrdinalIgnoreCase)) ?? KhmerFontCombo.SelectedItem;

        FontSizeBox.Value = 11.0;
        LineHeightBox.Value = 1.25;
        UpdateTypographyPreview();
    }

    private void UpdateTypographyPreview()
    {
        try
        {
            string uiFont = UiFontCombo.SelectedItem as string ?? "Segoe UI";
            string khmerFont = KhmerFontCombo.SelectedItem as string ?? "AgentosUI";
            double size = double.IsNaN(FontSizeBox.Value) ? 11.0 : Math.Clamp(FontSizeBox.Value, 8.0, 24.0);
            double mult = double.IsNaN(LineHeightBox.Value) ? 1.25 : Math.Clamp(LineHeightBox.Value, 1.0, 2.2);
            double computedLh = Math.Round(size * mult, 2);

            string resolvedKhmer = FontFallbackManager.ResolveKhmerFont(khmerFont);
            string composite = string.Equals(uiFont, resolvedKhmer, StringComparison.OrdinalIgnoreCase)
                ? $"{uiFont}, Segoe UI"
                : $"{uiFont}, {resolvedKhmer}, Segoe UI";

            var liveFont = new FontFamily(composite);
            FontFamily = liveFont;
            TypographyPreviewText.FontFamily = liveFont;
            TypographyPreviewText.FontSize = size;
            TypographyPreviewText.LineHeight = computedLh;
            TypographySummaryText.Text = $"UI: {uiFont} • Khmer: {khmerFont} • Size: {size:0.#} • Line Height: {mult:0.##} ({computedLh:0.##}px)";

            KhmerFontSupportInfo info = FontFallbackManager.CheckKhmerSupport(khmerFont);
            KhmerSupportInfoBar.Severity = info.IsFullKhmerSupport
                ? InfoBarSeverity.Success
                : InfoBarSeverity.Warning;
            KhmerSupportInfoBar.Message = info.Summary;
            KhmerSupportInfoBar.IsOpen = true;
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
        _options.ShowShortcutHintsBar = ShowHintsBarToggle.IsOn;

        _options.AppTheme = GetSelectedAppTheme();

        if (ThemeCombo.SelectedItem is string themeName)
        {
            var theme = ThemePalette.BuiltInThemes.FirstOrDefault(t => t.Name == themeName);
            if (theme is not null) _options.Theme = theme;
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
            _options.FontSize = (float)Math.Clamp(FontSizeBox.Value, 8, 24);
        }

        if (!double.IsNaN(LineHeightBox.Value))
        {
            _options.LineHeightMultiplier = (float)Math.Clamp(LineHeightBox.Value, 1.0, 2.2);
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
