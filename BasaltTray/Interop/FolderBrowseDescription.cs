using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>BROWSEINFOW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct FolderBrowseDescription
{
    public IntPtr Owner;
    public IntPtr Root;
    public char* DisplayName;
    public char* Title;
    public uint Flags;
    public IntPtr Callback;
    public IntPtr CallbackParameter;
    public int Image;
}
