using System.Text;
using UniShell.Core.ConPty;
using UniShell.Core.Profiles;
using Xunit;

namespace UniShell.Tests;

public sealed class ConPtyIntegrationTests
{
    [Fact]
    public void Start_DefaultShellProfile_ProducesOutputAndAcceptsKhmerCommand()
    {
        var profiles = ShellProfile.DiscoverDefaultProfiles();
        Assert.NotEmpty(profiles);

        var buffer = new UniShell.Core.Terminal.TerminalBuffer(100, 25);
        var parser = new UniShell.Core.Terminal.VtParser(buffer);
        var output = new StringBuilder();
        var gotOutput = new ManualResetEventSlim(false);
        var gotKhmer = new ManualResetEventSlim(false);

        using var session = ConPtySession.Start(profiles[0], cols: 100, rows: 25);
        parser.ResponseRequested += reply => session.SendInput(reply);
        session.OutputReceived += chunk =>
        {
            parser.Feed(chunk);
            lock (output)
            {
                output.Append(chunk);
                if (output.Length > 0)
                {
                    gotOutput.Set();
                }

                if (output.ToString().Contains("សួស្តី", StringComparison.Ordinal))
                {
                    gotKhmer.Set();
                }
            }
        };

        Assert.True(gotOutput.Wait(TimeSpan.FromSeconds(10)), $"No initial output from {profiles[0].Executable}. Output so far: '{output}'");

        session.SendInput("Write-Output 'សួស្តី'\r");
        bool receivedKhmer = gotKhmer.Wait(TimeSpan.FromSeconds(10));
        Assert.True(receivedKhmer, $"Did not receive Khmer output from {profiles[0].Executable}. Output: '{output}'");
    }

    [Fact]
    public void Start_WindowsPowerShell_AcceptsInputAndProducesOutput()
    {
        var profiles = ShellProfile.DiscoverDefaultProfiles();
        var winPs = profiles.FirstOrDefault(p => p.Id == "powershell");
        if (winPs is null)
        {
            return;
        }

        var buffer = new UniShell.Core.Terminal.TerminalBuffer(100, 25);
        var parser = new UniShell.Core.Terminal.VtParser(buffer);
        var output = new StringBuilder();
        var gotMarker = new ManualResetEventSlim(false);

        using var session = ConPtySession.Start(winPs, cols: 100, rows: 25);
        parser.ResponseRequested += reply => session.SendInput(reply);
        session.OutputReceived += chunk =>
        {
            parser.Feed(chunk);
            lock (output)
            {
                output.Append(chunk);
                if (output.ToString().Contains("UNISHELL_WINPS_OK", StringComparison.Ordinal))
                {
                    gotMarker.Set();
                }
            }
        };

        session.SendInput("Write-Output 'UNISHELL_WINPS_OK'\r");
        Assert.True(gotMarker.Wait(TimeSpan.FromSeconds(12)), $"Windows PowerShell did not echo input. Output: '{output}'");
    }
}
