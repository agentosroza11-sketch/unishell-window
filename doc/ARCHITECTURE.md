# UniShell — Architecture & Plan

See the approved implementation plan for UniShell: a native C# + WinUI 3 PowerShell terminal with ConPTY backend and DirectWrite/Win2D complex script shaping for full Unicode and Khmer Unicode support.

## Projects
- `src/UniShell.Core`: ConPTY interop, streaming UTF-8 decoder, VT100/ANSI state machine, grapheme-cluster-aware terminal screen buffer, and PowerShell profile configuration.
- `src/UniShell.Rendering`: Win2D + DirectWrite run-based renderer with font fallback chain (monospace code font + Khmer font + Emoji) and configurable line-height padding.
- `src/UniShell.App`: WinUI 3 desktop application with Mica backdrop, `TabView`, terminal host view, Khmer/IME input bridge, and Settings UI.
- `tests/UniShell.Tests`: xUnit test suite covering split-chunk UTF-8 Khmer decoding, grapheme cluster segmentation, VT escape parsing, and terminal buffer behavior.
