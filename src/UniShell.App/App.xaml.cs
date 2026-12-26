using Microsoft.UI.Xaml;

namespace UniShell.App;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            string logPath = Path.Combine(Path.GetTempPath(), "unishell-error.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:O}] {e.Message}\r\n{e.Exception}\r\n\r\n");
        }
        catch
        {
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string? initialDir = ParseInitialWorkingDirectory(Environment.GetCommandLineArgs());
        _window = new MainWindow(initialDir);
        _window.Activate();
    }

    private static string? ParseInitialWorkingDirectory(string[] args)
    {
        for (int i = 1; i < args.Length; i++)
        {
            if ((string.Equals(args[i], "--cwd", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(args[i], "-d", StringComparison.OrdinalIgnoreCase))
                && i + 1 < args.Length)
            {
                string candidate = args[i + 1].Trim().Trim('"');
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }
            else if (!args[i].StartsWith('-') && Directory.Exists(args[i].Trim().Trim('"')))
            {
                return args[i].Trim().Trim('"');
            }
        }

        return null;
    }
}
