---
name: agentosui-winui3
description: >-
  Reusable AgentOS / Agentech WinUI 3 UI design system skill (`agentosui_winui3.md`).
  Use when creating or styling any C# + WinUI 3 desktop application to match the AgentOS UI:
  top-bar icon styles, rounded ContentDialog modal chrome with right-side close button,
  Shortcuts/Hints modal, Sidebar Settings modal, Command Palette modal, Fluent keycap Bottom Hints Bar,
  Khmer (default) & English instant localization, System/Dark/Light WinUI 3 theme synchronization,
  and Agentech / AgentOS copyright & developer attribution styling.
---

# AgentOS UI — WinUI 3 Design System Skill (`agentosui_winui3`)

Use this skill for every new **C# + WinUI 3** desktop project so all windows, top-bar buttons, icons, rounded modals, settings, command palette, bottom hints bar, themes, localization, and copyright cards follow the exact **AgentOS / Agentech** UI blueprint.

---

## 1. Shell & Icon Style Reference

### Window Chrome Baseline
- Use `<Window.SystemBackdrop><MicaBackdrop /></Window.SystemBackdrop>` and `ExtendsContentIntoTitleBar = true`.
- Never hardcode light-only or dark-only colors on app chrome. Always use `{ThemeResource}` Fluent brushes.
- Every icon-only button MUST set both localized `ToolTipService.ToolTip` and `AutomationProperties.Name`.

### Top-Bar Action Button Pattern
All top-bar icon buttons share compact padding (`Padding="6,4"` for icon-only, `Padding="8,4"` for icon + label) and Segoe Fluent Icons (`FontIcon`):

| Control | Glyph | Hex | FontSize | Padding | Shortcut |
| --- | --- | --- | --- | --- | --- |
| Language Toggle | Globe (`ខ្មែរ` / `EN`) | `&#xF2B7;` | `12` | `8,4` | — |
| Command Palette | Search | `&#xE721;` | `14` | `6,4` | `Ctrl+Shift+P` |
| App Theme (System) | Contrast / Auto | `&#xE793;` | `14` | `6,4` | — |
| App Theme (Dark) | Moon / QuietHours | `&#xE708;` | `14` | `6,4` | — |
| App Theme (Light) | Sun / Brightness | `&#xE706;` | `14` | `6,4` | — |
| Fullscreen / Exit | FullScreen / BackToWindow | `&#xE740;` / `&#xE73F;` | `14` | `6,4` | `F11` / `Alt+Enter` |
| Hints / Shortcuts | Keyboard | `&#xE765;` | `14` | `6,4` | `Ctrl+Shift+?` |
| Settings | Gear | `&#xE713;` | `14` | `6,4` | `Ctrl+,` |
| Modal / Bar Close | ChromeClose (`×`) | `&#xE8BB;` | `12` (modal) / `10` (bar) | `8,6` / `6,2` | `Esc` |

```xml
<!-- Standard Top-Bar Action Cluster -->
<StackPanel Orientation="Horizontal" Spacing="4" Padding="4,0,8,0" VerticalAlignment="Center">
    <Button x:Name="LanguageToggleButton" Click="LanguageToggleButton_Click" Padding="8,4">
        <StackPanel Orientation="Horizontal" Spacing="5">
            <FontIcon Glyph="&#xF2B7;" FontSize="12" />
            <TextBlock x:Name="LanguageButtonText" Text="ខ្មែរ" FontSize="12" FontWeight="SemiBold" />
        </StackPanel>
    </Button>

    <Button x:Name="CommandPaletteButton" Click="CommandPaletteButton_Click" Padding="6,4">
        <FontIcon Glyph="&#xE721;" FontSize="14" />
    </Button>

    <Button x:Name="ThemeToggleButton" Click="ThemeToggleButton_Click" Padding="6,4">
        <FontIcon x:Name="ThemeToggleIcon" Glyph="&#xE793;" FontSize="14" />
    </Button>

    <Button x:Name="ShortcutsButton" Click="ShortcutsButton_Click" Padding="6,4">
        <FontIcon Glyph="&#xE765;" FontSize="14" />
    </Button>

    <Button x:Name="SettingsButton" Click="SettingsButton_Click" Padding="6,4">
        <FontIcon Glyph="&#xE713;" FontSize="14" />
    </Button>
</StackPanel>
```

---

## 2. Unified Rounded Modal Chrome (`ContentDialog`)

Every modal dialog in AgentOS UI (Hints/Shortcuts, Settings, Command Palette, and custom modals) follows the same outer chrome:

1. **`CornerRadius="16"`** on `<ContentDialog>` AND `<CornerRadius x:Key="OverlayCornerRadius">16</CornerRadius>` in `<ContentDialog.Resources>`.
2. **Custom `<ContentDialog.Title>`** with a 2-column `Grid`: `*` for the semi-bold title `TextBlock`, `Auto` for a right-aligned transparent `×` close `Button` (`Glyph="&#xE8BB;"`, `CornerRadius="8"`, `Padding="8,6"`, `BorderThickness="0"` calling `Hide()`).
3. **Theme + Guard when opening:** Always guard with `_isDialogOpen`, pass `XamlRoot = Content.XamlRoot`, and propagate `RequestedTheme = WindowRootGrid.RequestedTheme`.

```csharp
if (_isDialogOpen || Content?.XamlRoot is null) return;
_isDialogOpen = true;
try
{
    var dialog = new MyDialog
    {
        XamlRoot = Content.XamlRoot,
        RequestedTheme = WindowRootGrid.RequestedTheme
    };
    await dialog.ShowAsync();
}
finally
{
    _isDialogOpen = false;
}
```

---

## 3. Hints / Shortcuts Icon Style & Modal Style

### Top-Bar Icon
- Glyph: `&#xE765;` (`FontSize="14"`, `Padding="6,4"`), opened via button click or `Ctrl+Shift+?`.

### Modal XAML (`ShortcutsDialog.xaml`)
- `CornerRadius="16"`, `DefaultButton="Close"`, `MinWidth="440"` header, scrollable categorized 2-column grid (`150px` Consolas `SemiBold` shortcut column + `*` localized description column).

```xml
<ContentDialog
    x:Class="MyApp.Views.ShortcutsDialog"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    CornerRadius="16"
    CloseButtonText="បិទ"
    DefaultButton="Close">

    <ContentDialog.Resources>
        <CornerRadius x:Key="OverlayCornerRadius">16</CornerRadius>
    </ContentDialog.Resources>

    <ContentDialog.Title>
        <Grid HorizontalAlignment="Stretch" MinWidth="440">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="Auto" />
            </Grid.ColumnDefinitions>
            <TextBlock x:Name="DialogTitleText"
                       Text="ផ្លូវកាត់ក្តារចុច"
                       FontSize="20"
                       FontWeight="SemiBold"
                       VerticalAlignment="Center" />
            <Button x:Name="ModalCloseButton"
                    Grid.Column="1"
                    Click="ModalCloseButton_Click"
                    CornerRadius="8"
                    Padding="8,6"
                    Background="Transparent"
                    BorderThickness="0">
                <FontIcon Glyph="&#xE8BB;" FontSize="12" />
            </Button>
        </Grid>
    </ContentDialog.Title>

    <ScrollViewer MaxHeight="520" VerticalScrollBarVisibility="Auto">
        <StackPanel Spacing="14" Width="450" Padding="0,4,12,4">
            <StackPanel Spacing="6">
                <TextBlock x:Name="CatGeneralText" FontWeight="SemiBold" FontSize="13" />
                <Grid RowSpacing="4" ColumnSpacing="12">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="150" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="Auto" />
                    </Grid.RowDefinitions>
                    <TextBlock Text="Ctrl + Shift + P" FontFamily="Consolas" FontWeight="SemiBold" />
                    <TextBlock x:Name="DescPalette" Grid.Column="1" />
                    <TextBlock Grid.Row="1" Text="Ctrl + Shift + H" FontFamily="Consolas" FontWeight="SemiBold" />
                    <TextBlock x:Name="DescToggleHints" Grid.Row="1" Grid.Column="1" />
                    <TextBlock Grid.Row="2" Text="Ctrl + ," FontFamily="Consolas" FontWeight="SemiBold" />
                    <TextBlock x:Name="DescSettings" Grid.Row="2" Grid.Column="1" />
                    <TextBlock Grid.Row="3" Text="Ctrl + Shift + ?" FontFamily="Consolas" FontWeight="SemiBold" />
                    <TextBlock x:Name="DescShortcuts" Grid.Row="3" Grid.Column="1" />
                </Grid>
            </StackPanel>
        </StackPanel>
    </ScrollViewer>
</ContentDialog>
```

---

## 4. Settings Icon Style & Sidebar Modal Style

### Top-Bar Icon
- Glyph: `&#xE713;` (`FontSize="14"`, `Padding="6,4"`), opened via button click or `Ctrl+,`.

### Sidebar Navigation Icons (`FontSize="15"`)
- **Appearance:** `&#xE790;` (Color/Palette)
- **Fonts & Khmer:** `&#xE8D2;` (Font)
- **Tools / Extensions:** `&#xE756;` (CommandPrompt) / `&#xE70F;` (Edit)
- **About:** `&#xE946;` (Info)
- **Sidebar Footer Language Button:** `&#xF2B7;` (`FontSize="13"`)

### Modal XAML Blueprint (`SettingsDialog.xaml`)
- `ContentDialogMaxWidth = 760`, `OverlayCornerRadius = 16`, `DefaultButton = "Primary"` (`Apply` / `Cancel`).
- 2-column body (`Width="650" Height="460" ColumnSpacing="16"`):
  - **Left Sidebar (`Width="180"`):** Rounded `Border` (`CornerRadius="12"`, `LayerFillColorDefaultBrush`, `CardStrokeColorDefaultBrush`, `Padding="6"`) containing `ListView` nav + footer language toggle button.
  - **Right Content (`Width="*"` inside `ScrollViewer`):** Stacked settings cards (`CornerRadius="8"`, `Padding="14,10"`, `CardBackgroundFillColorDefaultBrush`, `CardStrokeColorDefaultBrush`, `BorderThickness="1"`), each with a title (`FontWeight="SemiBold" FontSize="13"`), muted subtitle (`FontSize="11.5" TextFillColorSecondaryBrush`), and right-aligned control (`ComboBox Width="168"` or `ToggleSwitch`).
- Live-preview **Language** and **App Theme** directly on the dialog before clicking **Apply**:
  - Changing `LanguageCombo` or clicking `SidebarLanguageButton` immediately calls `ApplyLocalizedStrings(...)`.
  - Changing `AppThemeCombo` immediately sets `this.RequestedTheme = ...`.

```xml
<ContentDialog
    x:Class="MyApp.Views.SettingsDialog"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    CornerRadius="16"
    PrimaryButtonText="អនុវត្ត"
    CloseButtonText="បោះបង់"
    DefaultButton="Primary">

    <ContentDialog.Resources>
        <x:Double x:Key="ContentDialogMaxWidth">760</x:Double>
        <CornerRadius x:Key="OverlayCornerRadius">16</CornerRadius>
    </ContentDialog.Resources>

    <ContentDialog.Title>
        <Grid HorizontalAlignment="Stretch" MinWidth="640">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="Auto" />
            </Grid.ColumnDefinitions>
            <TextBlock x:Name="DialogTitleText"
                       Text="ការកំណត់"
                       FontSize="20"
                       FontWeight="SemiBold"
                       VerticalAlignment="Center" />
            <Button x:Name="ModalCloseButton"
                    Grid.Column="1"
                    Click="ModalCloseButton_Click"
                    CornerRadius="8"
                    Padding="8,6"
                    Background="Transparent"
                    BorderThickness="0">
                <FontIcon Glyph="&#xE8BB;" FontSize="12" />
            </Button>
        </Grid>
    </ContentDialog.Title>

    <Grid Width="650" Height="460" ColumnSpacing="16">
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="180" />
            <ColumnDefinition Width="*" />
        </Grid.ColumnDefinitions>

        <!-- Left Navigation Sidebar -->
        <Border Grid.Column="0"
                CornerRadius="12"
                Background="{ThemeResource LayerFillColorDefaultBrush}"
                BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                BorderThickness="1"
                Padding="6">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="*" />
                    <RowDefinition Height="Auto" />
                </Grid.RowDefinitions>

                <ListView x:Name="SidebarNav"
                          Grid.Row="0"
                          SelectionMode="Single"
                          SelectedIndex="0"
                          SelectionChanged="SidebarNav_SelectionChanged">
                    <ListViewItem Tag="appearance">
                        <StackPanel Orientation="Horizontal" Spacing="10" Padding="4,6">
                            <FontIcon Glyph="&#xE790;" FontSize="15" />
                            <TextBlock x:Name="NavAppearanceText" Text="រូបរាង" VerticalAlignment="Center" />
                        </StackPanel>
                    </ListViewItem>
                    <ListViewItem Tag="about">
                        <StackPanel Orientation="Horizontal" Spacing="10" Padding="4,6">
                            <FontIcon Glyph="&#xE946;" FontSize="15" />
                            <TextBlock x:Name="NavAboutText" Text="អំពីកម្មវិធី" VerticalAlignment="Center" />
                        </StackPanel>
                    </ListViewItem>
                </ListView>

                <Button x:Name="SidebarLanguageButton"
                        Grid.Row="1"
                        HorizontalAlignment="Stretch"
                        Margin="4,6,4,2"
                        Click="SidebarLanguageButton_Click">
                    <StackPanel Orientation="Horizontal" Spacing="8" HorizontalAlignment="Center">
                        <FontIcon Glyph="&#xF2B7;" FontSize="13" />
                        <TextBlock x:Name="SidebarLanguageText" Text="ភាសា៖ ខ្មែរ" FontSize="12" />
                    </StackPanel>
                </Button>
            </Grid>
        </Border>

        <!-- Right Settings Content Area -->
        <ScrollViewer Grid.Column="1" VerticalScrollBarVisibility="Auto">
            <Grid Padding="0,2,10,4">
                <!-- Standard Settings Card Pattern -->
                <StackPanel x:Name="AppearanceSection" Spacing="10" Visibility="Visible">
                    <TextBlock x:Name="SectionAppearanceHeader" Text="រូបរាង និងពណ៌" FontSize="16" FontWeight="SemiBold" Margin="0,0,0,2" />

                    <Border CornerRadius="8" Padding="14,10"
                            Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                            BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                            BorderThickness="1">
                        <Grid ColumnSpacing="12">
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="*" />
                                <ColumnDefinition Width="Auto" />
                            </Grid.ColumnDefinitions>
                            <StackPanel VerticalAlignment="Center" Spacing="2">
                                <TextBlock x:Name="LanguageRowTitle" FontWeight="SemiBold" FontSize="13" />
                                <TextBlock x:Name="LanguageRowSubtitle" FontSize="11.5"
                                           Foreground="{ThemeResource TextFillColorSecondaryBrush}" TextWrapping="Wrap" />
                            </StackPanel>
                            <ComboBox x:Name="LanguageCombo" Grid.Column="1" Width="168" VerticalAlignment="Center"
                                      SelectionChanged="LanguageCombo_SelectionChanged" />
                        </Grid>
                    </Border>

                    <Border CornerRadius="8" Padding="14,10"
                            Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                            BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                            BorderThickness="1">
                        <Grid ColumnSpacing="12">
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="*" />
                                <ColumnDefinition Width="Auto" />
                            </Grid.ColumnDefinitions>
                            <StackPanel VerticalAlignment="Center" Spacing="2">
                                <TextBlock x:Name="AppThemeRowTitle" FontWeight="SemiBold" FontSize="13" />
                                <TextBlock x:Name="AppThemeRowSubtitle" FontSize="11.5"
                                           Foreground="{ThemeResource TextFillColorSecondaryBrush}" TextWrapping="Wrap" />
                            </StackPanel>
                            <ComboBox x:Name="AppThemeCombo" Grid.Column="1" Width="168" VerticalAlignment="Center"
                                      SelectionChanged="AppThemeCombo_SelectionChanged" />
                        </Grid>
                    </Border>
                </StackPanel>

                <!-- About & Copyright Section -->
                <StackPanel x:Name="AboutSection" Spacing="10" Visibility="Collapsed">
                    <TextBlock x:Name="SectionAboutHeader" Text="អំពីកម្មវិធី" FontSize="16" FontWeight="SemiBold" />
                    <TextBlock x:Name="AboutSubtitleText" FontWeight="SemiBold" />
                    <TextBlock x:Name="AboutDescText" TextWrapping="Wrap" Opacity="0.85" />
                    <!-- Copyright & Developed By Card (See Section 5) -->
                    <Border CornerRadius="8"
                            Padding="12"
                            Margin="0,6,0,0"
                            Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                            BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                            BorderThickness="1">
                        <StackPanel Spacing="4">
                            <TextBlock x:Name="CopyrightLine1Text" FontWeight="SemiBold" FontSize="13" />
                            <TextBlock x:Name="CopyrightLine2Text" FontSize="12" Opacity="0.85" />
                        </StackPanel>
                    </Border>
                </StackPanel>
            </Grid>
        </ScrollViewer>
    </Grid>
</ContentDialog>
```

---

## 5. Copyright & "Developed by" Branding Style

Use consistent Agentech / AgentOS attribution across UI, assembly metadata, and installers:

### In-App About Card (`SettingsDialog` → About)
```xml
<Border CornerRadius="8"
        Padding="12"
        Margin="0,6,0,0"
        Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
        BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
        BorderThickness="1">
    <StackPanel Spacing="4">
        <TextBlock x:Name="CopyrightLine1Text" FontWeight="SemiBold" FontSize="13" />
        <TextBlock x:Name="CopyrightLine2Text" FontSize="12" Opacity="0.85" />
    </StackPanel>
</Border>
```

- **Khmer:**
  - Line 1: `រក្សាសិទ្ធិ © ដោយ agentech`
  - Line 2: `អភិវឌ្ឍដោយ agentos`
- **English:**
  - Line 1: `Copyright © by agentech`
  - Line 2: `Developed by agentos`

### `.csproj` Assembly Metadata
```xml
<Company>agentech</Company>
<Authors>agentos</Authors>
<Copyright>Copyright © by agentech — Developed by agentos</Copyright>
```

### Inno Setup Installer Metadata (`[Setup]`)
```ini
AppPublisher=agentech (developed by agentos)
AppCopyright=Copyright © by agentech — Developed by agentos
```

---

## 6. Khmer & English Bilingual Localization

### Rules
1. **Default language is Khmer (`AppLanguage.Khmer`)**; English (`AppLanguage.English`) is secondary.
2. Provide **instant 1-click toggle** (no app restart) from:
   - Top-bar button (`&#xF2B7;` + `ខ្មែរ` / `EN`)
   - Settings sidebar footer (`&#xF2B7;` + `ភាសា៖ ខ្មែរ` / `Lang: English`)
   - Settings → Appearance `LanguageCombo` (`ខ្មែរ (Khmer)` / `English`)
3. Persist `Language` in `%LOCALAPPDATA%\<AppName>\settings.json`.
4. For Khmer text blocks/editors, allow generous line height (`LineHeightMultiplier = 1.45` or `LineHeight="26"` at `16px`) so stacked Coeng subscripts (`្`) and above/below vowels never clip.

### `AppLanguage` & `AppStrings` Pattern
```csharp
public enum AppLanguage { Khmer, English }

public static class AppStrings
{
    public static AppLanguage Current { get; set; } = AppLanguage.Khmer;
    public static bool IsKhmer => Current == AppLanguage.Khmer;
    public static string T(string km, string en) => IsKhmer ? km : en;

    public static string LanguageButtonLabel => IsKhmer ? "ខ្មែរ" : "EN";
    public static string LanguageTooltip => T("ប្តូរភាសា: ខ្មែរ / English", "Switch Language: Khmer / English");
    public static string CommandPaletteTitle => T("បញ្ជីពាក្យបញ្ជា (Command Palette)", "Command Palette");
    public static string CommandPalettePlaceholder => T("ស្វែងរកពាក្យបញ្ជា ឬ Theme...", "Search commands or themes...");
    public static string SettingsTitle => T("ការកំណត់", "Settings");
    public static string ShortcutsTitle => T("ផ្លូវកាត់ក្តារចុច", "Keyboard Shortcuts");
    public static string Apply => T("អនុវត្ត", "Apply");
    public static string Cancel => T("បោះបង់", "Cancel");
    public static string Close => T("បិទ", "Close");

    public static string ThemeSystem => T("តាមប្រព័ន្ធ", "System Default");
    public static string ThemeDark => T("ងងឹត", "Dark");
    public static string ThemeLight => T("ភ្លឺ", "Light");

    public static string CopyrightLine1 => T("រក្សាសិទ្ធិ © ដោយ agentech", "Copyright © by agentech");
    public static string CopyrightLine2 => T("អភិវឌ្ឍដោយ agentos", "Developed by agentos");

    public static string ThemeTooltip(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Dark => T("ផ្ទៃកម្មវិធី: ងងឹត (ចុចដើម្បីប្តូរ)", "App Theme: Dark (click to switch)"),
        AppThemeMode.Light => T("ផ្ទៃកម្មវិធី: ភ្លឺ (ចុចដើម្បីប្តូរ)", "App Theme: Light (click to switch)"),
        _ => T("ផ្ទៃកម្មវិធី: តាមប្រព័ន្ធ (ចុចដើម្បីប្តូរ)", "App Theme: System Default (click to switch)")
    };
}
```

---

## 7. Light, Dark & System Mode Theme Sync

### `AppThemeMode` & Cycle Behavior
```csharp
public enum AppThemeMode { System, Dark, Light }
```
Clicking `ThemeToggleButton` cycles `System → Dark → Light → System`, saves settings, and updates icon + tooltip:
- `System` → `"\uE793"`
- `Dark` → `"\uE708"`
- `Light` → `"\uE706"`

### Complete Theme Propagation (Root + Popups + TitleBar + Live Windows Sync)
WinUI 3 popups (`Flyout`, `ContentDialog`) and title-bar caption buttons do NOT always inherit `RequestedTheme` automatically. Always apply all 4 layers:

```csharp
private readonly UISettings _uiSettings = new();

// Subscribe in constructor; unsubscribe in Window.Closed
_uiSettings.ColorValuesChanged += (s, a) =>
{
    if (_options.AppTheme == AppThemeMode.System)
        DispatcherQueue.TryEnqueue(() => ApplyAppTheme(AppThemeMode.System));
};

private void ApplyAppTheme(AppThemeMode mode)
{
    _options.AppTheme = mode;
    ElementTheme elementTheme = mode switch
    {
        AppThemeMode.Dark => ElementTheme.Dark,
        AppThemeMode.Light => ElementTheme.Light,
        _ => ElementTheme.Default
    };

    WindowRootGrid.RequestedTheme = elementTheme;
    ShortcutHintsBar.RequestedTheme = elementTheme;
    // Propagate to any Flyout root content as well

    bool isDark = mode switch
    {
        AppThemeMode.Dark => true,
        AppThemeMode.Light => false,
        _ => IsSystemDarkTheme()
    };

    UpdateTitleBarCaptionColors(isDark);

    ThemeToggleIcon.Glyph = mode switch
    {
        AppThemeMode.Dark => "\uE708",
        AppThemeMode.Light => "\uE706",
        _ => "\uE793"
    };
    string tip = AppStrings.ThemeTooltip(mode);
    ToolTipService.SetToolTip(ThemeToggleButton, tip);
    AutomationProperties.SetName(ThemeToggleButton, tip);
}

private bool IsSystemDarkTheme()
{
    try
    {
        Color bg = _uiSettings.GetColorValue(UIColorType.Background);
        return (bg.R + bg.G + bg.B) < 384;
    }
    catch { return true; }
}

private void UpdateTitleBarCaptionColors(bool isDark)
{
    var titleBar = AppWindow.TitleBar;
    if (titleBar is null) return;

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
```

---

## 8. Command Palette Icon Style & Modal Style

### Top-Bar Icon & Trigger
- Glyph: `&#xE721;` (`FontSize="14"`, `Padding="6,4"`), opened via button click or `Ctrl+Shift+P`.

### Modal XAML (`CommandPaletteDialog.xaml`)
- `ContentDialogMaxWidth = 580`, `CornerRadius = 16`, `OverlayCornerRadius = 16`, `DefaultButton = "Close"`.
- Header: `MinWidth="460"`, title `FontSize="18" FontWeight="SemiBold"`, right-side `&#xE8BB;` close button.
- Content (`Width="480" Spacing="10"`):
  - Auto-focused `FilterBox` (`TextBox`) on `Opened`.
  - `ListView` (`Height="310"`, `SelectionMode="Single"`, `IsItemClickEnabled="True"`), 2-column row (`Padding="4,6"`): command title on left + muted `Consolas` `11px` `Opacity="0.7"` shortcut on right.

```xml
<ContentDialog
    x:Class="MyApp.Views.CommandPaletteDialog"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    CornerRadius="16"
    CloseButtonText="បិទ"
    DefaultButton="Close">

    <ContentDialog.Resources>
        <x:Double x:Key="ContentDialogMaxWidth">580</x:Double>
        <CornerRadius x:Key="OverlayCornerRadius">16</CornerRadius>
    </ContentDialog.Resources>

    <ContentDialog.Title>
        <Grid HorizontalAlignment="Stretch" MinWidth="460">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="Auto" />
            </Grid.ColumnDefinitions>
            <TextBlock x:Name="DialogTitleText"
                       Text="Command Palette"
                       FontSize="18"
                       FontWeight="SemiBold"
                       VerticalAlignment="Center" />
            <Button x:Name="ModalCloseButton"
                    Grid.Column="1"
                    Click="ModalCloseButton_Click"
                    CornerRadius="8"
                    Padding="8,6"
                    Background="Transparent"
                    BorderThickness="0">
                <FontIcon Glyph="&#xE8BB;" FontSize="12" />
            </Button>
        </Grid>
    </ContentDialog.Title>

    <StackPanel Spacing="10" Width="480">
        <TextBox x:Name="FilterBox"
                 PlaceholderText="ស្វែងរកពាក្យបញ្ជា ឬ Theme... / Search commands or themes..."
                 TextChanged="FilterBox_TextChanged"
                 KeyDown="FilterBox_KeyDown" />

        <ListView x:Name="CommandList"
                  Height="310"
                  SelectionMode="Single"
                  IsItemClickEnabled="True"
                  ItemClick="CommandList_ItemClick">
            <ListView.ItemTemplate>
                <DataTemplate>
                    <Grid Padding="4,6">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="Auto" />
                        </Grid.ColumnDefinitions>
                        <TextBlock Text="{Binding Title}" VerticalAlignment="Center" />
                        <TextBlock Grid.Column="1"
                                   Text="{Binding Shortcut}"
                                   FontFamily="Consolas"
                                   FontSize="11"
                                   Opacity="0.7"
                                   VerticalAlignment="Center"
                                   Margin="12,0,0,0" />
                    </Grid>
                </DataTemplate>
            </ListView.ItemTemplate>
        </ListView>
    </StackPanel>
</ContentDialog>
```

### Command Palette Code-Behind Pattern
```csharp
public sealed record PaletteCommandItem(string Title, string Shortcut, Action Execute);
```
- `Opened += (_, _) => FilterBox.Focus(FocusState.Programmatic);`
- `FilterBox_TextChanged`: filter by `Title` or `Shortcut` (case-insensitive) and reset `CommandList.SelectedIndex = 0`.
- `FilterBox_KeyDown`:
  - `VirtualKey.Down` / `VirtualKey.Up` → move `SelectedIndex` + `ScrollIntoView`.
  - `VirtualKey.Enter` → capture `SelectedCommand`, set `e.Handled = true`, call `Hide()`.
- `CommandList_ItemClick` → capture `SelectedCommand` and call `Hide()`.
- After `await dialog.ShowAsync()`, invoke `dialog.SelectedCommand?.Execute()` **after** `_isDialogOpen = false` so commands that open another modal (Settings, Shortcuts) work seamlessly.

---

## 9. Bottom Hints Bar Style (Fluent Rounded Keycaps)

### Design Spec
- Docked in `Grid.Row="1"` of the root `Grid`.
- **Container `Border`:** `CornerRadius="10"`, `Margin="6,2,6,6"`, `Padding="10,4"`, `Background="{ThemeResource LayerFillColorDefaultBrush}"`, `BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"`, `BorderThickness="1"`.
- **Keycap Badge (`Border`):** `CornerRadius="4"`, `Padding="5,1"`, `Background="{ThemeResource ControlFillColorDefaultBrush}"`, `BorderBrush="{ThemeResource ControlStrokeColorDefaultBrush}"`, `BorderThickness="1"`.
  - Primary/featured badge (`Ctrl+Shift+P`): `Foreground="{ThemeResource AccentTextFillColorPrimaryBrush}"`.
  - Standard badges: `Foreground="{ThemeResource TextFillColorPrimaryBrush}"`.
  - Typography: `FontFamily="Consolas" FontSize="10.5" FontWeight="SemiBold"`.
- **Hint Label:** `FontSize="11"`, `VerticalAlignment="Center"`, `Foreground="{ThemeResource TextFillColorSecondaryBrush}"`.
- **Dismiss Button (`HideHintsBarButton`):** Right-aligned `×` (`&#xE8BB;`, `FontSize="10"`), `CornerRadius="6"`, `Padding="6,2"`, `Height="22"`, `MinWidth="0"`, `MinHeight="0"`, `Background="Transparent"`, `BorderThickness="0"`.
- **Toggle Shortcut:** `Ctrl + Shift + H` toggles `ShortcutHintsBar.Visibility` between `Visible` and `Collapsed`.
- **Responsive Breakpoint:** Add `VisualStateManager` `AdaptiveTrigger` (`WideState` `MinWindowWidth="860"`, `CompactState` `MinWindowWidth="0"`) to collapse secondary hint items on narrow windows.

```xml
<!-- Toggleable Fluent Rounded Keycap Shortcut Hints Bar (Ctrl+Shift+H) -->
<Border x:Name="ShortcutHintsBar"
        Grid.Row="1"
        CornerRadius="10"
        Margin="6,2,6,6"
        Background="{ThemeResource LayerFillColorDefaultBrush}"
        BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
        BorderThickness="1"
        Padding="10,4">
    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*" />
            <ColumnDefinition Width="Auto" />
        </Grid.ColumnDefinitions>

        <StackPanel Orientation="Horizontal" Spacing="12" VerticalAlignment="Center">
            <!-- Featured Accent Keycap -->
            <StackPanel Orientation="Horizontal" Spacing="5" VerticalAlignment="Center">
                <Border CornerRadius="4" Padding="5,1"
                        Background="{ThemeResource ControlFillColorDefaultBrush}"
                        BorderBrush="{ThemeResource ControlStrokeColorDefaultBrush}"
                        BorderThickness="1">
                    <TextBlock Text="Ctrl+Shift+P" FontFamily="Consolas" FontSize="10.5" FontWeight="SemiBold"
                               Foreground="{ThemeResource AccentTextFillColorPrimaryBrush}" />
                </Border>
                <TextBlock x:Name="HintPaletteLabel" Text="ពាក្យបញ្ជា" FontSize="11" VerticalAlignment="Center"
                           Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
            </StackPanel>

            <!-- Standard Keycap Item -->
            <StackPanel x:Name="HintSettingsItem" Orientation="Horizontal" Spacing="5" VerticalAlignment="Center">
                <Border CornerRadius="4" Padding="5,1"
                        Background="{ThemeResource ControlFillColorDefaultBrush}"
                        BorderBrush="{ThemeResource ControlStrokeColorDefaultBrush}"
                        BorderThickness="1">
                    <TextBlock Text="Ctrl+," FontFamily="Consolas" FontSize="10.5" FontWeight="SemiBold"
                               Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                </Border>
                <TextBlock x:Name="HintSettingsLabel" Text="ការកំណត់" FontSize="11" VerticalAlignment="Center"
                           Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
            </StackPanel>
        </StackPanel>

        <Button x:Name="HideHintsBarButton"
                Grid.Column="1"
                CornerRadius="6"
                Padding="6,2"
                MinWidth="0"
                MinHeight="0"
                Height="22"
                Background="Transparent"
                BorderThickness="0"
                Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                Click="HideHintsBarButton_Click">
            <FontIcon Glyph="&#xE8BB;" FontSize="10" />
        </Button>
    </Grid>
</Border>
```

---

## 10. New Project Verification Checklist

Before finishing any new WinUI 3 project using this skill, verify:
1. Top-bar icons use the exact Segoe Fluent glyphs (`&#xF2B7;`, `&#xE721;`, `&#xE793;`/`&#xE708;`/`&#xE706;`, `&#xE765;`, `&#xE713;`) with localized tooltips & `AutomationProperties.Name`.
2. All modals (`ShortcutsDialog`, `SettingsDialog`, `CommandPaletteDialog`) use `CornerRadius="16"`, `OverlayCornerRadius="16"`, right-side `&#xE8BB;` close button, and receive `RequestedTheme = WindowRootGrid.RequestedTheme`.
3. `SettingsDialog` uses the `180px` rounded sidebar (`CornerRadius="12"`), `CardBackgroundFillColorDefaultBrush` settings cards (`CornerRadius="8"`), sidebar footer language switcher, and live theme/language preview.
4. About section + `.csproj` + installer display `Copyright © by agentech` / `Developed by agentos` (and Khmer `រក្សាសិទ្ធិ © ដោយ agentech` / `អភិវឌ្ឍដោយ agentos`).
5. Language defaults to Khmer (`ខ្មែរ`) with 1-click toggle to English (`EN`) and persists to `settings.json`.
6. Theme supports `System`, `Dark`, and `Light`, updates `AppWindow.TitleBar` caption colors, and responds live to `UISettings.ColorValuesChanged`.
7. Bottom Hints Bar renders Fluent rounded keycaps (`CornerRadius="10"` outer, `CornerRadius="4"` keycaps), hides via `×`, toggles with `Ctrl+Shift+H`, and adapts below `860px` width.
8. `dotnet build` succeeds cleanly and the running WinUI 3 window verifies Light, Dark, Khmer, English, and all 3 modals.
