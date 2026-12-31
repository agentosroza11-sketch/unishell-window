namespace UniShell.Core.Profiles;

public sealed record CliToolInfo(
    string Id,
    string Name,
    string Category,
    string LaunchCommand,
    string[] ExecutableCandidates,
    string DescriptionKm,
    string DescriptionEn,
    string? InstallCommand,
    bool IsInstalled,
    string? ResolvedPath);

/// <summary>
/// Auto-detects Khmer-ready AI &amp; TUI CLI tools (unino, opencode, agy, claude, superfile, vim,
/// nvim, gemini, yazi, lazygit, fzf, rg, bat, btop) on PATH or bundled beside UniShell.
/// </summary>
public static class CliToolRegistry
{
    private static readonly (
        string Id,
        string Name,
        string Category,
        string LaunchCommand,
        string[] Candidates,
        string DescKm,
        string DescEn,
        string? InstallCmd)[] Catalog =
    [
        ("unino", "UniNo", "Editor", "unino", ["unino.exe"],
            "កម្មវិធីកែអត្ថបទភាសាខ្មែរបែប nano (ភ្ជាប់មកជាមួយ UniShell)",
            "Built-in Khmer Unicode nano-style editor", null),
        ("opencode", "OpenCode", "AI CLI", "opencode", ["opencode.exe", "opencode.cmd", "opencode"],
            "AI Coding CLI ក្នុង Terminal (គាំទ្រខ្មែរ + បិទភ្ជាប់រូបភាព)",
            "Open-source AI coding agent TUI (Khmer + image paste ready)", "npm install -g opencode-ai"),
        ("agy", "Antigravity (agy)", "AI CLI", "agy", ["agy.exe", "agy.cmd", "agy"],
            "Antigravity AI Agent CLI ក្នុង Terminal",
            "Antigravity AI Agent CLI", null),
        ("claude", "Claude Code", "AI CLI", "claude", ["claude.exe", "claude.cmd", "claude"],
            "Anthropic Claude Code CLI (គាំទ្រ Shift+Enter និងខ្មែរ)",
            "Anthropic Claude Code CLI (Shift+Enter & Khmer ready)", "npm install -g @anthropic-ai/claude-code"),
        ("gemini", "Gemini CLI", "AI CLI", "gemini", ["gemini.exe", "gemini.cmd", "gemini"],
            "Google Gemini CLI សម្រាប់សរសេរកូដ និងភាសាខ្មែរ",
            "Google Gemini AI coding CLI", "npm install -g @google/gemini-cli"),
        ("superfile", "Superfile (spf)", "File Manager", "spf", ["spf.exe", "superfile.exe"],
            "កម្មវិធីគ្រប់គ្រងឯកសារ TUI ទំនើប (គាំទ្រ Mouse & ខ្មែរ)",
            "Modern terminal file manager TUI (mouse & Khmer UTF-8)", "winget install --id Yorukot.superfile --source winget"),
        ("vim", "Vim", "Editor", "vim -c \"set encoding=utf-8 fileencodings=utf-8\"", ["vim.exe"],
            "កម្មវិធីកែអត្ថបទ Vim (បើក UTF-8 ដោយស្វ័យប្រវត្តិ)",
            "Vim editor launched with UTF-8 Khmer encoding", "winget install --id vim.vim --source winget"),
        ("nvim", "Neovim", "Editor", "nvim", ["nvim.exe"],
            "Neovim ទំនើប គាំទ្រ TrueColor, Mouse និងភាសាខ្មែរ",
            "Modern Vim with native UTF-8, TrueColor & Kitty keys", "winget install --id Neovim.Neovim --source winget"),
        ("yazi", "Yazi", "File Manager", "yazi", ["yazi.exe"],
            "កម្មវិធីគ្រប់គ្រងឯកសារ Rust ល្បឿនលឿន",
            "Blazing-fast Rust terminal file manager", "winget install --id sxyazi.yazi --source winget"),
        ("lazygit", "Lazygit", "Git TUI", "lazygit", ["lazygit.exe"],
            "កម្មវិធីគ្រប់គ្រង Git TUI (Diff & Commit ភាសាខ្មែរ)",
            "Simple terminal UI for Git commands & Khmer commits", "winget install --id JesseDuffield.lazygit --source winget"),
        ("fzf", "fzf", "Search", "fzf", ["fzf.exe"],
            "ស្វែងរកឯកសារ និងប្រវត្តិពាក្យបញ្ជាលឿន (UTF-8)",
            "Command-line fuzzy finder (UTF-8 / Khmer)", "winget install --id junegunn.fzf --source winget"),
        ("rg", "ripgrep (rg)", "Search", "rg --help", ["rg.exe"],
            "ស្វែងរកអត្ថបទកូដលឿនបំផុត គាំទ្រយូនីកូដខ្មែរ",
            "Ultra-fast UTF-8 & Khmer recursive text search", "winget install --id BurntSushi.ripgrep.MSVC --source winget"),
        ("bat", "bat", "Viewer", "bat --help", ["bat.exe"],
            "មើលកូដមានពណ៌ Syntax និងគាំទ្រ UTF-8 ខ្មែរ",
            "Cat clone with syntax highlighting & UTF-8", "winget install --id sharkdp.bat --source winget"),
        ("btop", "btop", "Monitor", "btop", ["btop.exe", "btop4win.exe"],
            "តាមដាន CPU / RAM / Network ក្នុង Terminal",
            "TrueColor resource & system monitor TUI", "winget install --id aristocratos.btop4win --source winget")
    ];

    public static IReadOnlyList<CliToolInfo> DiscoverAll(string? extraDir = null)
    {
        var searchDirs = new List<string>();
        if (!string.IsNullOrWhiteSpace(extraDir) && Directory.Exists(extraDir))
        {
            searchDirs.Add(extraDir);
        }

        string baseDir = AppContext.BaseDirectory;
        if (Directory.Exists(baseDir))
        {
            searchDirs.Add(baseDir);
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string raw in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = raw.Trim().Trim('"');
                if (!string.IsNullOrEmpty(trimmed))
                {
                    searchDirs.Add(trimmed);
                }
            }
        }

        var results = new List<CliToolInfo>(Catalog.Length);
        foreach (var entry in Catalog)
        {
            string? resolved = FindFirst(searchDirs, entry.Candidates);
            results.Add(new CliToolInfo(
                entry.Id,
                entry.Name,
                entry.Category,
                entry.LaunchCommand,
                entry.Candidates,
                entry.DescKm,
                entry.DescEn,
                entry.InstallCmd,
                resolved is not null,
                resolved));
        }

        return results;
    }

    private static string? FindFirst(List<string> dirs, string[] candidates)
    {
        foreach (string dir in dirs)
        {
            foreach (string file in candidates)
            {
                try
                {
                    string full = Path.Combine(dir, file);
                    if (File.Exists(full))
                    {
                        return full;
                    }
                }
                catch
                {
                }
            }
        }

        return null;
    }
}
