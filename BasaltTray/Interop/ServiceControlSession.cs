using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>
/// One run of the current process as a service: connects to the service control manager,
/// runs the service body and reports its states.
/// </summary>
public unsafe partial class ServiceControlSession
{
    private const uint OwnProcess = 0x10;
    private const uint AcceptStop = 0x1;
    private const uint AcceptPreshutdown = 0x100;
    private const uint StopControl = 1;
    private const uint InterrogateControl = 4;
    private const uint PreshutdownControl = 0xF;
    private const uint NoError = 0;
    private const uint CallNotImplemented = 120;
    private const uint ServiceSpecificError = 1066;

    // The service control manager calls the entry point and the control handler as plain functions.
    private static ServiceControlSession? _current;

    private readonly string _name;
    private readonly Func<ServiceControlSession, int> _body;
    private readonly CancellationTokenSource _stop = new();
    private IntPtr _statusHandle;

    private ServiceControlSession(string name, Func<ServiceControlSession, int> body)
    {
        _name = name;
        _body = body;
    }

    /// <summary>Cancelled when the service control manager asks the service to stop or the system shuts down.</summary>
    public CancellationToken StopRequested => _stop.Token;

    /// <summary>
    /// Runs <paramref name="body"/> as the service and returns after it ends.
    /// The value the body returns becomes the service-specific exit code, where zero reports a clean stop.
    /// </summary>
    public static void Run(string name, Func<ServiceControlSession, int> body)
    {
        _current = new ServiceControlSession(name, body);
        fixed (char* namePointer = name)
        {
            // SERVICE_TABLE_ENTRYW pairs a name with an entry point. A zero pair ends the table.
            var table = stackalloc IntPtr[4];
            table[0] = (IntPtr)namePointer;
            table[1] = (IntPtr)(delegate* unmanaged<uint, char**, void>)&ServiceMain;
            table[2] = IntPtr.Zero;
            table[3] = IntPtr.Zero;
            if (!StartServiceCtrlDispatcherW(table))
                throw new Win32Exception();
        }
    }

    public void ReportRunning() => Report(ServiceState.Running, AcceptStop | AcceptPreshutdown, 0, TimeSpan.Zero);

    public void ReportStopping(TimeSpan waitHint) => Report(ServiceState.StopPending, 0, 0, waitHint);

    [UnmanagedCallersOnly]
    private static void ServiceMain(uint argumentCount, char** arguments)
    {
        var session = _current ?? throw new InvalidOperationException("Service session is missing.");
        session.Serve();
    }

    [UnmanagedCallersOnly]
    private static uint HandleControl(uint control, uint eventType, void* eventData, void* context)
    {
        switch (control)
        {
            case StopControl:
            case PreshutdownControl:
                _current?._stop.Cancel();
                return NoError;
            case InterrogateControl:
                return NoError;
            default:
                return CallNotImplemented;
        }
    }

    private void Serve()
    {
        _statusHandle = RegisterServiceCtrlHandlerExW(_name, &HandleControl, null);
        if (_statusHandle == IntPtr.Zero)
            throw new Win32Exception();
        Report(ServiceState.StartPending, 0, 0, TimeSpan.Zero);
        var exitCode = _body(this);
        Report(ServiceState.Stopped, 0, (uint)exitCode, TimeSpan.Zero);
    }

    private void Report(ServiceState state, uint controlsAccepted, uint serviceExitCode, TimeSpan waitHint)
    {
        var status = new ServiceStatus
        {
            ServiceType = OwnProcess,
            CurrentState = state,
            ControlsAccepted = controlsAccepted,
            Win32ExitCode = serviceExitCode == 0 ? NoError : ServiceSpecificError,
            ServiceSpecificExitCode = serviceExitCode,
            WaitHint = (uint)waitHint.TotalMilliseconds,
        };
        if (!SetServiceStatus(_statusHandle, in status))
            throw new Win32Exception();
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool StartServiceCtrlDispatcherW(IntPtr* serviceTable);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr RegisterServiceCtrlHandlerExW(string name,
        delegate* unmanaged<uint, uint, void*, void*, uint> handler, void* context);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetServiceStatus(IntPtr statusHandle, in ServiceStatus status);
}
