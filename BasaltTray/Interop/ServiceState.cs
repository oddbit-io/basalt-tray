namespace BasaltTray.Interop;

/// <summary>Values of <c>SERVICE_STATUS.dwCurrentState</c>.</summary>
public enum ServiceState : uint
{
    Stopped = 1,
    StartPending = 2,
    StopPending = 3,
    Running = 4,
    ContinuePending = 5,
    PausePending = 6,
    Paused = 7,
}
