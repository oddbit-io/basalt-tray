using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>SIZE</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PixelSize
{
    public int Width;
    public int Height;
}
