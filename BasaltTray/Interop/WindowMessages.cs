namespace BasaltTray.Interop;

/// <summary>Identifiers of the window messages the program handles.</summary>
public static class WindowMessages
{
    public const uint Null = 0x0000;
    public const uint Paint = 0x000F;
    public const uint NonClientCreate = 0x0081;
    public const uint NonClientDestroy = 0x0082;
    public const uint KeyDown = 0x0100;
    public const uint Timer = 0x0113;
    public const uint MouseMove = 0x0200;
    public const uint LeftButtonUp = 0x0202;
    public const uint LeftButtonDoubleClick = 0x0203;
    public const uint RightButtonUp = 0x0205;
    public const uint DpiChanged = 0x02E0;

    /// <summary>The first identifier of the range reserved for the program's own messages.</summary>
    public const uint Application = 0x8000;
}
