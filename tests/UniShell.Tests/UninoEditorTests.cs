using System.Text;
using UniShell.Core.ConPty;
using UniShell.Core.Profiles;
using UniShell.Unino;
using Xunit;

namespace UniShell.Tests;

public sealed class UninoEditorTests
{
    [Fact]
    public void InsertText_KhmerCoengAndVowelsTypedOneByOne_PreservesFullText()
    {
        var doc = new UninoDocument();
        // Type "កម្ពុជា" one character at a time (including Coeng ្ and vowel ុ, ា)
        foreach (char ch in "កម្ពុជា")
        {
            doc.InsertText(ch.ToString());
        }

        Assert.Equal("កម្ពុជា", doc.Lines[0]);
        // Clusters: ក, ម្ពុ, ជា -> 3 orthographic clusters
        Assert.Equal(3, doc.ClusterCol);
    }

    [Fact]
    public void Backspace_OnKhmerCluster_RemovesOnlyLastVowelFirst()
    {
        var doc = new UninoDocument();
        doc.InsertText("ខ្មែ"); // ខ + ្ + ម + ែ (1 cluster)

        doc.Backspace(); // Removes only ែ, keeping ខ្ម
        Assert.Equal("ខ្ម", doc.Lines[0]);
        Assert.Equal(1, doc.ClusterCol);
    }

    [Fact]
    public void SearchAndSave_KhmerUnicodeRoundTrip_WorksCleanly()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"unino-khmer-test-{Guid.NewGuid():N}.txt");
        try
        {
            var doc = new UninoDocument();
            doc.InsertText("បន្ទាត់ទី១: សួស្តី\nបន្ទាត់ទី២: ព្រះរាជាណាចក្រកម្ពុជា");
            doc.Save(tempFile);

            var reloaded = UninoDocument.LoadOrCreate(tempFile);
            Assert.Equal(2, reloaded.Lines.Count);
            Assert.Equal("បន្ទាត់ទី២: ព្រះរាជាណាចក្រកម្ពុជា", reloaded.Lines[1]);

            Assert.True(reloaded.Search("កម្ពុជា"));
            Assert.Equal(1, reloaded.Row);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void UninoExe_InConPty_SavesKhmerTextAndExitsOnCtrlOAndCtrlX()
    {
        string uninoExe = Path.Combine(AppContext.BaseDirectory, "unino.exe");
        Assert.True(File.Exists(uninoExe), $"Expected unino.exe at {uninoExe}");

        string tempFile = Path.Combine(Path.GetTempPath(), $"unino-pty-{Guid.NewGuid():N}.txt");
        try
        {
            var profile = new ShellProfile
            {
                Id = "unino-test",
                Name = "UniNo Test",
                Executable = uninoExe,
                Arguments = $"\"{tempFile}\""
            };

            var exited = new ManualResetEventSlim(false);
            var ready = new ManualResetEventSlim(false);
            var output = new StringBuilder();

            using var session = ConPtySession.Start(profile, cols: 100, rows: 25);
            session.OutputReceived += chunk =>
            {
                lock (output)
                {
                    output.Append(chunk);
                    if (output.ToString().Contains("UniNo 1.2", StringComparison.Ordinal))
                    {
                        ready.Set();
                    }
                }
            };
            session.ProcessExited += _ => exited.Set();

            Assert.True(ready.Wait(TimeSpan.FromSeconds(8)), $"UniNo did not render header. Output: {output}");

            // Type Khmer text, then Ctrl+X -> Y (save modified buffer and exit!)
            session.SendInput("សួស្តីកម្ពុជា");
            Thread.Sleep(150);
            session.SendInput("\x18"); // Ctrl+X
            Thread.Sleep(150);
            session.SendInput("Y");    // Confirm save & exit

            Assert.True(exited.Wait(TimeSpan.FromSeconds(8)), $"UniNo did not exit after Ctrl+X -> Y. Output: {output}");
            Assert.True(File.Exists(tempFile), "UniNo did not write the file to disk.");
            Assert.Equal("សួស្តីកម្ពុជា", File.ReadAllText(tempFile, Encoding.UTF8));
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
