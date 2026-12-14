using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Sends Ctrl+C to the console of another process.</summary>
public static partial class ConsoleSignal
{
    private const uint CtrlCEvent = 0;

    /// <summary>Returns false when the process has exited or owns no console.</summary>
    public static bool TrySendInterrupt(int processId)
    {
        FreeConsole();
        if (!AttachConsole((uint)processId))
            return false;
        try
        {
            // The sender shares the console during the call and has to ignore its own signal.
            SetConsoleCtrlHandler(IntPtr.Zero, true);
            if (!GenerateConsoleCtrlEvent(CtrlCEvent, 0))
                throw new Win32Exception();
            return true;
        }
        finally
        {
            FreeConsole();
        }
    }

    /// <summary>Restores Ctrl+C handling. Child processes inherit the ignore flag from their parent.</summary>
    public static void EnableForChildren() => SetConsoleCtrlHandler(IntPtr.Zero, false);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FreeConsole();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GenerateConsoleCtrlEvent(uint controlEvent, uint processGroupId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConsoleCtrlHandler(IntPtr handler, [MarshalAs(UnmanagedType.Bool)] bool add);
}
