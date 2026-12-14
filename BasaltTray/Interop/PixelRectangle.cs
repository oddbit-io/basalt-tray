using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>RECT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PixelRectangle
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}
