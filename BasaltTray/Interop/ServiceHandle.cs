using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BasaltTray.Interop;

/// <summary>A handle of the service control manager or of one service.</summary>
public partial class ServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public ServiceHandle() : base(true)
    {
    }

    protected override bool ReleaseHandle() => CloseServiceHandle(handle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseServiceHandle(IntPtr handle);
}
