using System.ComponentModel;
using Microsoft.Win32.SafeHandles;

namespace UniShell.Core.ConPty;

/// <summary>
/// Managed wrapper around a Windows Pseudo Console (ConPTY) handle.
/// </summary>
public sealed class PseudoConsole : IDisposable
{
    private IntPtr _handle;
    private bool _disposed;

    public IntPtr Handle => _disposed ? IntPtr.Zero : _handle;

    private PseudoConsole(IntPtr handle)
    {
        _handle = handle;
    }

    public static PseudoConsole Create(short cols, short rows, SafeFileHandle inputReadSide, SafeFileHandle outputWriteSide)
    {
        var size = new NativeMethods.COORD(Math.Max((short)1, cols), Math.Max((short)1, rows));
        int hr = NativeMethods.CreatePseudoConsole(size, inputReadSide, outputWriteSide, 0, out IntPtr hPc);
        if (hr != 0)
        {
            throw new Win32Exception(hr, $"CreatePseudoConsole failed with HRESULT 0x{hr:X8}");
        }

        return new PseudoConsole(hPc);
    }

    public void Resize(short cols, short rows)
    {
        if (_disposed || _handle == IntPtr.Zero)
        {
            return;
        }

        var size = new NativeMethods.COORD(Math.Max((short)1, cols), Math.Max((short)1, rows));
        NativeMethods.ResizePseudoConsole(_handle, size);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_handle != IntPtr.Zero)
        {
            NativeMethods.ClosePseudoConsole(_handle);
            _handle = IntPtr.Zero;
        }
    }
}
