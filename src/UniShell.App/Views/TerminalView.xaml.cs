using System.Text.RegularExpressions;
using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using UniShell.App.Input;
using UniShell.App.Services;
using UniShell.Core.ConPty;
using UniShell.Core.Profiles;
using UniShell.Core.Terminal;
using UniShell.Rendering;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace UniShell.App.Views;

public sealed partial class TerminalView : UserControl, IDisposable
{
    private readonly ShellProfile _profile;
    private readonly TerminalRenderOptions _renderOptions;
    private readonly string? _workingDirectory;
    private readonly TerminalBuffer _buffer;
    private readonly VtParser _parser;
    private readonly TerminalRenderer _renderer;
    private readonly DispatcherTimer _blinkTimer;
    private readonly DispatcherTimer _toastTimer;

    private ConPtySession? _session;
    private int _scrollOffset;
    private bool _cursorBlinkOn = true;
    private bool _isSelecting;
    private TerminalSelection? _selection;
    private DateTime _lastLeftClickTime = DateTime.MinValue;
    private (int Row, int Col) _lastLeftClickCell = (-1, -1);
    private int _clickCount;
    private bool _suppressTextChanged;
    private bool _disposed;
    private List<(int ScrollOffset, int VisualRow)> _searchMatches = new();
    private int _searchMatchIndex = -1;

    private static readonly Regex UrlRegex = new(@"https?://[^\s<>""'\)\]]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public string? CurrentWorkingDirectory => _buffer.WorkingDirectory ?? _workingDirectory;
    public bool IsSearchOpen => SearchOverlay.Visibility == Visibility.Visible;

    public event Action<string>? TitleChanged;
    public event Action<int>? ProcessExited;
    public event Action? PaneActivated;

    public TerminalView(ShellProfile profile, TerminalRenderOptions renderOptions, string? workingDirectory = null)
    {
        InitializeComponent();

        _profile = profile;
        _renderOptions = renderOptions;
        _workingDirectory = workingDirectory;
        _buffer = new TerminalBuffer(120, 30);
        _parser = new VtParser(_buffer);
        _parser.ResponseRequested += reply => _session?.SendInput(reply);
        _renderer = new TerminalRenderer(_renderOptions);

        _buffer.BufferChanged += OnBufferChanged;
        _buffer.TitleChanged += title =>
            DispatcherQueue.TryEnqueue(() => TitleChanged?.Invoke(title));

        _blinkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(530) };
        _blinkTimer.Tick += (_, _) =>
        {
            _cursorBlinkOn = !_cursorBlinkOn;
            TerminalCanvas.Invalidate();
        };
        _blinkTimer.Start();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            CopiedToast.Visibility = Visibility.Collapsed;
        };

        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.IBeam);

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_blinkTimer.IsEnabled)
        {
            _blinkTimer.Start();
        }

        StartSessionIfNeeded();
        DispatcherQueue.TryEnqueue(FocusInput);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _blinkTimer.Stop();
    }

    public bool HasInputFocus =>
        ImeInputProxy.FocusState != FocusState.Unfocused || FocusState != FocusState.Unfocused;

    public async Task HandleExternalKeyDownAsync(KeyRoutedEventArgs e)
    {
        FocusInput();
        await HandleSpecialKeyAsync(e);
    }

    public void HandleExternalCharacter(char ch)
    {
        if (ch >= 0x20 && ch != 0x7F)
        {
            _selection = null;
            SendText(ch.ToString());
            FocusInput();
        }
    }

    public void FocusInput()
    {
        if (_disposed)
        {
            return;
        }

        if (!ImeInputProxy.Focus(FocusState.Programmatic))
        {
            Focus(FocusState.Programmatic);
        }
    }

    public void RefreshStyle()
    {
        RootGrid.Background = new SolidColorBrush(_renderOptions.Theme.Background);
        TerminalCanvas.ClearColor = _renderOptions.Theme.Background;
        UpdateTerminalGridSize();
        TerminalCanvas.Invalidate();
    }

    public void SendText(string text)
    {
        _session?.SendInput(text);
        _scrollOffset = 0;
        _cursorBlinkOn = true;
        TerminalCanvas.Invalidate();
    }

    public void ClearTerminal()
    {
        _buffer.ClearAll();
        _scrollOffset = 0;
        _selection = null;
        _session?.SendInput("\x0c"); // Ctrl+L redraw prompt
        TerminalCanvas.Invalidate();
    }

    public void OpenSearch()
    {
        SearchOverlay.Visibility = Visibility.Visible;
        SearchTextBox.Focus(FocusState.Programmatic);
        SearchTextBox.SelectAll();
    }

    public void CloseSearch()
    {
        SearchOverlay.Visibility = Visibility.Collapsed;
        _searchMatches.Clear();
        _searchMatchIndex = -1;
        SearchMatchCountText.Text = string.Empty;
        _selection = null;
        TerminalCanvas.Invalidate();
        FocusInput();
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string query = SearchTextBox.Text;
        _searchMatches = _buffer.FindMatches(query);
        _searchMatchIndex = _searchMatches.Count > 0 ? 0 : -1;
        JumpToCurrentSearchMatch();
    }

    private void SearchTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            CloseSearch();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter)
        {
            bool shift = IsKeyDown(VirtualKey.Shift);
            NavigateSearchMatch(shift ? -1 : 1);
            e.Handled = true;
        }
    }

    private void SearchPrevButton_Click(object sender, RoutedEventArgs e) => NavigateSearchMatch(-1);
    private void SearchNextButton_Click(object sender, RoutedEventArgs e) => NavigateSearchMatch(1);
    private void SearchCloseButton_Click(object sender, RoutedEventArgs e) => CloseSearch();

    private void NavigateSearchMatch(int delta)
    {
        if (_searchMatches.Count == 0)
        {
            return;
        }

        _searchMatchIndex = (_searchMatchIndex + delta + _searchMatches.Count) % _searchMatches.Count;
        JumpToCurrentSearchMatch();
    }

    private void JumpToCurrentSearchMatch()
    {
        if (_searchMatchIndex < 0 || _searchMatchIndex >= _searchMatches.Count)
        {
            SearchMatchCountText.Text = string.IsNullOrEmpty(SearchTextBox.Text) ? string.Empty : "0/0";
            _selection = null;
            TerminalCanvas.Invalidate();
            return;
        }

        (int offset, int visualRow) = _searchMatches[_searchMatchIndex];
        _scrollOffset = offset;
        _selection = new TerminalSelection(visualRow, 0, visualRow, _buffer.Columns);
        SearchMatchCountText.Text = $"{_searchMatchIndex + 1}/{_searchMatches.Count}";
        TerminalCanvas.Invalidate();
    }

    public bool CopySelection()
    {
        if (_selection is not { IsEmpty: false } sel)
        {
            return false;
        }

        string text = _buffer.ExtractSelectionText(sel.StartRow, sel.StartCol, sel.EndRow, sel.EndCol, _scrollOffset);
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var pkg = new DataPackage();
        pkg.SetText(text);
        Clipboard.SetContent(pkg);
        Clipboard.Flush();

        CopiedToastText.Text = AppStrings.T("✓ បានចម្លង", "✓ Copied");
        CopiedToast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
        return true;
    }

    public async Task PasteAsync()
    {
        try
        {
            DataPackageView content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Text))
            {
                return;
            }

            string text = await content.GetTextAsync();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            // Normalize Windows CRLF to CR for terminal input
            string normalized = text.Replace("\r\n", "\r").Replace("\n", "\r");
            if (_buffer.BracketedPasteMode)
            {
                SendText($"\x1b[200~{normalized}\x1b[201~");
            }
            else
            {
                SendText(normalized);
            }
        }
        catch
        {
        }
    }

    private void StartSessionIfNeeded()
    {
        if (_session is not null || _disposed)
        {
            return;
        }

        try
        {
            _session = ConPtySession.Start(_profile, (short)_buffer.Columns, (short)_buffer.Rows, _workingDirectory);
            _session.OutputReceived += OnPtyOutput;
            _session.ProcessExited += exitCode =>
                DispatcherQueue.TryEnqueue(() => ProcessExited?.Invoke(exitCode));
        }
        catch (Exception ex)
        {
            _parser.Feed($"\x1b[31mFailed to start shell '{_profile.Name}': {ex.Message}\x1b[0m\r\n");
        }
    }

    private void OnPtyOutput(string chunk)
    {
        _parser.Feed(chunk);
    }

    private void OnBufferChanged()
    {
        if (_disposed)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_disposed)
            {
                TerminalCanvas.Invalidate();
            }
        });
    }

    private void TerminalCanvas_CreateResources(CanvasControl sender, CanvasCreateResourcesEventArgs args)
    {
        try
        {
            _renderer.EnsureMetrics(sender);
            UpdateTerminalGridSize();
            TerminalCanvas.Invalidate();
        }
        catch (Exception ex)
        {
            ShowRenderError($"CreateResources error: {ex.Message}");
        }
    }

    private void TerminalCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateTerminalGridSize();
        TerminalCanvas.Invalidate();
    }

    private void UpdateTerminalGridSize()
    {
        if (TerminalCanvas.ActualWidth <= 0 || TerminalCanvas.ActualHeight <= 0)
        {
            return;
        }

        (short cols, short rows) = _renderer.CalculateGridSize(
            (float)TerminalCanvas.ActualWidth,
            (float)TerminalCanvas.ActualHeight);

        if (cols != _buffer.Columns || rows != _buffer.Rows)
        {
            _buffer.Resize(cols, rows);
            _session?.Resize(cols, rows);
        }
    }

    private void TerminalCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        try
        {
            TerminalSnapshot snapshot = _buffer.CreateSnapshot(_scrollOffset);
            _renderer.Render(args.DrawingSession, sender, snapshot, _selection, _cursorBlinkOn);
        }
        catch (Exception ex)
        {
            ShowRenderError($"Draw error: {ex.Message}");
        }
    }

    private void ShowRenderError(string message)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            RenderErrorText.Text = message;
            RenderErrorText.Visibility = Visibility.Visible;
        });
    }

    private async void TerminalView_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // If ImeInputProxy already handled it (or is the source), let ImeInputProxy_PreviewKeyDown run.
        if (ReferenceEquals(e.OriginalSource, ImeInputProxy))
        {
            return;
        }

        await HandleSpecialKeyAsync(e);
    }

    private void TerminalView_CharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs args)
    {
        // Safety net: if focus was on TerminalView instead of ImeInputProxy, still forward Unicode/Khmer chars!
        if (ImeInputProxy.FocusState != FocusState.Unfocused)
        {
            return;
        }

        char ch = args.Character;
        if (ch >= 0x20 && ch != 0x7F)
        {
            _selection = null;
            SendText(ch.ToString());
            args.Handled = true;
            FocusInput();
        }
    }

    private async void ImeInputProxy_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        await HandleSpecialKeyAsync(e);
    }

    private async Task HandleSpecialKeyAsync(KeyRoutedEventArgs e)
    {
        bool ctrl = IsKeyDown(VirtualKey.Control);
        bool alt = IsKeyDown(VirtualKey.Menu);
        bool shift = IsKeyDown(VirtualKey.Shift);

        // Ctrl+Shift+C -> Copy
        if (ctrl && shift && e.Key == VirtualKey.C)
        {
            CopySelection();
            e.Handled = true;
            return;
        }

        // Ctrl+Shift+V or Ctrl+V -> Paste
        if ((ctrl && shift && e.Key == VirtualKey.V) || (ctrl && !alt && !shift && e.Key == VirtualKey.V))
        {
            e.Handled = true;
            await PasteAsync();
            return;
        }

        // Ctrl+C copies if there is an active selection; otherwise sends SIGINT (\x03)
        if (ctrl && !alt && !shift && e.Key == VirtualKey.C && _selection is { IsEmpty: false })
        {
            CopySelection();
            _selection = null;
            TerminalCanvas.Invalidate();
            e.Handled = true;
            return;
        }

        string? mapped = TerminalKeyMapper.MapKey(e.Key, ctrl, alt, shift, _buffer.ApplicationCursorKeys);
        if (mapped is not null)
        {
            _selection = null;
            SendText(mapped);
            e.Handled = true;
        }
    }

    private void ImeInputProxy_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressTextChanged)
        {
            return;
        }

        string text = ImeInputProxy.Text;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        _suppressTextChanged = true;
        ImeInputProxy.Text = string.Empty;
        _suppressTextChanged = false;

        _selection = null;
        SendText(text);
    }

    private async void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        PaneActivated?.Invoke();
        FocusInput();
        DispatcherQueue.TryEnqueue(FocusInput);
        var props = e.GetCurrentPoint(TerminalCanvas).Properties;

        if (props.IsRightButtonPressed)
        {
            e.Handled = true;
            if (_selection is { IsEmpty: false })
            {
                CopySelection();
                _selection = null;
                TerminalCanvas.Invalidate();
            }
            else
            {
                await PasteAsync();
            }
            return;
        }

        if (props.IsLeftButtonPressed)
        {
            e.Handled = true;
            var pt = e.GetCurrentPoint(TerminalCanvas).Position;
            (int cellRow, int cellCol) = _renderer.HitTestCell((float)pt.X, (float)pt.Y, _buffer.Rows, _buffer.Columns);

            // Ctrl + Click opens any HTTP/HTTPS URL under the cursor
            if (IsKeyDown(VirtualKey.Control))
            {
                string lineText = _buffer.GetLineText(cellRow, _scrollOffset);
                if (TryFindUrlAtColumn(lineText, cellCol, out string url)
                    && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
                {
                    await Launcher.LaunchUriAsync(uri);
                    return;
                }
            }

            // Detect double-click (select word) and triple-click (select full line)
            DateTime now = DateTime.UtcNow;
            bool isRapidClick = (now - _lastLeftClickTime).TotalMilliseconds <= 450
                                && _lastLeftClickCell.Row == cellRow
                                && Math.Abs(_lastLeftClickCell.Col - cellCol) <= 1;
            _clickCount = isRapidClick ? (_clickCount % 3) + 1 : 1;
            _lastLeftClickTime = now;
            _lastLeftClickCell = (cellRow, cellCol);

            if (_clickCount == 2)
            {
                (int wStart, int wEnd) = _buffer.GetWordBoundsAt(cellRow, cellCol, _scrollOffset);
                _selection = new TerminalSelection(cellRow, wStart, cellRow, wEnd);
                _isSelecting = false;
                TerminalCanvas.Invalidate();
                return;
            }

            if (_clickCount == 3)
            {
                _selection = new TerminalSelection(cellRow, 0, cellRow, _buffer.Columns);
                _isSelecting = false;
                TerminalCanvas.Invalidate();
                return;
            }

            (int selRow, int selCol) = _renderer.HitTestSelectionBoundary((float)pt.X, (float)pt.Y, _buffer.Rows, _buffer.Columns);
            _selection = new TerminalSelection(selRow, selCol, selRow, selCol);
            _isSelecting = true;
            RootGrid.CapturePointer(e.Pointer);
            TerminalCanvas.Invalidate();
        }
    }

    private static bool TryFindUrlAtColumn(string lineText, int col, out string url)
    {
        foreach (Match match in UrlRegex.Matches(lineText))
        {
            if (col >= match.Index && col <= match.Index + match.Length)
            {
                url = match.Value.TrimEnd('.', ',', ';', ')');
                return true;
            }
        }

        url = string.Empty;
        return false;
    }

    private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isSelecting || _selection is null)
        {
            return;
        }

        var pt = e.GetCurrentPoint(TerminalCanvas).Position;
        (int row, int col) = _renderer.HitTestSelectionBoundary((float)pt.X, (float)pt.Y, _buffer.Rows, _buffer.Columns);
        _selection = _selection.Value with { EndRow = row, EndCol = col };
        TerminalCanvas.Invalidate();
    }

    private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_isSelecting)
        {
            _isSelecting = false;
            RootGrid.ReleasePointerCapture(e.Pointer);
        }
    }

    private void RootGrid_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isSelecting = false;
    }

    private void RootGrid_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        int delta = e.GetCurrentPoint(TerminalCanvas).Properties.MouseWheelDelta;
        int lines = delta > 0 ? 3 : -3;
        _scrollOffset = Math.Clamp(_scrollOffset + lines, 0, _buffer.ScrollbackCount);
        TerminalCanvas.Invalidate();
    }

    private static bool IsKeyDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _blinkTimer.Stop();
        _toastTimer.Stop();
        _buffer.BufferChanged -= OnBufferChanged;
        _session?.Dispose();
        _renderer.Dispose();
        try
        {
            TerminalCanvas.RemoveFromVisualTree();
        }
        catch
        {
        }
    }
}
