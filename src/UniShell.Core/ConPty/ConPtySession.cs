using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using UniShell.Core.Profiles;

namespace UniShell.Core.ConPty;

/// <summary>
/// Hosts a shell process (PowerShell 7, Windows PowerShell, etc.) inside a Windows ConPTY
/// with end-to-end UTF-8 streaming I/O suitable for Unicode and Khmer script.
/// </summary>
public sealed class ConPtySession : IDisposable
{
    private readonly PseudoConsole _pseudoConsole;
    private readonly SafeFileHandle _inputWriteHandle;
    private readonly SafeFileHandle _outputReadHandle;
    private readonly FileStream _inputStream;
    private readonly FileStream _outputStream;
    private readonly IntPtr _processHandle;
    private readonly IntPtr _threadHandle;
    private readonly CancellationTokenSource _cts = new();
    private readonly StreamingUtf8Decoder _utf8Decoder = new();
    private readonly object _writeLock = new();
    private bool _disposed;

    public int ProcessId { get; }
    public ShellProfile Profile { get; }
    public bool IsRunning => !_disposed && GetIsAlive();

    public event Action<string>? OutputReceived;
    public event Action<int>? ProcessExited;

    private ConPtySession(
        ShellProfile profile,
        PseudoConsole pseudoConsole,
        SafeFileHandle inputWriteHandle,
        SafeFileHandle outputReadHandle,
        IntPtr processHandle,
        IntPtr threadHandle,
        int processId)
    {
        Profile = profile;
        _pseudoConsole = pseudoConsole;
        _inputWriteHandle = inputWriteHandle;
        _outputReadHandle = outputReadHandle;
        _processHandle = processHandle;
        _threadHandle = threadHandle;
        ProcessId = processId;

        _inputStream = new FileStream(_inputWriteHandle, FileAccess.Write, 4096, isAsync: false);
        _outputStream = new FileStream(_outputReadHandle, FileAccess.Read, 4096, isAsync: false);

        var readThread = new Thread(ReadOutputLoop)
        {
            IsBackground = true,
            Name = $"ConPty-Read-{processId}"
        };
        readThread.Start();

        var waitThread = new Thread(WaitForExitLoop)
        {
            IsBackground = true,
            Name = $"ConPty-Wait-{processId}"
        };
        waitThread.Start();
    }

    public static ConPtySession Start(ShellProfile profile, short cols = 120, short rows = 30, string? workingDirectory = null)
    {
        var sa = new NativeMethods.SECURITY_ATTRIBUTES
        {
            nLength = Marshal.SizeOf<NativeMethods.SECURITY_ATTRIBUTES>(),
            bInheritHandle = false
        };

        if (!NativeMethods.CreatePipe(out SafeFileHandle inputReadSide, out SafeFileHandle inputWriteSide, ref sa, 0))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to create ConPTY input pipe.");
        }

        if (!NativeMethods.CreatePipe(out SafeFileHandle outputReadSide, out SafeFileHandle outputWriteSide, ref sa, 0))
        {
            inputReadSide.Dispose();
            inputWriteSide.Dispose();
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to create ConPTY output pipe.");
        }

        PseudoConsole? pseudoConsole = null;
        IntPtr attributeList = IntPtr.Zero;

        try
        {
            pseudoConsole = PseudoConsole.Create(cols, rows, inputReadSide, outputWriteSide);

            // ConPTY duplicates the handles it needs; close our copies of the child ends.
            inputReadSide.Dispose();
            outputWriteSide.Dispose();

            IntPtr attrListSize = IntPtr.Zero;
            NativeMethods.InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref attrListSize);
            attributeList = Marshal.AllocHGlobal(attrListSize);

            if (!NativeMethods.InitializeProcThreadAttributeList(attributeList, 1, 0, ref attrListSize))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "InitializeProcThreadAttributeList failed.");
            }

            if (!NativeMethods.UpdateProcThreadAttribute(
                    attributeList,
                    0,
                    (IntPtr)NativeMethods.PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE,
                    pseudoConsole.Handle,
                    (IntPtr)IntPtr.Size,
                    IntPtr.Zero,
                    IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "UpdateProcThreadAttribute failed.");
            }

            var startupInfo = new NativeMethods.STARTUPINFOEX
            {
                StartupInfo = new NativeMethods.STARTUPINFO
                {
                    cb = Marshal.SizeOf<NativeMethods.STARTUPINFOEX>(),
                    // Force child process to bind stdin/stdout/stderr to the ConPTY rather than
                    // inheriting any redirected handles from a parent process.
                    dwFlags = NativeMethods.STARTF_USESTDHANDLES,
                    hStdInput = IntPtr.Zero,
                    hStdOutput = IntPtr.Zero,
                    hStdError = IntPtr.Zero
                },
                lpAttributeList = attributeList
            };

            string commandLine = profile.BuildCommandLine();
            string startDir = !string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory)
                ? workingDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (!NativeMethods.CreateProcessW(
                    null,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    false,
                    NativeMethods.EXTENDED_STARTUPINFO_PRESENT,
                    IntPtr.Zero,
                    startDir,
                    ref startupInfo,
                    out NativeMethods.PROCESS_INFORMATION procInfo))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to launch shell: {commandLine}");
            }

            return new ConPtySession(
                profile,
                pseudoConsole,
                inputWriteSide,
                outputReadSide,
                procInfo.hProcess,
                procInfo.hThread,
                procInfo.dwProcessId);
        }
        catch
        {
            pseudoConsole?.Dispose();
            inputReadSide.Dispose();
            inputWriteSide.Dispose();
            outputReadSide.Dispose();
            outputWriteSide.Dispose();
            throw;
        }
        finally
        {
            if (attributeList != IntPtr.Zero)
            {
                NativeMethods.DeleteProcThreadAttributeList(attributeList);
                Marshal.FreeHGlobal(attributeList);
            }
        }
    }

    public void SendInput(string text)
    {
        if (_disposed || string.IsNullOrEmpty(text))
        {
            return;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        SendBytes(bytes);
    }

    public void SendBytes(ReadOnlySpan<byte> bytes)
    {
        if (_disposed || bytes.IsEmpty)
        {
            return;
        }

        lock (_writeLock)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                _inputStream.Write(bytes);
                _inputStream.Flush();
            }
            catch (IOException)
            {
                // Pipe closed as child exited.
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    public void Resize(short cols, short rows)
    {
        if (_disposed)
        {
            return;
        }

        _pseudoConsole.Resize(cols, rows);
    }

    private void ReadOutputLoop()
    {
        byte[] buffer = new byte[4096];
        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                int bytesRead = _outputStream.Read(buffer, 0, buffer.Length);
                if (bytesRead <= 0)
                {
                    break;
                }

                string decoded = _utf8Decoder.Decode(buffer.AsSpan(0, bytesRead));
                if (decoded.Length > 0)
                {
                    OutputReceived?.Invoke(decoded);
                }
            }

            string tail = _utf8Decoder.Decode(ReadOnlySpan<byte>.Empty, flush: true);
            if (tail.Length > 0)
            {
                OutputReceived?.Invoke(tail);
            }
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void WaitForExitLoop()
    {
        try
        {
            NativeMethods.WaitForSingleObject(_processHandle, NativeMethods.INFINITE);
            int exitCode = 0;
            if (NativeMethods.GetExitCodeProcess(_processHandle, out uint code))
            {
                exitCode = unchecked((int)code);
            }

            ProcessExited?.Invoke(exitCode);
        }
        catch
        {
        }
    }

    private bool GetIsAlive()
    {
        if (_processHandle == IntPtr.Zero)
        {
            return false;
        }

        return NativeMethods.GetExitCodeProcess(_processHandle, out uint code) && code == NativeMethods.STILL_ACTIVE;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();

        try { _inputStream.Dispose(); } catch { }
        try { _outputStream.Dispose(); } catch { }
        try { _pseudoConsole.Dispose(); } catch { }

        if (_processHandle != IntPtr.Zero)
        {
            if (NativeMethods.GetExitCodeProcess(_processHandle, out uint code) && code == NativeMethods.STILL_ACTIVE)
            {
                NativeMethods.TerminateProcess(_processHandle, 0);
            }
            NativeMethods.CloseHandle(_processHandle);
        }

        if (_threadHandle != IntPtr.Zero)
        {
            NativeMethods.CloseHandle(_threadHandle);
        }

        _cts.Dispose();
    }
}
