namespace UniShell.Core.Profiles;

public sealed class ShellProfile
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Executable { get; init; }
    public string Arguments { get; init; } = string.Empty;
    public bool EnforceUtf8 { get; init; } = true;

    public string BuildCommandLine()
    {
        if (string.IsNullOrWhiteSpace(Arguments))
        {
            return $"\"{Executable}\"";
        }

        return $"\"{Executable}\" {Arguments}";
    }

    public static IReadOnlyList<ShellProfile> DiscoverDefaultProfiles()
    {
        var profiles = new List<ShellProfile>();

        // UTF-8 + locale bootstrap for PowerShell & unino so Khmer Unicode works everywhere.
        string appDir = AppContext.BaseDirectory.TrimEnd('\\');
        string psUtf8Init =
            "-NoLogo -NoExit -Command \"" +
            "[Console]::InputEncoding = [System.Text.UTF8Encoding]::new($false); " +
            "[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false); " +
            "$OutputEncoding = [System.Text.UTF8Encoding]::new($false); " +
            "$env:LANG = 'en_US.UTF-8'; " +
            "$env:LC_ALL = 'en_US.UTF-8'; " +
            "$env:LC_CTYPE = 'en_US.UTF-8'; " +
            "$env:PYTHONUTF8 = '1'; " +
            "$env:PYTHONIOENCODING = 'utf-8'; " +
            "$env:LESSCHARSET = 'utf-8'; " +
            "$env:TERM = 'xterm-256color'; " +
            "$env:COLORTERM = 'truecolor'; " +
            "$env:TERM_PROGRAM = 'UniShell'; " +
            "$env:TERM_PROGRAM_VERSION = '1.4.0'; " +
            "if (-not $env:WT_SESSION) { $env:WT_SESSION = [guid]::NewGuid().ToString() }; " +
            $"$env:PATH = '{appDir};' + $env:PATH; " +
            "if (Get-Module PSReadLine) { Set-PSReadLineKeyHandler -Key 'Ctrl+j' -Function AddLine -ErrorAction SilentlyContinue }; " +
            "$__up = $function:prompt; function global:prompt { $r = if ($__up) { & $__up } else { 'PS ' + $executionContext.SessionState.Path.CurrentLocation + '> ' }; $p = $executionContext.SessionState.Path.CurrentLocation; if ($p.Provider.Name -eq 'FileSystem') { '' + [char]27 + ']9;9;' + $p.ProviderPath + [char]7 + $r } else { $r } }; " +
            "chcp 65001 > $null\"";

        string? pwshPath = FindExecutableOnPath("pwsh.exe");
        if (pwshPath is not null)
        {
            profiles.Add(new ShellProfile
            {
                Id = "pwsh",
                Name = "PowerShell 7 (UTF-8 / Khmer)",
                Executable = pwshPath,
                Arguments = psUtf8Init,
                EnforceUtf8 = true
            });
        }

        string? winPsPath = FindExecutableOnPath("powershell.exe");
        if (winPsPath is not null)
        {
            profiles.Add(new ShellProfile
            {
                Id = "powershell",
                Name = "Windows PowerShell (UTF-8 / Khmer)",
                Executable = winPsPath,
                Arguments = psUtf8Init,
                EnforceUtf8 = true
            });
        }

        string? cmdPath = FindExecutableOnPath("cmd.exe");
        if (cmdPath is not null)
        {
            profiles.Add(new ShellProfile
            {
                Id = "cmd",
                Name = "Command Prompt (UTF-8)",
                Executable = cmdPath,
                Arguments = "/K chcp 65001 > nul",
                EnforceUtf8 = true
            });
        }

        return profiles;
    }

    private static string? FindExecutableOnPath(string fileName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
        {
            return null;
        }

        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(dir.Trim(), fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // Ignore malformed PATH entries.
            }
        }

        return null;
    }
}
