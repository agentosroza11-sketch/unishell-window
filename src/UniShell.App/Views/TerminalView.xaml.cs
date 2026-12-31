using System.Diagnostics;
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
    private readonly InputSystemCursor _ibeamCursor;
    private readonly InputSystemCursor _handCursor;

    private ConPtySession? _session;
    private int _scrollOffset;
    private bool _cursorBlinkOn = true;
    private bool _isSelecting;
    private int _mousePressedButton = -1;
    private (int Row, int Col) _lastMouseReportCell = (-1, -1);
    private TerminalSelection? _selection;
    private TerminalLinkHighlight? _hoveredLink;
    private (int Row, int Col) _lastHoverCell = (-1, -1);
    private Windows.Foundation.Point? _lastPointerPosition;
    private DateTime _lastLeftClickTime = DateTime.MinValue;
    private (int Row, int Col) _lastLeftClickCell = (-1, -1);
    private int _clickCount;
    private bool _suppressTextChanged;
    private bool _disposed;
    private List<(int ScrollOffset, int VisualRow)> _searchMatches = new();
    private int _searchMatchIndex = -1;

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
        _parser = new VtParser(_buffer)
        {
            ForegroundColorProvider = () => (_renderOptions.Theme.Foreground.R, _renderOptions.Theme.Foreground.G, _renderOptions.Theme.Foreground.B),
            BackgroundColorProvider = () => (_renderOptions.Theme.Background.R, _renderOptions.Theme.Background.G, _renderOptions.Theme.Background.B)
        };
        _parser.ResponseRequested += reply => _session?.SendInput(reply);
        _renderer = new TerminalRenderer(_renderOptions);

        _buffer.BufferChanged += OnBufferChanged;
        _buffer.TitleChanged += title =>
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_disposed)
                {
                    TitleChanged?.Invoke(title);
                }
            });

        RootGrid.Background = new SolidColorBrush(_renderOptions.Theme.Background);
        TerminalCanvas.ClearColor = _renderOptions.Theme.Background;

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

        _ibeamCursor = InputSystemCursor.Create(InputSystemCursorShape.IBeam);
        _handCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
        ProtectedCursor = _ibeamCursor;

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
        if (TerminalCanvas.ReadyToDraw)
        {
            _renderer.EnsureMetrics(TerminalCanvas);
        }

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
        ShowToast(AppStrings.T("✓ បានចម្លង", "✓ Copied"));
        return true;
    }

    private void ShowToast(string message)
    {
        CopiedToastText.Text = message;
        CopiedToast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    public async Task PasteAsync()
    {
        try
        {
            DataPackageView content = Clipboard.GetContent();

            // 1. Snipping Tool screenshots (Bitmap -> PNG) or copied video/image files (StorageItems)
            ClipboardMediaResult? media = await ClipboardMediaService.TryExtractMediaAsync(content);
            if (media is not null)
            {
                SendText(media.FormattedTerminalText);
                string toast = media.Kind switch
                {
                    ClipboardMediaKind.Image => AppStrings.T($"✓ បានបិទភ្ជាប់រូបភាព៖ {media.DisplayLabel}", $"✓ Pasted image: {media.DisplayLabel}"),
                    ClipboardMediaKind.Video => AppStrings.T($"✓ បានបិទភ្ជាប់វីដេអូ៖ {media.DisplayLabel}", $"✓ Pasted video: {media.DisplayLabel}"),
                    _ => AppStrings.T($"✓ បានបិទភ្ជាប់ឯកសារ៖ {media.DisplayLabel}", $"✓ Pasted file: {media.DisplayLabel}")
                };
                ShowToast(toast);
                return;
            }

            // 2. Standard UTF-8 / Khmer text paste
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

    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = AppStrings.T("ទម្លាក់ដើម្បីបិទភ្ជាប់ទីតាំងឯកសារ", "Drop to paste file path");
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        try
        {
            ClipboardMediaResult? media = await ClipboardMediaService.TryExtractMediaAsync(e.DataView);
            if (media is not null)
            {
                SendText(media.FormattedTerminalText);
                ShowToast(AppStrings.T($"✓ បានបិទភ្ជាប់៖ {media.DisplayLabel}", $"✓ Dropped: {media.DisplayLabel}"));
                FocusInput();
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
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (!_disposed)
                    {
                        ProcessExited?.Invoke(exitCode);
                    }
                });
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
            _renderer.Render(args.DrawingSession, sender, snapshot, _selection, _cursorBlinkOn, _hoveredLink);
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

    private void TerminalView_PreviewKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Control)
        {
            ClearHoveredLink();
        }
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
        if (e.Key == VirtualKey.Control && _lastPointerPosition is { } pt)
        {
            _lastHoverCell = (-1, -1);
            UpdateLinkHoverAt(pt);
        }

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

        string? mapped = TerminalKeyMapper.MapKey(e.Key, ctrl, alt, shift, _buffer.ApplicationCursorKeys, _buffer.KittyKeyboardFlags);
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

        // Forward SGR mouse clicks to TUIs (opencode, superfile, vim, lazygit, yazi) unless Shift is held for selection.
        if (_buffer.IsMouseReportingEnabled && !IsKeyDown(VirtualKey.Shift))
        {
            var mpt = e.GetCurrentPoint(TerminalCanvas).Position;
            (int mRow, int mCol) = _renderer.HitTestCell((float)mpt.X, (float)mpt.Y, _buffer.Rows, _buffer.Columns);
            int btn = props.IsLeftButtonPressed ? 0 : props.IsMiddleButtonPressed ? 1 : props.IsRightButtonPressed ? 2 : -1;
            if (btn >= 0)
            {
                _mousePressedButton = btn;
                _lastMouseReportCell = (mRow, mCol);
                RootGrid.CapturePointer(e.Pointer);
                e.Handled = true;
                SendMouseEvent(btn, mCol, mRow, pressed: true);
                return;
            }
        }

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

            // Ctrl + Click opens OSC 8 links, web URLs, and local files/folders (PDF, PNG, code, etc.)
            // with the default Windows application.
            if (IsKeyDown(VirtualKey.Control)
                && TryResolveLinkAtCell(cellRow, cellCol, allowUncProbe: true, out TerminalLinkTarget? link)
                && link is not null)
            {
                await OpenTerminalLinkAsync(link);
                return;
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

    private bool TryResolveLinkAtCell(int cellRow, int cellCol, bool allowUncProbe, out TerminalLinkTarget? target)
    {
        target = null;

        // 1. Prefer explicit OSC 8 hyperlink metadata stored on the clicked cell
        var osc8 = _buffer.GetHyperlinkAt(cellRow, cellCol, _scrollOffset);
        if (osc8 is { } h
            && TerminalLinkDetector.TryResolveOsc8Link(
                h.Uri,
                h.StartCol,
                h.EndCol,
                _buffer.WorkingDirectory,
                out target,
                fallbackWorkingDirectory: _workingDirectory,
                allowUncProbe: allowUncProbe))
        {
            return true;
        }

        // 2. Fall back to URL, file:// URI, quoted/unquoted local path, or blue/styled span detection
        TerminalLogicalLine? logicalLine = _buffer.GetLogicalLineAt(cellRow, cellCol, _scrollOffset);
        if (logicalLine is null)
        {
            return false;
        }

        TerminalStyledSpan? styledSpan = _buffer.GetStyledSpanAt(cellRow, cellCol, _scrollOffset);
        return TerminalLinkDetector.TryDetectLink(
            logicalLine,
            styledSpan,
            cellCol,
            _buffer.WorkingDirectory,
            out target,
            fallbackWorkingDirectory: _workingDirectory,
            allowUncProbe: allowUncProbe);
    }

    private async Task OpenTerminalLinkAsync(TerminalLinkTarget link)
    {
        if (link.Kind == TerminalLinkKind.WebUrl)
        {
            try
            {
                Process.Start(new ProcessStartInfo(link.ResolvedTarget) { UseShellExecute = true });
            }
            catch
            {
                if (Uri.TryCreate(link.ResolvedTarget, UriKind.Absolute, out Uri? uri))
                {
                    await Launcher.LaunchUriAsync(uri);
                }
            }

            ShowToast(AppStrings.T($"↗ បើកតំណ៖ {link.DisplayLabel}", $"↗ Opened link: {link.DisplayLabel}"));
            return;
        }

        if (!link.Exists)
        {
            ShowToast(AppStrings.T($"⚠ រកមិនឃើញឯកសារ៖ {link.DisplayLabel}", $"⚠ File not found: {link.DisplayLabel}"));
            return;
        }

        try
        {
            string? workingDir = link.Kind == TerminalLinkKind.LocalDirectory
                ? link.ResolvedTarget
                : Path.GetDirectoryName(link.ResolvedTarget);

            Process.Start(new ProcessStartInfo(link.ResolvedTarget)
            {
                UseShellExecute = true,
                WorkingDirectory = workingDir ?? string.Empty
            });
            ShowToast(AppStrings.T($"↗ បានបើក៖ {link.DisplayLabel}", $"↗ Opened: {link.DisplayLabel}"));
        }
        catch (Exception ex)
        {
            ShowToast(AppStrings.T($"⚠ មិនអាចបើកឯកសារបានទេ៖ {ex.Message}", $"⚠ Cannot open file: {ex.Message}"));
        }
    }

    private void ClearHoveredLink()
    {
        _lastHoverCell = (-1, -1);
        if (!ReferenceEquals(ProtectedCursor, _ibeamCursor))
        {
            ProtectedCursor = _ibeamCursor;
        }

        if (_hoveredLink is not null)
        {
            _hoveredLink = null;
            TerminalCanvas.Invalidate();
        }
    }

    private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var pt = e.GetCurrentPoint(TerminalCanvas).Position;
        _lastPointerPosition = pt;

        // Forward drag / hover motion to TUIs that requested 1002 (button-event) or 1003 (any-event) tracking.
        if (_buffer.IsMouseReportingEnabled && !IsKeyDown(VirtualKey.Shift)
            && (_buffer.MouseTrackingMode == 1003 || (_buffer.MouseTrackingMode == 1002 && _mousePressedButton >= 0)))
        {
            (int mRow, int mCol) = _renderer.HitTestCell((float)pt.X, (float)pt.Y, _buffer.Rows, _buffer.Columns);
            if (_lastMouseReportCell != (mRow, mCol))
            {
                _lastMouseReportCell = (mRow, mCol);
                int motionCode = _mousePressedButton >= 0 ? 32 + _mousePressedButton : 35;
                SendMouseEvent(motionCode, mCol, mRow, pressed: true);
            }
            return;
        }

        if (_isSelecting && _selection is not null)
        {
            (int row, int col) = _renderer.HitTestSelectionBoundary((float)pt.X, (float)pt.Y, _buffer.Rows, _buffer.Columns);
            _selection = _selection.Value with { EndRow = row, EndCol = col };
            TerminalCanvas.Invalidate();
            return;
        }

        if (!IsKeyDown(VirtualKey.Control))
        {
            ClearHoveredLink();
            return;
        }

        UpdateLinkHoverAt(pt);
    }

    private void UpdateLinkHoverAt(Windows.Foundation.Point pt)
    {
        (int cellRow, int cellCol) = _renderer.HitTestCell((float)pt.X, (float)pt.Y, _buffer.Rows, _buffer.Columns);
        if (_lastHoverCell == (cellRow, cellCol))
        {
            return;
        }

        _lastHoverCell = (cellRow, cellCol);
        if (TryResolveLinkAtCell(cellRow, cellCol, allowUncProbe: false, out TerminalLinkTarget? link)
            && link is { Exists: true })
        {
            if (!ReferenceEquals(ProtectedCursor, _handCursor))
            {
                ProtectedCursor = _handCursor;
            }

            var nextHighlight = new TerminalLinkHighlight(cellRow, link.StartCol, link.EndCol);
            if (_hoveredLink != nextHighlight)
            {
                _hoveredLink = nextHighlight;
                TerminalCanvas.Invalidate();
            }
        }
        else
        {
            if (!ReferenceEquals(ProtectedCursor, _ibeamCursor))
            {
                ProtectedCursor = _ibeamCursor;
            }

            if (_hoveredLink is not null)
            {
                _hoveredLink = null;
                TerminalCanvas.Invalidate();
            }
        }
    }

    private void RootGrid_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _lastPointerPosition = null;
        ClearHoveredLink();
    }

    private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_mousePressedButton >= 0)
        {
            int releasedButton = _mousePressedButton;
            _mousePressedButton = -1;
            _lastMouseReportCell = (-1, -1);
            RootGrid.ReleasePointerCapture(e.Pointer);
            if (_buffer.IsMouseReportingEnabled)
            {
                var mpt = e.GetCurrentPoint(TerminalCanvas).Position;
                (int mRow, int mCol) = _renderer.HitTestCell((float)mpt.X, (float)mpt.Y, _buffer.Rows, _buffer.Columns);
                SendMouseEvent(releasedButton, mCol, mRow, pressed: false);
                e.Handled = true;
            }
            return;
        }

        if (_isSelecting)
        {
            _isSelecting = false;
            RootGrid.ReleasePointerCapture(e.Pointer);
        }
    }

    private void RootGrid_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isSelecting = false;
        _mousePressedButton = -1;
        _lastMouseReportCell = (-1, -1);
    }

    private void RootGrid_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        int delta = e.GetCurrentPoint(TerminalCanvas).Properties.MouseWheelDelta;
        if (_buffer.IsMouseReportingEnabled && !IsKeyDown(VirtualKey.Shift))
        {
            var mpt = e.GetCurrentPoint(TerminalCanvas).Position;
            (int mRow, int mCol) = _renderer.HitTestCell((float)mpt.X, (float)mpt.Y, _buffer.Rows, _buffer.Columns);
            int wheelBtn = delta > 0 ? 64 : 65; // SGR wheel up / down
            SendMouseEvent(wheelBtn, mCol, mRow, pressed: true);
            e.Handled = true;
            return;
        }

        int lines = delta > 0 ? 3 : -3;
        _scrollOffset = Math.Clamp(_scrollOffset + lines, 0, _buffer.ScrollbackCount);
        ClearHoveredLink();
        TerminalCanvas.Invalidate();
    }

    private void SendMouseEvent(int buttonCode, int col0, int row0, bool pressed)
    {
        int col = Math.Clamp(col0 + 1, 1, Math.Max(1, _buffer.Columns));
        int row = Math.Clamp(row0 + 1, 1, Math.Max(1, _buffer.Rows));
        if (_buffer.SgrMouseMode)
        {
            char suffix = pressed ? 'M' : 'm';
            _session?.SendInput($"\x1b[<{buttonCode};{col};{row}{suffix}");
        }
        else if (col <= 223 && row <= 223)
        {
            // Legacy X10 encoding has no release button code; 3 announces a button release.
            int x10Code = pressed ? buttonCode : 3;
            _session?.SendInput($"\x1b[M{(char)(32 + x10Code)}{(char)(32 + col)}{(char)(32 + row)}");
        }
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
        _ibeamCursor.Dispose();
        _handCursor.Dispose();
        try
        {
            TerminalCanvas.RemoveFromVisualTree();
        }
        catch
        {
        }
    }
}
