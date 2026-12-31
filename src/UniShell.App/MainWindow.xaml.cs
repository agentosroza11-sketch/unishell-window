using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using UniShell.App.Services;
using UniShell.App.Views;
using UniShell.Core.Profiles;
using UniShell.Rendering;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;

namespace UniShell.App;

public sealed partial class MainWindow : Window
{
    private readonly IReadOnlyList<ShellProfile> _profiles;
    private readonly TerminalRenderOptions _renderOptions = new();
    private readonly UISettings _uiSettings = new();
    private readonly string? _initialWorkingDirectory;
    private bool _isDialogOpen;
    private bool _isFullscreen;

    public MainWindow(string? initialWorkingDirectory = null)
    {
        InitializeComponent();
        _initialWorkingDirectory = initialWorkingDirectory;

        AppSettingsStore.LoadInto(_renderOptions);
        App.ApplyTypographyResources(_renderOptions);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1240, 800));
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "UniShell.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        ApplyLanguage(_renderOptions.Language);
        ApplyAppTheme(_renderOptions.AppTheme);
        ApplyUiFont(_renderOptions.UiFontFamily);
        ShortcutHintsBar.Visibility = _renderOptions.ShowShortcutHintsBar
            ? Visibility.Visible
            : Visibility.Collapsed;
        _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;

        _profiles = ShellProfile.DiscoverDefaultProfiles();
        PopulateProfileFlyout();

        Activated += MainWindow_Activated;
        Closed += MainWindow_Closed;

        if (_profiles.Count > 0)
        {
            OpenNewTab(_profiles[0]);
        }

        WindowRootGrid.Loaded += WindowRootGrid_Loaded;
        _ = Task.Run(() => ClipboardMediaService.CleanupOldClips());
    }

    private async void WindowRootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        WindowRootGrid.Loaded -= WindowRootGrid_Loaded;
        await CheckMissingPrerequisitesAsync();
    }

    private async Task CheckMissingPrerequisitesAsync()
    {
        bool hasPwsh = FindOnPath("pwsh.exe") is not null;
        bool hasOmp = FindOnPath("oh-my-posh.exe") is not null;
        if (hasPwsh && hasOmp)
        {
            return;
        }

        if (_isDialogOpen || Content?.XamlRoot is null)
        {
            return;
        }

        var missing = new List<string>();
        if (!hasPwsh) missing.Add("PowerShell 7 (pwsh)");
        if (!hasOmp) missing.Add("Oh My Posh");

        _isDialogOpen = true;
        try
        {
            var dialog = new ContentDialog
            {
                Title = AppStrings.T("ត្រូវការដំឡើងកម្មវិធីបន្ថែម", "Install Recommended Components"),
                Content = AppStrings.T(
                    $"រកមិនឃើញ៖ {string.Join(", ", missing)}។ តើអ្នកចង់ដំឡើងដោយស្វ័យប្រវត្តិតាម winget ឥឡូវនេះទេ?",
                    $"Missing: {string.Join(", ", missing)}. Would you like to install them now via winget?"),
                PrimaryButtonText = AppStrings.T("ដំឡើងឥឡូវ", "Install Now"),
                CloseButtonText = AppStrings.T("ពេលក្រោយ", "Later"),
                DefaultButton = ContentDialogButton.Primary,
                CornerRadius = new CornerRadius(16),
                XamlRoot = Content.XamlRoot,
                RequestedTheme = WindowRootGrid.RequestedTheme
            };

            ContentDialogResult result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && ActiveTerminal is { } term)
            {
                var cmds = new List<string>();
                if (!hasPwsh)
                    cmds.Add("winget install --id Microsoft.PowerShell --source winget --accept-package-agreements --accept-source-agreements");
                if (!hasOmp)
                    cmds.Add("winget install --id JanDeDobbeleer.OhMyPosh --source winget --accept-package-agreements --accept-source-agreements");
                term.SendText(string.Join("; ", cmds) + "\r");
            }
        }
        catch
        {
        }
        finally
        {
            _isDialogOpen = false;
            ActivePaneGrid?.FocusActivePane();
        }
    }

    private static string? FindOnPath(string exeName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv)) return null;
        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(candidate)) return candidate;
            }
            catch
            {
            }
        }
        return null;
    }

    private void OnSystemColorValuesChanged(UISettings sender, object args)
    {
        if (_renderOptions.AppTheme == AppThemeMode.System)
        {
            DispatcherQueue.TryEnqueue(() => ApplyAppTheme(AppThemeMode.System));
        }
    }

    private void ApplyAppTheme(AppThemeMode mode)
    {
        _renderOptions.AppTheme = mode;

        ElementTheme elementTheme = mode switch
        {
            AppThemeMode.Dark => ElementTheme.Dark,
            AppThemeMode.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        WindowRootGrid.RequestedTheme = elementTheme;
        ShortcutHintsBar.RequestedTheme = elementTheme;
        if (GridLayoutFlyout.Content is FrameworkElement flyoutRoot)
        {
            flyoutRoot.RequestedTheme = elementTheme;
        }

        bool isDark = mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => IsSystemDarkTheme()
        };

        UpdateTitleBarCaptionColors(isDark);

        // Update quick-toggle button icon & tooltip
        string glyph = mode switch
        {
            AppThemeMode.Dark => "\uE708",
            AppThemeMode.Light => "\uE706",
            _ => "\uE793"
        };

        ThemeToggleIcon.Glyph = glyph;
        ToolTipService.SetToolTip(ThemeToggleButton, AppStrings.ThemeTooltip(mode));
    }

    private void ApplyUiFont(string uiFontFamily)
    {
        var font = new FontFamily(FontFallbackManager.ResolveUiFontStack(uiFontFamily));
        ShellTabs.FontFamily = font;
        HintPaletteLabel.FontFamily = font;
        HintNewTabLabel.FontFamily = font;
        HintGridLabel.FontFamily = font;
        HintSearchLabel.FontFamily = font;
        HintUninoLabel.FontFamily = font;
        HintFullscreenLabel.FontFamily = font;
        HintSettingsLabel.FontFamily = font;
    }

    private void ApplyLanguage(AppLanguage language)
    {
        _renderOptions.Language = language;
        AppStrings.Current = language;

        Title = AppStrings.WindowTitle;
        LanguageButtonText.Text = AppStrings.LanguageButtonLabel;
        GridButtonLabel.Text = AppStrings.GridLabel;
        GridFlyoutTitleText.Text = AppStrings.GridFlyoutTitle;
        GridRowsBox.Header = AppStrings.RowsHeader;
        GridColsBox.Header = AppStrings.ColsHeader;
        ApplyCustomGridButton.Content = AppStrings.ApplyCustomGrid;

        ToolTipService.SetToolTip(ProfileMenuButton, AppStrings.ProfileMenuTooltip);
        ToolTipService.SetToolTip(GridLayoutButton, AppStrings.GridTooltip);
        ToolTipService.SetToolTip(LanguageToggleButton, AppStrings.LanguageTooltip);
        ToolTipService.SetToolTip(CommandPaletteButton, AppStrings.CommandPaletteTooltip);
        ToolTipService.SetToolTip(ThemeToggleButton, AppStrings.ThemeTooltip(_renderOptions.AppTheme));
        ToolTipService.SetToolTip(FullscreenButton, AppStrings.FullscreenTooltip(_isFullscreen));
        ToolTipService.SetToolTip(ShortcutsButton, AppStrings.ShortcutsTooltip);
        ToolTipService.SetToolTip(SettingsButton, AppStrings.SettingsTooltip);
        ToolTipService.SetToolTip(HideHintsBarButton, AppStrings.HideHintsTooltip);

        AutomationProperties.SetName(ProfileMenuButton, AppStrings.ProfileMenuTooltip);
        AutomationProperties.SetName(GridLayoutButton, AppStrings.GridTooltip);
        AutomationProperties.SetName(LanguageToggleButton, AppStrings.LanguageTooltip);
        AutomationProperties.SetName(CommandPaletteButton, AppStrings.CommandPaletteTooltip);
        AutomationProperties.SetName(ThemeToggleButton, AppStrings.ThemeTooltip(_renderOptions.AppTheme));
        AutomationProperties.SetName(FullscreenButton, AppStrings.FullscreenTooltip(_isFullscreen));
        AutomationProperties.SetName(ShortcutsButton, AppStrings.ShortcutsTooltip);
        AutomationProperties.SetName(SettingsButton, AppStrings.SettingsTooltip);
        AutomationProperties.SetName(HideHintsBarButton, AppStrings.HideHintsTooltip);

        HintPaletteLabel.Text = AppStrings.HintPalette;
        HintNewTabLabel.Text = AppStrings.HintNewTab;
        HintGridLabel.Text = AppStrings.HintGrid;
        HintSearchLabel.Text = AppStrings.HintSearch;
        HintUninoLabel.Text = AppStrings.HintUnino;
        HintFullscreenLabel.Text = AppStrings.HintFullscreen;
        HintSettingsLabel.Text = AppStrings.HintSettings;
    }

    private void CommandPaletteButton_Click(object sender, RoutedEventArgs e)
    {
        _ = OpenCommandPaletteAsync();
    }

    private void HintNewTabBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_profiles.Count > 0)
        {
            OpenNewTab(_profiles[0]);
        }
    }

    private void HintGridBtn_Click(object sender, RoutedEventArgs e)
    {
        GridLayoutFlyout.ShowAt(GridLayoutButton);
    }

    private void HintSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        ActiveTerminal?.OpenSearch();
    }

    private void HintUninoBtn_Click(object sender, RoutedEventArgs e)
    {
        LaunchUninoInActivePane();
    }

    private void LanguageToggleButton_Click(object sender, RoutedEventArgs e)
    {
        AppLanguage next = _renderOptions.Language == AppLanguage.Khmer
            ? AppLanguage.English
            : AppLanguage.Khmer;

        ApplyLanguage(next);
        AppSettingsStore.Save(_renderOptions);
        ActivePaneGrid?.FocusActivePane();
    }

    private bool IsSystemDarkTheme()
    {
        try
        {
            Color bg = _uiSettings.GetColorValue(UIColorType.Background);
            return (bg.R + bg.G + bg.B) < 384;
        }
        catch
        {
            return true;
        }
    }

    private void UpdateTitleBarCaptionColors(bool isDark)
    {
        try
        {
            var titleBar = AppWindow.TitleBar;
            if (titleBar is null)
            {
                return;
            }

            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

            if (isDark)
            {
                titleBar.ButtonForegroundColor = Colors.White;
                titleBar.ButtonHoverForegroundColor = Colors.White;
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(30, 255, 255, 255);
                titleBar.ButtonPressedForegroundColor = Colors.White;
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(50, 255, 255, 255);
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(160, 255, 255, 255);
            }
            else
            {
                titleBar.ButtonForegroundColor = Colors.Black;
                titleBar.ButtonHoverForegroundColor = Colors.Black;
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(20, 0, 0, 0);
                titleBar.ButtonPressedForegroundColor = Colors.Black;
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(35, 0, 0, 0);
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(140, 0, 0, 0);
            }
        }
        catch
        {
        }
    }

    private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
    {
        AppThemeMode next = _renderOptions.AppTheme switch
        {
            AppThemeMode.System => AppThemeMode.Dark,
            AppThemeMode.Dark => AppThemeMode.Light,
            _ => AppThemeMode.System
        };

        ApplyAppTheme(next);
        AppSettingsStore.Save(_renderOptions);
        ActivePaneGrid?.FocusActivePane();
    }

    private TerminalPaneGrid? ActivePaneGrid =>
        ShellTabs.SelectedItem is TabViewItem { Content: TerminalPaneGrid grid } ? grid : null;

    private TerminalView? ActiveTerminal => ActivePaneGrid?.ActivePane;

    private static bool IsKeyDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void MainWindow_Activated(object sender, Microsoft.UI.Xaml.WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated
            && !_isDialogOpen
            && ActivePaneGrid is { } grid)
        {
            DispatcherQueue.TryEnqueue(grid.FocusActivePane);
        }
    }

    private void FullscreenButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleFullscreen();
    }

    private void ToggleFullscreen()
    {
        _isFullscreen = !_isFullscreen;
        AppWindow.SetPresenter(_isFullscreen
            ? AppWindowPresenterKind.FullScreen
            : AppWindowPresenterKind.Overlapped);

        FullscreenIcon.Glyph = _isFullscreen ? "\uE73F" : "\uE740";
        string tip = AppStrings.FullscreenTooltip(_isFullscreen);
        ToolTipService.SetToolTip(FullscreenButton, tip);
        AutomationProperties.SetName(FullscreenButton, tip);
        ActivePaneGrid?.FocusActivePane();
    }

    private async void WindowRootGrid_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_isDialogOpen || GridLayoutFlyout.IsOpen || ProfileFlyout.IsOpen || ActiveTerminal is { IsSearchOpen: true })
        {
            return;
        }

        if (TryHandleAppShortcut(e))
        {
            e.Handled = true;
            return;
        }

        if (ActiveTerminal is { HasInputFocus: false } term)
        {
            await term.HandleExternalKeyDownAsync(e);
        }
    }

    private bool TryHandleAppShortcut(KeyRoutedEventArgs e)
    {
        bool ctrl = IsKeyDown(VirtualKey.Control);
        bool alt = IsKeyDown(VirtualKey.Menu);
        bool shift = IsKeyDown(VirtualKey.Shift);

        // F11 or Alt+Enter -> Toggle Fullscreen Terminal
        if ((!ctrl && !alt && !shift && e.Key == VirtualKey.F11)
            || (!ctrl && alt && !shift && e.Key == VirtualKey.Enter))
        {
            ToggleFullscreen();
            return true;
        }

        // Alt + Arrow Keys -> Move focus across Multi-Terminal Grid panes
        if (!ctrl && alt && !shift && ActivePaneGrid is { } paneGrid && (paneGrid.GridRows > 1 || paneGrid.GridColumns > 1))
        {
            switch (e.Key)
            {
                case VirtualKey.Up: paneGrid.MoveFocus(-1, 0); return true;
                case VirtualKey.Down: paneGrid.MoveFocus(1, 0); return true;
                case VirtualKey.Left: paneGrid.MoveFocus(0, -1); return true;
                case VirtualKey.Right: paneGrid.MoveFocus(0, 1); return true;
            }
        }

        if (!ctrl || alt)
        {
            return false;
        }

        // Ctrl + Tab / Ctrl + Shift + Tab -> Switch tabs
        if (e.Key == VirtualKey.Tab && ShellTabs.TabItems.Count > 1)
        {
            int count = ShellTabs.TabItems.Count;
            int next = (ShellTabs.SelectedIndex + (shift ? count - 1 : 1)) % count;
            ShellTabs.SelectedIndex = next;
            return true;
        }

        // Ctrl + , -> Open Settings
        if (!shift && e.Key == (VirtualKey)188) // VK_OEM_COMMA
        {
            SettingsButton_Click(this, new RoutedEventArgs());
            return true;
        }

        // Ctrl + Plus / Minus / 0 -> Font Zoom
        if (!shift && (e.Key == (VirtualKey)187 || e.Key == VirtualKey.Add))
        {
            AdjustFontSize(1f);
            return true;
        }
        if (!shift && (e.Key == (VirtualKey)189 || e.Key == VirtualKey.Subtract))
        {
            AdjustFontSize(-1f);
            return true;
        }
        if (!shift && (e.Key == VirtualKey.Number0 || e.Key == VirtualKey.NumberPad0))
        {
            _renderOptions.FontSize = 11f;
            AppSettingsStore.Save(_renderOptions);
            RefreshAllTabsStyle();
            return true;
        }

        if (!shift)
        {
            return false;
        }

        // Ctrl + Shift + ... shortcuts (never collide with nano Ctrl+O/X/W/K/U/G)
        switch (e.Key)
        {
            case VirtualKey.T: // New Tab
                if (_profiles.Count > 0) OpenNewTab(_profiles[0]);
                return true;

            case VirtualKey.W: // Close Active Tab
                if (ShellTabs.SelectedItem is TabViewItem tab) CloseTab(tab);
                return true;

            case VirtualKey.G: // Open Grid Layout Picker
                GridLayoutFlyout.ShowAt(GridLayoutButton);
                return true;

            case VirtualKey.D: // Quick Split 1x2 (columns)
                ApplyGridToActiveTab(1, 2);
                return true;

            case VirtualKey.E: // Quick Split 2x1 (rows)
                ApplyGridToActiveTab(2, 1);
                return true;

            case VirtualKey.Number1: // Reset Grid 1x1
                ApplyGridToActiveTab(1, 1);
                return true;

            case VirtualKey.Number2: // Grid 2x2
                ApplyGridToActiveTab(2, 2);
                return true;

            case VirtualKey.Z: // Zoom / Unzoom Active Pane
                ActivePaneGrid?.ToggleZoomActivePane();
                return true;

            case VirtualKey.F: // Search Terminal Scrollback
                ActiveTerminal?.OpenSearch();
                return true;

            case VirtualKey.P: // Command Palette
                _ = OpenCommandPaletteAsync();
                return true;

            case VirtualKey.L: // Clear Terminal Buffer
                ActiveTerminal?.ClearTerminal();
                return true;

            case VirtualKey.B: // Duplicate Active Tab (same directory)
                DuplicateActiveTab();
                return true;

            case VirtualKey.N: // Launch UniNo Khmer Unicode Editor
                LaunchUninoInActivePane();
                return true;

            case VirtualKey.H: // Toggle bottom Shortcut Hints Bar
                _renderOptions.ShowShortcutHintsBar = !_renderOptions.ShowShortcutHintsBar;
                ShortcutHintsBar.Visibility = _renderOptions.ShowShortcutHintsBar
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                AppSettingsStore.Save(_renderOptions);
                return true;

            case (VirtualKey)191: // Ctrl+Shift+? (VK_OEM_2) -> Shortcuts Dialog
                ShortcutsButton_Click(this, new RoutedEventArgs());
                return true;
        }

        return false;
    }

    private void AdjustFontSize(float delta)
    {
        _renderOptions.FontSize = Math.Clamp(_renderOptions.FontSize + delta, 10f, 32f);
        AppSettingsStore.Save(_renderOptions);
        RefreshAllTabsStyle();
    }

    private void RefreshAllTabsStyle()
    {
        foreach (object item in ShellTabs.TabItems)
        {
            if (item is TabViewItem { Content: TerminalPaneGrid grid })
            {
                grid.RefreshStyle();
            }
        }
    }

    private void ApplyGridToActiveTab(int rows, int cols)
    {
        if (ActivePaneGrid is { } grid)
        {
            grid.SetGridLayout(rows, cols);
            GridRowsBox.Value = rows;
            GridColsBox.Value = cols;
            DispatcherQueue.TryEnqueue(grid.FocusActivePane);
        }
    }

    private void LaunchUninoInActivePane()
    {
        if (ActiveTerminal is { } view)
        {
            string uninoPath = Path.Combine(AppContext.BaseDirectory, "unino.exe");
            string cmd = File.Exists(uninoPath) ? $"& \"{uninoPath}\"" : "unino";
            view.SendText($"{cmd}\r");
            view.FocusInput();
        }
    }

    private void WindowRootGrid_CharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs args)
    {
        if (_isDialogOpen || GridLayoutFlyout.IsOpen || ProfileFlyout.IsOpen)
        {
            return;
        }

        if (ActiveTerminal is { HasInputFocus: false } term)
        {
            term.HandleExternalCharacter(args.Character);
            args.Handled = true;
        }
    }

    private void PopulateProfileFlyout()
    {
        ProfileFlyout.Items.Clear();
        foreach (ShellProfile profile in _profiles)
        {
            var item = new MenuFlyoutItem { Text = profile.Name };
            item.Click += (_, _) => OpenNewTab(profile);
            ProfileFlyout.Items.Add(item);
        }
    }

    private static void OpenClipsFolder()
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

    private void DuplicateActiveTab()
    {
        if (ActivePaneGrid is { } grid)
        {
            string? cwd = grid.ActivePane?.CurrentWorkingDirectory ?? _initialWorkingDirectory;
            OpenNewTab(grid.Profile, cwd);
        }
    }

    private async Task OpenCommandPaletteAsync()
    {
        if (_isDialogOpen || Content?.XamlRoot is null)
        {
            return;
        }

        var commands = new List<PaletteCommandItem>
        {
            new(AppStrings.T("បិទភ្ជាប់រូបភាព / វីដេអូពី Clipboard (Snipping Tool)", "Paste Image / Video from Clipboard (Snipping Tool)"), "Ctrl+V", () => _ = ActiveTerminal?.PasteAsync()),
            new(AppStrings.T("បើកថតរូបភាព Snipping Tool Clips", "Open Snipping Tool Clips Folder"), "", OpenClipsFolder),
            new(AppStrings.T("បង្ហាញ / ចាកចេញពីពេញអេក្រង់ (Fullscreen)", "Toggle Fullscreen"), "F11 / Alt+Enter", ToggleFullscreen),
            new(AppStrings.T("បើកផ្ទាំងថ្មី (New Tab)", "New Tab"), "Ctrl+Shift+T", () => { if (_profiles.Count > 0) OpenNewTab(_profiles[0]); }),
            new(AppStrings.T("ចម្លងផ្ទាំងបច្ចុប្បន្ន (Duplicate Tab)", "Duplicate Tab"), "Ctrl+Shift+B", DuplicateActiveTab),
            new(AppStrings.T("ស្វែងរកក្នុង Terminal (Search)", "Search Scrollback"), "Ctrl+Shift+F", () => ActiveTerminal?.OpenSearch()),
            new(AppStrings.T("សម្អាតអេក្រង់ Terminal (Clear)", "Clear Terminal"), "Ctrl+Shift+L", () => ActiveTerminal?.ClearTerminal()),
            new(AppStrings.T("បើកកម្មវិធីកែអត្ថបទ unino (ខ្មែរ)", "Launch unino Khmer Editor"), "Ctrl+Shift+N", LaunchUninoInActivePane),
            new(AppStrings.T("ពង្រីក / បង្រួមផ្ទាំងសកម្ម (Zoom Pane)", "Zoom / Unzoom Active Pane"), "Ctrl+Shift+Z", () => ActivePaneGrid?.ToggleZoomActivePane()),
            new(AppStrings.T("ក្រឡា 1×1", "Grid Layout: 1×1"), "Ctrl+Shift+1", () => ApplyGridToActiveTab(1, 1)),
            new(AppStrings.T("ក្រឡា 1×2 (បំបែកជួរឈរ)", "Grid Layout: 1×2 (Columns)"), "Ctrl+Shift+D", () => ApplyGridToActiveTab(1, 2)),
            new(AppStrings.T("ក្រឡា 2×1 (បំបែកជួរដេក)", "Grid Layout: 2×1 (Rows)"), "Ctrl+Shift+E", () => ApplyGridToActiveTab(2, 1)),
            new(AppStrings.T("ក្រឡា 2×2", "Grid Layout: 2×2"), "Ctrl+Shift+2", () => ApplyGridToActiveTab(2, 2)),
            new(AppStrings.T("ប្តូរភាសា (ខ្មែរ / English)", "Switch Language (Khmer / English)"), "", () => LanguageToggleButton_Click(this, new RoutedEventArgs())),
            new(AppStrings.T("ប្តូរផ្ទៃកម្មវិធី (System / Dark / Light)", "Cycle App Theme"), "", () => ThemeToggleButton_Click(this, new RoutedEventArgs())),
            new(AppStrings.T("បើកការកំណត់ (Settings)", "Open Settings"), "Ctrl+,", () => SettingsButton_Click(this, new RoutedEventArgs())),
            new(AppStrings.T("បង្ហាញផ្លូវកាត់ក្តារចុច (Shortcuts)", "Show Keyboard Shortcuts"), "Ctrl+Shift+?", () => ShortcutsButton_Click(this, new RoutedEventArgs())),
        };

        foreach (CliToolInfo tool in CliToolRegistry.DiscoverAll())
        {
            if (!tool.IsInstalled || tool.Id == "unino") continue;
            CliToolInfo captured = tool;
            commands.Add(new PaletteCommandItem(
                AppStrings.T($"បើក CLI៖ {captured.Name} ({captured.Category})", $"Launch CLI: {captured.Name} ({captured.Category})"),
                captured.LaunchCommand,
                () => ActiveTerminal?.SendText($"{captured.LaunchCommand}\r")));
        }

        foreach (ThemePalette palette in ThemePalette.BuiltInThemes)
        {
            ThemePalette captured = palette;
            commands.Add(new PaletteCommandItem(
                AppStrings.T($"ពណ៌ Terminal៖ {captured.Name}", $"Terminal Theme: {captured.Name}"),
                "Theme",
                () =>
                {
                    _renderOptions.Theme = captured;
                    AppSettingsStore.Save(_renderOptions);
                    RefreshAllTabsStyle();
                }));
        }

        _isDialogOpen = true;
        PaletteCommandItem? chosen = null;
        try
        {
            var dialog = new CommandPaletteDialog(commands)
            {
                XamlRoot = Content.XamlRoot,
                RequestedTheme = WindowRootGrid.RequestedTheme,
                FontFamily = new FontFamily(FontFallbackManager.ResolveUiFontStack(_renderOptions.UiFontFamily))
            };
            await dialog.ShowAsync();
            chosen = dialog.SelectedCommand;
        }
        catch
        {
        }
        finally
        {
            _isDialogOpen = false;
        }

        if (chosen is not null)
        {
            chosen.Execute();
        }
        else
        {
            ActivePaneGrid?.FocusActivePane();
        }
    }

    private void OpenNewTab(ShellProfile profile, string? workingDirectory = null)
    {
        var paneGrid = new TerminalPaneGrid(profile, _renderOptions, workingDirectory ?? _initialWorkingDirectory);
        var tab = new TabViewItem
        {
            Header = profile.Name,
            IconSource = new SymbolIconSource { Symbol = Symbol.Document },
            Content = paneGrid
        };

        paneGrid.ActiveTitleChanged += title =>
        {
            if (!string.IsNullOrWhiteSpace(title))
            {
                tab.Header = title;
            }
        };

        paneGrid.AllPanesClosed += () => CloseTab(tab);

        ShellTabs.TabItems.Add(tab);
        ShellTabs.SelectedItem = tab;
    }

    private void CloseTab(TabViewItem tab)
    {
        if (tab.Content is TerminalPaneGrid grid)
        {
            grid.Dispose();
        }

        ShellTabs.TabItems.Remove(tab);

        if (ShellTabs.TabItems.Count == 0)
        {
            Close();
        }
    }

    private void ShellTabs_AddTabButtonClick(TabView sender, object args)
    {
        if (_profiles.Count > 0)
        {
            OpenNewTab(_profiles[0]);
        }
    }

    private void ShellTabs_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
    {
        CloseTab(args.Tab);
    }

    private void ShellTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ActivePaneGrid is { } grid)
        {
            GridRowsBox.Value = grid.GridRows;
            GridColsBox.Value = grid.GridColumns;
            DispatcherQueue.TryEnqueue(grid.FocusActivePane);
        }
    }

    private void GridPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && ActivePaneGrid is { } grid)
        {
            string[] parts = tag.Split('x');
            if (parts.Length == 2
                && int.TryParse(parts[0], out int rows)
                && int.TryParse(parts[1], out int cols))
            {
                ApplyGridToActiveTab(rows, cols);
                GridLayoutFlyout.Hide();
            }
        }
    }

    private void ApplyCustomGrid_Click(object sender, RoutedEventArgs e)
    {
        int rows = double.IsNaN(GridRowsBox.Value) ? 1 : (int)Math.Clamp(GridRowsBox.Value, 1, 4);
        int cols = double.IsNaN(GridColsBox.Value) ? 1 : (int)Math.Clamp(GridColsBox.Value, 1, 4);
        ApplyGridToActiveTab(rows, cols);
        GridLayoutFlyout.Hide();
    }

    private void HideHintsBarButton_Click(object sender, RoutedEventArgs e)
    {
        _renderOptions.ShowShortcutHintsBar = false;
        ShortcutHintsBar.Visibility = Visibility.Collapsed;
        AppSettingsStore.Save(_renderOptions);
        ActivePaneGrid?.FocusActivePane();
    }

    private async void ShortcutsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen || Content?.XamlRoot is null)
        {
            return;
        }

        _isDialogOpen = true;
        try
        {
            var dialog = new ShortcutsDialog
            {
                XamlRoot = Content.XamlRoot,
                RequestedTheme = WindowRootGrid.RequestedTheme,
                FontFamily = new FontFamily(FontFallbackManager.ResolveUiFontStack(_renderOptions.UiFontFamily))
            };
            await dialog.ShowAsync();
        }
        catch
        {
        }
        finally
        {
            _isDialogOpen = false;
            if (ActivePaneGrid is { } grid)
            {
                DispatcherQueue.TryEnqueue(grid.FocusActivePane);
            }
        }
    }

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen || Content?.XamlRoot is null)
        {
            return;
        }

        _isDialogOpen = true;
        try
        {
            var dialog = new SettingsDialog(_renderOptions)
            {
                XamlRoot = Content.XamlRoot,
                RequestedTheme = WindowRootGrid.RequestedTheme
            };

            ContentDialogResult result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                dialog.ApplyToOptions();
                App.ApplyTypographyResources(_renderOptions);
                ApplyLanguage(_renderOptions.Language);
                ApplyAppTheme(_renderOptions.AppTheme);
                ApplyUiFont(_renderOptions.UiFontFamily);
                ShortcutHintsBar.Visibility = _renderOptions.ShowShortcutHintsBar
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                AppSettingsStore.Save(_renderOptions);
                RefreshAllTabsStyle();
            }
            else
            {
                AppStrings.Current = _renderOptions.Language;
            }

            if (!string.IsNullOrWhiteSpace(dialog.PendingOhMyPoshReloadCommand)
                && ActiveTerminal is { } activeTerm)
            {
                activeTerm.SendText($"{dialog.PendingOhMyPoshReloadCommand}\r");
            }

            if (!string.IsNullOrWhiteSpace(dialog.PendingTerminalCommand)
                && ActiveTerminal is { } cmdTerm)
            {
                cmdTerm.SendText($"{dialog.PendingTerminalCommand}\r");
            }
        }
        catch (Exception ex)
        {
            try
            {
                var errDialog = new ContentDialog
                {
                    Title = "Settings Error",
                    Content = ex.Message,
                    CloseButtonText = "OK",
                    XamlRoot = Content.XamlRoot
                };
                await errDialog.ShowAsync();
            }
            catch
            {
            }
        }
        finally
        {
            _isDialogOpen = false;
            if (ActivePaneGrid is { } grid)
            {
                DispatcherQueue.TryEnqueue(grid.FocusActivePane);
            }
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;
        foreach (object item in ShellTabs.TabItems)
        {
            if (item is TabViewItem { Content: TerminalPaneGrid grid })
            {
                grid.Dispose();
            }
        }
    }
}
