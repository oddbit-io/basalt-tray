using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>Layout of <c>NOTIFYICONDATAW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct NotificationIconData
{
    public const int TipCapacity = 128;
    public const int InfoCapacity = 256;
    public const int InfoTitleCapacity = 64;

    public uint Size;
    public IntPtr Window;
    public uint Id;
    public uint Flags;
    public uint CallbackMessage;
    public IntPtr Icon;
    public fixed char Tip[TipCapacity];
    public uint State;
    public uint StateMask;
    public fixed char Info[InfoCapacity];
    public uint Version;
    public fixed char InfoTitle[InfoTitleCapacity];
    public uint InfoFlags;
    public Guid Item;
    public IntPtr BalloonIcon;
}
