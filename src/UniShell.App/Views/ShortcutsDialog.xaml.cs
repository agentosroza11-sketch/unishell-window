using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using UniShell.App.Services;

namespace UniShell.App.Views;

public sealed partial class ShortcutsDialog : ContentDialog
{
    public ShortcutsDialog()
    {
        InitializeComponent();

        DialogTitleText.Text = AppStrings.ShortcutsTitle;
        CloseButtonText = AppStrings.Close;
        AutomationProperties.SetName(ModalCloseButton, AppStrings.Close);

        CatTabsText.Text = AppStrings.ShortcutsCatTabs;
        CatToolsText.Text = AppStrings.ShortcutsCatTools;
        CatUninoText.Text = AppStrings.ShortcutsCatUnino;

        DescNewTab.Text = AppStrings.T("បើកផ្ទាំង Terminal ថ្មី", "New terminal tab");
        DescDupTab.Text = AppStrings.T("ចម្លងផ្ទាំងបច្ចុប្បន្ន (ថតដូចគ្នា)", "Duplicate active tab (same folder)");
        DescCloseTab.Text = AppStrings.T("បិទផ្ទាំងបច្ចុប្បន្ន", "Close active tab");
        DescSwitchTab.Text = AppStrings.T("ប្តូរទៅផ្ទាំងបន្ទាប់ (Shift ថយក្រោយ)", "Switch to next tab (Shift for previous)");
        DescGrid.Text = AppStrings.T("បើកក្រឡា Terminal ច្រើន (ជួរដេក × ជួរឈរ)", "Open Multi-Terminal Grid (Rows × Cols)");
        DescSplit.Text = AppStrings.T("បំបែករហ័ស 1×2 (ជួរឈរ) / 2×1 (ជួរដេក)", "Quick split 1×2 (columns) / 2×1 (rows)");
        DescPaneNav.Text = AppStrings.T("ផ្លាស់ប្តូរផ្ទាំងសកម្មក្នុងក្រឡា (Grid)", "Move focus between grid panes");
        DescZoomPane.Text = AppStrings.T("ពង្រីក / បង្រួមផ្ទាំងសកម្មពេញផ្ទាំង", "Zoom / unzoom active pane");
        DescFullscreen.Text = AppStrings.T("បង្ហាញ / ចាកចេញពីពេញអេក្រង់", "Toggle fullscreen terminal");
        DescToggleHints.Text = AppStrings.T("បង្ហាញ / លាក់របារជំនួយផ្លូវកាត់ខាងក្រោម", "Show / hide bottom shortcut hints bar");

        DescPalette.Text = AppStrings.T("បើក Command Palette (ស្វែងរកពាក្យបញ្ជា/Theme)", "Open Command Palette (actions & themes)");
        DescSnipPaste.Text = AppStrings.T("បិទភ្ជាប់ ឬអូសទម្លាក់រូបភាព/វីដេអូ Snipping Tool សម្រាប់ AI", "Paste or drag-drop Snipping Tool image/video for AI");
        DescShiftEnter.Text = AppStrings.T("ចុះបន្ទាត់ថ្មីដោយមិនដំណើរការពាក្យបញ្ជា", "Insert new line without executing command");
        DescCtrlClick.Text = AppStrings.T("បើកតំណឯកសារ (PDF, PNG...) ឬ URL ដោយកម្មវិធីដើម Windows", "Open file link (PDF, PNG...) or URL with default Windows app");
        DescSearch.Text = AppStrings.T("ស្វែងរកអត្ថបទខ្មែរ/អង់គ្លេសក្នុង Terminal", "Search Khmer/English in scrollback");
        DescClear.Text = AppStrings.T("សម្អាតអេក្រង់ និងប្រវត្តិ Terminal", "Clear screen & scrollback buffer");
        DescCopyPaste.Text = AppStrings.T("ចម្លង / បិទភ្ជាប់អត្ថបទ UTF-8 និងខ្មែរ", "Copy selection / Paste UTF-8 & Khmer");
        DescZoom.Text = AppStrings.T("ពង្រីក / បង្រួម / កំណត់ទំហំអក្សរដើម (11px)", "Zoom font in / out / reset (11px)");
        DescUnino.Text = AppStrings.T("បើកកម្មវិធីកែអត្ថបទ unino (គាំទ្រភាសាខ្មែរ)", "Launch unino editor (Khmer Unicode ready)");
        DescSettings.Text = AppStrings.T("បើកការកំណត់ UniShell", "Open UniShell Settings");
        DescShortcuts.Text = AppStrings.T("បង្ហាញបញ្ជីផ្លូវកាត់ក្តារចុចនេះ", "Show this Shortcuts dialog");

        DescUninoSave.Text = AppStrings.T("រក្សាទុកឯកសារ (Save As / Quick Save UTF-8)", "Write Out (Save As) / Quick Save UTF-8");
        DescUninoExit.Text = AppStrings.T("ចាកចេញពី unino / ជំនួយ", "Exit unino / Help");
        DescUninoCut.Text = AppStrings.T("កាត់បន្ទាត់ / បិទភ្ជាប់បន្ទាត់", "Cut line / Paste line");
        DescUninoSearch.Text = AppStrings.T("ស្វែងរកអត្ថបទខ្មែរ-អង់គ្លេស / Undo & Redo", "Search Khmer/English / Undo & Redo");
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }
}
