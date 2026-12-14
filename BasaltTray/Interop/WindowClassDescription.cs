using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>WNDCLASSEXW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct WindowClassDescription
{
    public uint Size;
    public uint Style;
    public delegate* unmanaged<IntPtr, uint, UIntPtr, IntPtr, IntPtr> Procedure;
    public int ClassExtraBytes;
    public int WindowExtraBytes;
    public IntPtr Instance;
    public IntPtr Icon;
    public IntPtr Cursor;
    public IntPtr Background;
    public char* MenuName;
    public char* ClassName;
    public IntPtr SmallIcon;
}
