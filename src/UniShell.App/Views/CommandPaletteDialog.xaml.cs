using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using UniShell.App.Services;
using Windows.System;

namespace UniShell.App.Views;

public sealed record PaletteCommandItem(string Title, string Shortcut, Action Execute);

public sealed partial class CommandPaletteDialog : ContentDialog
{
    private readonly IReadOnlyList<PaletteCommandItem> _allCommands;
    private List<PaletteCommandItem> _filtered = new();

    public PaletteCommandItem? SelectedCommand { get; private set; }

    public CommandPaletteDialog(IReadOnlyList<PaletteCommandItem> commands)
    {
        InitializeComponent();
        _allCommands = commands;

        DialogTitleText.Text = AppStrings.CommandPaletteTitle;
        CloseButtonText = AppStrings.Close;
        FilterBox.PlaceholderText = AppStrings.CommandPalettePlaceholder;
        AutomationProperties.SetName(ModalCloseButton, AppStrings.Close);

        ApplyFilter(string.Empty);
        Opened += (_, _) => FilterBox.Focus(FocusState.Programmatic);
    }

    private void ApplyFilter(string query)
    {
        _filtered = string.IsNullOrWhiteSpace(query)
            ? _allCommands.ToList()
            : _allCommands
                .Where(c => c.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                            || c.Shortcut.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

        CommandList.ItemsSource = _filtered;
        if (_filtered.Count > 0)
        {
            CommandList.SelectedIndex = 0;
        }
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(FilterBox.Text);
    }

    private void FilterBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down && _filtered.Count > 0)
        {
            CommandList.SelectedIndex = Math.Min(_filtered.Count - 1, CommandList.SelectedIndex + 1);
            CommandList.ScrollIntoView(CommandList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && _filtered.Count > 0)
        {
            CommandList.SelectedIndex = Math.Max(0, CommandList.SelectedIndex - 1);
            CommandList.ScrollIntoView(CommandList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter && CommandList.SelectedItem is PaletteCommandItem item)
        {
            SelectedCommand = item;
            e.Handled = true;
            Hide();
        }
    }

    private void CommandList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PaletteCommandItem item)
        {
            SelectedCommand = item;
            Hide();
        }
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }
}
