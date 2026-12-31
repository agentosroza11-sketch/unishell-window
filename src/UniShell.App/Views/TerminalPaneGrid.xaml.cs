using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UniShell.App.Services;
using UniShell.Core.Profiles;
using UniShell.Rendering;
using Windows.UI;

namespace UniShell.App.Views;

/// <summary>
/// Hosts a dynamic Rows x Cols grid of independent <see cref="TerminalView"/> panes inside a single tab.
/// </summary>
public sealed partial class TerminalPaneGrid : UserControl, IDisposable
{
    private readonly ShellProfile _profile;
    private readonly TerminalRenderOptions _renderOptions;
    private readonly string? _workingDirectory;
    private readonly List<PaneEntry> _panes = new();
    private readonly SolidColorBrush _activeBorderBrush = new(Color.FromArgb(255, 136, 192, 208));
    private readonly SolidColorBrush _inactiveBorderBrush = new(Color.FromArgb(255, 42, 47, 58));
    private bool _isZoomed;
    private bool _disposed;

    internal ShellProfile Profile => _profile;
    public int GridRows { get; private set; } = 1;
    public int GridColumns { get; private set; } = 1;
    public bool IsZoomed => _isZoomed;
    public TerminalView? ActivePane { get; private set; }

    public event Action<string>? ActiveTitleChanged;
    public event Action? AllPanesClosed;

    private sealed class PaneEntry
    {
        public required TerminalView View { get; init; }
        public required Border Container { get; init; }
        public required Grid HeaderBar { get; init; }
        public required TextBlock HeaderTitle { get; init; }
        public int Row { get; set; }
        public int Col { get; set; }
    }

    public TerminalPaneGrid(ShellProfile profile, TerminalRenderOptions renderOptions, string? workingDirectory = null)
    {
        InitializeComponent();
        _profile = profile;
        _renderOptions = renderOptions;
        _workingDirectory = workingDirectory;
        SetGridLayout(1, 1);
    }

    public void SetGridLayout(int rows, int cols)
    {
        _isZoomed = false;
        rows = Math.Clamp(rows, 1, 4);
        cols = Math.Clamp(cols, 1, 4);

        GridRows = rows;
        GridColumns = cols;
        int targetCount = rows * cols;

        // Trim extra panes if shrinking
        while (_panes.Count > targetCount)
        {
            PaneEntry last = _panes[^1];
            _panes.RemoveAt(_panes.Count - 1);
            PaneHostGrid.Children.Remove(last.Container);
            last.View.Dispose();
        }

        // Rebuild row/column definitions
        PaneHostGrid.RowDefinitions.Clear();
        PaneHostGrid.ColumnDefinitions.Clear();

        for (int r = 0; r < rows; r++)
        {
            PaneHostGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        }

        for (int c = 0; c < cols; c++)
        {
            PaneHostGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        // Create any needed new panes
        while (_panes.Count < targetCount)
        {
            PaneEntry entry = CreatePaneEntry();
            _panes.Add(entry);
            PaneHostGrid.Children.Add(entry.Container);
        }

        // Position every pane in the grid
        bool showHeaders = targetCount > 1;
        for (int i = 0; i < _panes.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            PaneEntry pane = _panes[i];
            pane.Row = r;
            pane.Col = c;
            Grid.SetRow(pane.Container, r);
            Grid.SetColumn(pane.Container, c);
            Grid.SetRowSpan(pane.Container, 1);
            Grid.SetColumnSpan(pane.Container, 1);
            pane.Container.Visibility = Visibility.Visible;
            pane.HeaderBar.Visibility = showHeaders ? Visibility.Visible : Visibility.Collapsed;
            pane.Container.BorderThickness = showHeaders ? new Thickness(1.5) : new Thickness(0);
        }

        if (ActivePane is null || !_panes.Any(p => ReferenceEquals(p.View, ActivePane)))
        {
            SetActivePane(_panes[0]);
        }
        else
        {
            UpdateBorderHighlights();
            ActivePane.FocusInput();
        }
    }

    private PaneEntry CreatePaneEntry()
    {
        var view = new TerminalView(_profile, _renderOptions, _workingDirectory);

        var titleText = new TextBlock
        {
            Text = _profile.Name,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 4, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var closeBtn = new Button
        {
            Content = "×",
            FontSize = 12,
            Padding = new Thickness(6, 0, 6, 0),
            MinWidth = 0,
            MinHeight = 0,
            Height = 20,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(closeBtn, AppStrings.Close);

        var headerBar = new Grid
        {
            Height = 24,
            Background = (Brush)Application.Current.Resources["LayerFillColorDefaultBrush"],
            Visibility = Visibility.Collapsed
        };
        headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(titleText, 0);
        Grid.SetColumn(closeBtn, 1);
        headerBar.Children.Add(titleText);
        headerBar.Children.Add(closeBtn);

        var innerGrid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        innerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        innerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(headerBar, 0);
        Grid.SetRow(view, 1);
        innerGrid.Children.Add(headerBar);
        innerGrid.Children.Add(view);

        var container = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            BorderBrush = _inactiveBorderBrush,
            BorderThickness = new Thickness(0),
            Child = innerGrid
        };

        var entry = new PaneEntry
        {
            View = view,
            Container = container,
            HeaderBar = headerBar,
            HeaderTitle = titleText
        };

        view.PaneActivated += () => SetActivePane(entry);
        view.TitleChanged += title =>
        {
            if (!string.IsNullOrWhiteSpace(title))
            {
                titleText.Text = title;
                if (ReferenceEquals(ActivePane, view))
                {
                    ActiveTitleChanged?.Invoke(title);
                }
            }
        };

        view.ProcessExited += _ => RemovePane(entry);
        closeBtn.Click += (_, _) => RemovePane(entry);

        return entry;
    }

    private void RemovePane(PaneEntry entry)
    {
        if (!_panes.Remove(entry))
        {
            return;
        }

        PaneHostGrid.Children.Remove(entry.Container);
        entry.View.Dispose();

        if (_panes.Count == 0)
        {
            AllPanesClosed?.Invoke();
            return;
        }

        // Reflow remaining panes into a clean compact grid (and exit zoom if active)
        _isZoomed = false;
        int count = _panes.Count;
        int cols = Math.Min(GridColumns, count);
        int rows = (int)Math.Ceiling((double)count / cols);
        GridRows = rows;
        GridColumns = cols;

        PaneHostGrid.RowDefinitions.Clear();
        PaneHostGrid.ColumnDefinitions.Clear();
        for (int r = 0; r < rows; r++)
            PaneHostGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        for (int c = 0; c < cols; c++)
            PaneHostGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        bool showHeaders = count > 1;
        for (int i = 0; i < count; i++)
        {
            PaneEntry p = _panes[i];
            p.Row = i / cols;
            p.Col = i % cols;
            Grid.SetRow(p.Container, p.Row);
            Grid.SetColumn(p.Container, p.Col);
            Grid.SetRowSpan(p.Container, 1);
            Grid.SetColumnSpan(p.Container, 1);
            p.Container.Visibility = Visibility.Visible;
            p.HeaderBar.Visibility = showHeaders ? Visibility.Visible : Visibility.Collapsed;
            p.Container.BorderThickness = showHeaders ? new Thickness(1.5) : new Thickness(0);
        }

        SetActivePane(_panes[0]);
    }

    private void SetActivePane(PaneEntry entry)
    {
        ActivePane = entry.View;
        UpdateBorderHighlights();
        ActivePane.FocusInput();
    }

    private void UpdateBorderHighlights()
    {
        foreach (PaneEntry pane in _panes)
        {
            pane.Container.BorderBrush = ReferenceEquals(pane.View, ActivePane)
                ? _activeBorderBrush
                : _inactiveBorderBrush;
        }
    }

    public void MoveFocus(int dRow, int dCol)
    {
        if (_panes.Count <= 1 || _isZoomed)
        {
            return;
        }

        PaneEntry? current = _panes.FirstOrDefault(p => ReferenceEquals(p.View, ActivePane));
        if (current is null)
        {
            return;
        }

        int targetRow = Math.Clamp(current.Row + dRow, 0, GridRows - 1);
        int targetCol = Math.Clamp(current.Col + dCol, 0, GridColumns - 1);
        PaneEntry? next = _panes.FirstOrDefault(p => p.Row == targetRow && p.Col == targetCol);
        if (next is not null && !ReferenceEquals(next, current))
        {
            SetActivePane(next);
        }
    }

    public void ToggleZoomActivePane()
    {
        if (_panes.Count <= 1)
        {
            return;
        }

        PaneEntry? active = _panes.FirstOrDefault(p => ReferenceEquals(p.View, ActivePane)) ?? _panes[0];
        _isZoomed = !_isZoomed;

        if (_isZoomed)
        {
            foreach (PaneEntry pane in _panes)
            {
                if (ReferenceEquals(pane, active))
                {
                    pane.Container.Visibility = Visibility.Visible;
                    Grid.SetRow(pane.Container, 0);
                    Grid.SetColumn(pane.Container, 0);
                    Grid.SetRowSpan(pane.Container, GridRows);
                    Grid.SetColumnSpan(pane.Container, GridColumns);
                }
                else
                {
                    pane.Container.Visibility = Visibility.Collapsed;
                }
            }
        }
        else
        {
            foreach (PaneEntry pane in _panes)
            {
                pane.Container.Visibility = Visibility.Visible;
                Grid.SetRow(pane.Container, pane.Row);
                Grid.SetColumn(pane.Container, pane.Col);
                Grid.SetRowSpan(pane.Container, 1);
                Grid.SetColumnSpan(pane.Container, 1);
            }
        }

        active.View.FocusInput();
    }

    public void FocusActivePane()
    {
        ActivePane?.FocusInput();
    }

    public void RefreshStyle()
    {
        foreach (PaneEntry pane in _panes)
        {
            pane.View.RefreshStyle();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (PaneEntry pane in _panes)
        {
            pane.View.Dispose();
        }
        _panes.Clear();
    }
}
