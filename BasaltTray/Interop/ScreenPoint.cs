using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>POINT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ScreenPoint
{
    public int X;
    public int Y;
}
