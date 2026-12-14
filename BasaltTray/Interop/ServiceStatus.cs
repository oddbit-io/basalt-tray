using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>SERVICE_STATUS</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ServiceStatus
{
    public uint ServiceType;
    public ServiceState CurrentState;
    public uint ControlsAccepted;
    public uint Win32ExitCode;
    public uint ServiceSpecificExitCode;
    public uint CheckPoint;
    public uint WaitHint;
}
