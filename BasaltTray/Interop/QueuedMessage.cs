using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>MSG</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct QueuedMessage
{
    public IntPtr Window;
    public uint Message;
    public UIntPtr WParam;
    public IntPtr LParam;
    public uint Time;
    public ScreenPoint Point;
}
