using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>ICONINFO</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct IconDescription
{
    public int IsIcon;
    public uint HotspotX;
    public uint HotspotY;
    public IntPtr Mask;
    public IntPtr Color;
}
