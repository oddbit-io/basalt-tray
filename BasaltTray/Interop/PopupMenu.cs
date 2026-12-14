using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>A context menu shown at the cursor that returns the chosen item.</summary>
public partial class PopupMenu : IDisposable
{
    private const uint StringItem = 0x0000;
    private const uint GrayedItem = 0x0001;
    private const uint CheckedItem = 0x0008;
    private const uint SeparatorItem = 0x0800;
    private const uint RightButton = 0x0002;
    private const uint ReturnCommand = 0x0100;

    private readonly IntPtr _handle;

    public PopupMenu()
    {
        _handle = CreatePopupMenu();
        if (_handle == IntPtr.Zero)
            throw new Win32Exception();
    }

    /// <param name="id">A non-zero value that <see cref="Show"/> returns when the user picks the item.</param>
    public void Add(uint id, string text, bool enabled = true, bool isChecked = false)
    {
        var flags = StringItem | (enabled ? 0 : GrayedItem) | (isChecked ? CheckedItem : 0);
        if (!AppendMenuW(_handle, flags, id, text))
            throw new Win32Exception();
    }

    /// <summary>Adds a line of text that the user reads and cannot pick.</summary>
    public void AddLabel(string text)
    {
        if (!AppendMenuW(_handle, StringItem | GrayedItem, UIntPtr.Zero, text))
            throw new Win32Exception();
    }

    public void AddSeparator()
    {
        if (!AppendMenuW(_handle, SeparatorItem, UIntPtr.Zero, null))
            throw new Win32Exception();
    }

    /// <summary>Shows the menu and waits for the user. Returns the id of the chosen item, or zero for none.</summary>
    public uint Show(NativeWindow owner)
    {
        if (!GetCursorPos(out var cursor))
            throw new Win32Exception();
        // The menu closes on a click outside it only while its owner is the foreground window.
        SetForegroundWindow(owner.Handle);
        var chosen = TrackPopupMenuEx(_handle, RightButton | ReturnCommand, cursor.X, cursor.Y, owner.Handle,
            IntPtr.Zero);
        // The posted message lets the shell finish the menu's mouse input before the next click on the icon.
        owner.Post(WindowMessages.Null);
        return (uint)chosen;
    }

    public void Dispose()
    {
        DestroyMenu(_handle);
        GC.SuppressFinalize(this);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenuW(IntPtr menu, uint flags, UIntPtr id, string? text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(IntPtr menu);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out ScreenPoint point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr exclude);
}
