using System.Runtime.InteropServices;
using System.Text;
using UniShell.Core.ConPty;

namespace UniShell.Unino;

/// <summary>
/// Configures raw UTF-8 + Virtual Terminal I/O on Windows so UniNo receives intact
/// 3-byte Khmer UTF-8 sequences and standard VT100 control/escape keys without PDCurses corruption.
/// </summary>
internal sealed class VtConsole : IDisposable
{
    private const int STD_INPUT_HANDLE = -10;
    private const int STD_OUTPUT_HANDLE = -11;
    private const uint ENABLE_PROCESSED_INPUT = 0x0001;
    private const uint ENABLE_LINE_INPUT = 0x0002;
    private const uint ENABLE_ECHO_INPUT = 0x0004;
    private const uint ENABLE_VIRTUAL_TERMINAL_INPUT = 0x0200;
    private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;

    private readonly IntPtr _hIn;
    private readonly IntPtr _hOut;
    private readonly uint _origInMode;
    private readonly uint _origOutMode;
    private readonly bool _hasInMode;
    private readonly bool _hasOutMode;
    private readonly Stream _stdin;
    private readonly Stream _stdout;
    private readonly StreamingUtf8Decoder _decoder = new();
    private readonly byte[] _readBuf = new byte[1024];

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleCP(uint wCodePageID);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleOutputCP(uint wCodePageID);

    public VtConsole()
    {
        SetConsoleCP(65001);
        SetConsoleOutputCP(65001);
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);

        _hIn = GetStdHandle(STD_INPUT_HANDLE);
        _hOut = GetStdHandle(STD_OUTPUT_HANDLE);

        _hasInMode = GetConsoleMode(_hIn, out _origInMode);
        if (_hasInMode)
        {
            uint rawIn = (_origInMode & ~(ENABLE_ECHO_INPUT | ENABLE_LINE_INPUT | ENABLE_PROCESSED_INPUT))
                         | ENABLE_VIRTUAL_TERMINAL_INPUT;
            SetConsoleMode(_hIn, rawIn);
        }

        _hasOutMode = GetConsoleMode(_hOut, out _origOutMode);
        if (_hasOutMode)
        {
            SetConsoleMode(_hOut, _origOutMode | ENABLE_VIRTUAL_TERMINAL_PROCESSING);
        }

        _stdin = Console.OpenStandardInput();
        _stdout = Console.OpenStandardOutput();

        // Enter alternate screen buffer + enable application cursor keys
        Write("\x1b[?1049h\x1b[?1h\x1b[2J\x1b[H");
    }

    public int Width => Math.Max(40, Console.WindowWidth);
    public int Height => Math.Max(10, Console.WindowHeight);

    public void Write(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        _stdout.Write(bytes, 0, bytes.Length);
        _stdout.Flush();
    }

    public string ReadChunk()
    {
        int n = _stdin.Read(_readBuf, 0, _readBuf.Length);
        if (n <= 0)
        {
            return string.Empty;
        }

        return _decoder.Decode(_readBuf.AsSpan(0, n));
    }

    public void Dispose()
    {
        Write("\x1b[?1l\x1b[?1049l\x1b[?25h");
        if (_hasInMode)
        {
            SetConsoleMode(_hIn, _origInMode);
        }

        if (_hasOutMode)
        {
            SetConsoleMode(_hOut, _origOutMode);
        }
    }
}
