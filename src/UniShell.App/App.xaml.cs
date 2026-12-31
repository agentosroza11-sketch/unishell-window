using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using UniShell.Rendering;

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
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "UniShell");
            Directory.CreateDirectory(appDataDir);
            string logPath = Path.Combine(appDataDir, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:O}] {e.Message}\r\n{e.Exception}\r\n\r\n");
        }
        catch
        {
        }
    }

    public static void ApplyTypographyResources(TerminalRenderOptions options)
    {
        string uiPrimary = string.IsNullOrWhiteSpace(options.UiFontFamily) ? "Segoe UI" : options.UiFontFamily.Trim();
        string khmer = string.IsNullOrWhiteSpace(options.KhmerFontFamily) ? "AgentosUI" : options.KhmerFontFamily.Trim();
        string composite = string.Equals(uiPrimary, khmer, StringComparison.OrdinalIgnoreCase)
            ? $"{uiPrimary}, Segoe UI"
            : $"{uiPrimary}, {khmer}, Segoe UI";

        double baseSize = Math.Clamp(options.FontSize, 8.0, 24.0);
        double mult = Math.Clamp(options.LineHeightMultiplier, 1.0, 2.2);

        var fontFamily = new FontFamily(composite);
        var monoFamily = new FontFamily($"Consolas, {khmer}");
        var res = Current.Resources;

        res["ContentControlThemeFontFamily"] = fontFamily;
        res["AppDefaultFontFamily"] = fontFamily;
        res["AppMonoFontFamily"] = monoFamily;
        res["ControlContentThemeFontSize"] = baseSize;
        res["AppBodyFontSize"] = baseSize;
        res["AppBodyLineHeight"] = Math.Round(baseSize * mult, 2);
        double capSize = Math.Max(9.0, baseSize - 1.0);
        res["AppCaptionFontSize"] = capSize;
        res["AppCaptionLineHeight"] = Math.Round(capSize * mult, 2);
        double secSize = baseSize + 2.0;
        res["AppSectionTitleFontSize"] = secSize;
        res["AppSectionTitleLineHeight"] = Math.Round(secSize * mult, 2);
        double dialogSize = baseSize + 4.0;
        res["AppDialogTitleFontSize"] = dialogSize;
        res["AppDialogTitleLineHeight"] = Math.Round(dialogSize * mult, 2);
        double pageSize = baseSize + 7.0;
        res["AppPageTitleFontSize"] = pageSize;
        res["AppPageTitleLineHeight"] = Math.Round(pageSize * mult, 2);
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
                string? candidate = NormalizeDirectoryArg(args[i + 1]);
                if (candidate is not null)
                {
                    return candidate;
                }
            }
            else if (!args[i].StartsWith('-'))
            {
                string? candidate = NormalizeDirectoryArg(args[i]);
                if (candidate is not null)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static string? NormalizeDirectoryArg(string raw)
    {
        string candidate = raw.Trim().Trim('"');
        if (candidate.Length == 2 && char.IsLetter(candidate[0]) && candidate[1] == ':')
        {
            candidate += "\\";
        }
        return Directory.Exists(candidate) ? candidate : null;
    }
}
