using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using UniShell.App.Services;

namespace UniShell.App.Views;

public sealed record ShortcutHintRow(string Category, string Keys, string Description);
public sealed record ShortcutHintGroup(string Category, IReadOnlyList<ShortcutHintRow> Items);

public sealed partial class ShortcutsDialog : ContentDialog
{
    private readonly List<ShortcutHintRow> _allShortcuts;

    public ShortcutsDialog()
    {
        InitializeComponent();

        DialogTitleText.Text = AppStrings.ShortcutsTitle;
        CloseButtonText = AppStrings.Close;
        ShortcutSearchBox.PlaceholderText = AppStrings.T(
            "ស្វែងរកផ្លូវកាត់ (ឧ. Ctrl+Shift+P, unino, grid)...",
            "Filter shortcuts (e.g. Ctrl+Shift+P, unino, grid)...");
        AutomationProperties.SetName(ModalCloseButton, AppStrings.Close);

        string catTools = AppStrings.ShortcutsCatTools;
        string catTabs = AppStrings.ShortcutsCatTabs;
        string catUnino = AppStrings.ShortcutsCatUnino;

        _allShortcuts =
        [
            new(catTools, "Ctrl + Shift + P", AppStrings.T("បើក Command Palette (ស្វែងរកពាក្យបញ្ជា/Theme)", "Open Command Palette (actions & themes)")),
            new(catTools, "Ctrl + V / Drop", AppStrings.T("បិទភ្ជាប់ ឬអូសទម្លាក់រូបភាព/វីដេអូ Snipping Tool សម្រាប់ AI", "Paste or drag-drop Snipping Tool image/video for AI")),
            new(catTools, "Shift + Enter", AppStrings.T("ចុះបន្ទាត់ថ្មីដោយមិនដំណើរការពាក្យបញ្ជា", "Insert new line without executing command")),
            new(catTools, "Ctrl + Click", AppStrings.T("បើកតំណឯកសារ (PDF, PNG...) ឬ URL ដោយកម្មវិធីដើម Windows", "Open file link (PDF, PNG...) or URL with default Windows app")),
            new(catTools, "Ctrl + Shift + F", AppStrings.T("ស្វែងរកអត្ថបទខ្មែរ/អង់គ្លេសក្នុង Terminal", "Search Khmer/English in scrollback")),
            new(catTools, "Ctrl + Shift + L", AppStrings.T("សម្អាតអេក្រង់ និងប្រវត្តិ Terminal", "Clear screen & scrollback buffer")),
            new(catTools, "Ctrl + Shift + C / V", AppStrings.T("ចម្លង / បិទភ្ជាប់អត្ថបទ UTF-8 និងខ្មែរ", "Copy selection / Paste UTF-8 & Khmer")),
            new(catTools, "Ctrl + (+ / - / 0)", AppStrings.T("ពង្រីក / បង្រួម / កំណត់ទំហំអក្សរដើម (11px)", "Zoom font in / out / reset (11px)")),
            new(catTools, "Ctrl + Shift + N", AppStrings.T("បើកកម្មវិធីកែអត្ថបទ unino (គាំទ្រភាសាខ្មែរ)", "Launch unino editor (Khmer Unicode ready)")),
            new(catTools, "Ctrl + ,", AppStrings.T("បើកការកំណត់ UniShell", "Open UniShell Settings")),
            new(catTools, "Ctrl + Shift + ?", AppStrings.T("បង្ហាញបញ្ជីផ្លូវកាត់ក្តារចុចនេះ", "Show this Shortcuts dialog")),

            new(catTabs, "Ctrl + Shift + T", AppStrings.T("បើកផ្ទាំង Terminal ថ្មី", "New terminal tab")),
            new(catTabs, "Ctrl + Shift + B", AppStrings.T("ចម្លងផ្ទាំងបច្ចុប្បន្ន (ថតដូចគ្នា)", "Duplicate active tab (same folder)")),
            new(catTabs, "Ctrl + Shift + W", AppStrings.T("បិទផ្ទាំងបច្ចុប្បន្ន", "Close active tab")),
            new(catTabs, "Ctrl + Tab", AppStrings.T("ប្តូរទៅផ្ទាំងបន្ទាប់ (Shift ថយក្រោយ)", "Switch to next tab (Shift for previous)")),
            new(catTabs, "Ctrl + Shift + G", AppStrings.T("បើកក្រឡា Terminal ច្រើន (ជួរដេក × ជួរឈរ)", "Open Multi-Terminal Grid (Rows × Cols)")),
            new(catTabs, "Ctrl + Shift + D / E", AppStrings.T("បំបែករហ័ស 1×2 (ជួរឈរ) / 2×1 (ជួរដេក)", "Quick split 1×2 (columns) / 2×1 (rows)")),
            new(catTabs, "Alt + Arrows", AppStrings.T("ផ្លាស់ប្តូរផ្ទាំងសកម្មក្នុងក្រឡា (Grid)", "Move focus between grid panes")),
            new(catTabs, "Ctrl + Shift + Z", AppStrings.T("ពង្រីក / បង្រួមផ្ទាំងសកម្មពេញផ្ទាំង", "Zoom / unzoom active pane")),
            new(catTabs, "F11 / Alt + Enter", AppStrings.T("បង្ហាញ / ចាកចេញពីពេញអេក្រង់", "Toggle fullscreen terminal")),
            new(catTabs, "Ctrl + Shift + H", AppStrings.T("បង្ហាញ / លាក់របារជំនួយផ្លូវកាត់ខាងក្រោម", "Show / hide bottom shortcut hints bar")),

            new(catUnino, "Ctrl + O / Ctrl + S", AppStrings.T("រក្សាទុកឯកសារ (Save As / Quick Save UTF-8)", "Write Out (Save As) / Quick Save UTF-8")),
            new(catUnino, "Ctrl + X / Ctrl + G", AppStrings.T("ចាកចេញពី unino / ជំនួយ", "Exit unino / Help")),
            new(catUnino, "Ctrl + K / Ctrl + U", AppStrings.T("កាត់បន្ទាត់ / បិទភ្ជាប់បន្ទាត់", "Cut line / Paste line")),
            new(catUnino, "Ctrl + W / Alt + U/E", AppStrings.T("ស្វែងរកអត្ថបទខ្មែរ-អង់គ្លេស / Undo & Redo", "Search Khmer/English / Undo & Redo")),
        ];

        ApplyFilter(string.Empty);
    }

    private void ApplyFilter(string query)
    {
        IEnumerable<ShortcutHintRow> filtered = string.IsNullOrWhiteSpace(query)
            ? _allShortcuts
            : _allShortcuts.Where(s =>
                s.Keys.Contains(query, StringComparison.OrdinalIgnoreCase)
                || s.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                || s.Category.Contains(query, StringComparison.OrdinalIgnoreCase));

        ShortcutGroupsControl.ItemsSource = filtered
            .GroupBy(s => s.Category)
            .Select(g => new ShortcutHintGroup(g.Key, g.ToList()))
            .ToList();
    }

    private void ShortcutSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(ShortcutSearchBox.Text.Trim());
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e) => Hide();
}
