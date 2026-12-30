# UniShell 1.2

**PowerShell Unicode & Khmer Terminal — C# + WinUI 3 + ConPTY + DirectWrite/Win2D**  
*កម្មវិធី PowerShell Terminal ជំនាន់ថ្មី ដែលគាំទ្រយូនីកូដ UTF-8 និងអក្សរខ្មែរពេញលេញ*

---

## Features

- **Native Khmer Unicode & OpenType Shaping:**
  - Powered by **Win2D / DirectWrite** run-based text shaping so Khmer Coeng subscripts (`ខ្មែរ`, `ស្ត្រី`, `ប្រាជ្ញា`), reordered split vowels, diacritics, and Khmer numerals (`០១២៣៤៥៦៧៨៩`) render cleanly without clipping.
  - Bundled custom **`UniShellMono-Khmer.ttf`** font (merging `JetBrainsMono Nerd Font Mono` + `AgentosUI` Khmer OpenType `GSUB`/`GPOS` tables) + bundled JetBrainsMono Nerd Fonts.
  - Streaming UTF-8 decoder across Windows **ConPTY** pipes (zero corruption on split 3-byte Khmer or 4-byte emoji sequences).
- **Built-in `unino` Editor (Khmer-Unicode `nano`-style TUI):**
  - Pure C# UTF-8 terminal editor (`unino.exe`) with Khmer orthographic cluster navigation, smart vowel Backspace, `Ctrl+O`/`Ctrl+S` Save, `Ctrl+X` Exit, `Ctrl+W` Khmer/English search, `Ctrl+K`/`Ctrl+U` Cut/Paste, `Alt+U`/`Alt+E` Undo/Redo, and automatic Terminal Color Theme syncing.
  - Launch anytime with **`Ctrl + Shift + N`** or by typing `unino myfile.txt`.
- **Multi-Terminal Grid (Rows × Cols) in One Tab:**
  - Split any tab into up to **4 × 4** independent PowerShell panes with presets (`1×1`, `1×2`, `2×1`, `2×2`, `2×3`, `3×3`) or custom rows/columns.
- **WinUI 3 Fluent Design & Bilingual UI (Khmer Default / English):**
  - **App Themes:** System Default, Dark, and Light with live Mica backdrop and synced title bar caption buttons.
  - **14 Built-in Terminal Color Themes:** UniShell Dark, Angkor Night (Khmer Gold), Catppuccin Mocha/Latte, Gruvbox Dark, Tokyo Night, Rosé Pine, Dracula, Nord, One Dark, Night Owl, Solarized Dark/Light, and UniShell Light.
  - **Oh My Posh Integration:** Browse, search, and apply 125+ local Oh My Posh themes directly to `Microsoft.PowerShell_profile.ps1` with instant prompt reload.
  - **Windows 11 File Explorer Integration:** Classic right-click menu + Windows 11 App Extension (`IExplorerCommand` + Sparse Package MSIX) with `--cwd` folder launch support.

---

## Project Structure

```text
UniShell/
├── src/
│   ├── UniShell.Core/            # ConPTY host, streaming UTF-8 decoder, VT100 parser, Khmer Unicode buffer, Oh My Posh manager
│   ├── UniShell.Rendering/       # Win2D / DirectWrite renderer, font fallback & Khmer glyph checker, 14 color palettes
│   ├── UniShell.Unino/           # unino.exe — Khmer-Unicode nano-style terminal text editor
│   ├── UniShell.ShellExtension/  # Native C++ COM IExplorerCommand DLL & Windows 11 Sparse Package AppxManifest.xml
│   └── UniShell.App/             # WinUI 3 Desktop App (Tabs, Multi-Pane Grid, Settings, Shortcuts, Khmer/EN UI)
├── tests/
│   └── UniShell.Tests/           # xUnit unit & live ConPTY integration tests (PowerShell 7, Windows PowerShell, unino)
├── installer/                    # Inno Setup 7 script (x64 & ARM64), prerequisite & shell extension scripts
├── tools/                        # Font builder (fontTools), icon generator (Pillow), installer build script
└── UniShell.sln
```

---

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Shift + Enter` | Insert new line without executing command |
| `F11` / `Alt + Enter` | Toggle Fullscreen terminal |
| `Ctrl + Shift + P` | Open Command Palette (actions & themes) |
| `Ctrl + Shift + F` | Search Khmer/English in scrollback |
| `Ctrl + Shift + L` | Clear screen & scrollback buffer |
| `Ctrl + Shift + B` | Duplicate active tab (same folder) |
| `Alt + Arrows` | Move focus across Multi-Terminal Grid panes |
| `Ctrl + Shift + Z` | Zoom / unzoom active pane |
| `Drag / 2×Click / 3×Click` + `Right-Click` | Select text / word / line & Right-click to copy |
| `Ctrl + Click` | Open file links (PDF, PNG, code, folders) with default Windows app or URLs in browser |
| `Ctrl + Shift + T` | New terminal tab |
| `Ctrl + Shift + W` | Close active tab |
| `Ctrl + Tab` / `Ctrl + Shift + Tab` | Next / Previous tab |
| `Ctrl + Shift + G` | Open Multi-Terminal Grid picker |
| `Ctrl + Shift + D` / `E` | Quick split `1×2` / `2×1` |
| `Ctrl + Shift + 1` / `2` | Switch grid to `1×1` / `2×2` |
| `Ctrl + Shift + C` / `V` | Copy / Paste (UTF-8 & Khmer) |
| `Ctrl + +` / `-` / `0` | Zoom font in / out / reset |
| `Ctrl + Shift + N` | Launch `unino` Khmer editor |
| `Ctrl + Shift + H` | Show / hide bottom shortcut hints bar |
| `Ctrl + ,` | Open Settings |
| `Ctrl + Shift + ?` | Open Keyboard Shortcuts dialog |

---

## Build & Run

### Prerequisites
- Windows 10 (19041+) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- PowerShell 7 (`pwsh`) & Oh My Posh (optional; auto-detected)

### Build & Run Locally
```powershell
dotnet build UniShell.sln -p:Platform=x64
dotnet run --project src\UniShell.App\UniShell.App.csproj -p:Platform=x64
```

### Run Tests
```powershell
dotnet test tests\UniShell.Tests\UniShell.Tests.csproj -p:Platform=x64
```

### Build x64 & ARM64 Installers + Portable ZIPs
Requires Inno Setup (`ISCC.exe`), Windows SDK (`makeappx.exe`, `signtool.exe`), and `clang++` or MSVC (for the native shell extension DLL):
```powershell
# Build both x64 and ARM64 installers (default)
.\build.ps1
.\build.ps1 -Arch both

# Build x64 only
.\build.ps1 -Arch x64

# Build ARM64 only
.\build.ps1 -Arch arm64
```
Outputs are created in `dist/`:
- `UniShell-Setup-1.2.0-win-x64.exe` & `UniShell-Setup-1.2.0-win-arm64.exe`
- `UniShell-Portable-1.2.0-win-x64.zip` & `UniShell-Portable-1.2.0-win-arm64.zip`

---

## License & Copyright

**Copyright © by agentech — Developed by agentos**
