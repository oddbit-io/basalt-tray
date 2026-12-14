using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>
/// A top-level window that hands every message it receives to a handler and then lets the system process it.
/// A hidden one gives the thread a message target for timers, the notification icon and shell broadcasts.
/// A dialog one is a captioned window of fixed size that its owner paints.
/// </summary>
public unsafe partial class NativeWindow : IDisposable
{
    private const string ClassName = "BasaltTrayWindow";
    private const int UserData = -21;
    private const uint CaptionStyle = 0x00C00000;
    private const uint SystemMenuStyle = 0x00080000;
    private const uint DialogFrameStyle = 0x00000001;
    private const int ShowNormal = 1;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint WorkAreaParameter = 0x0030;
    private const int DarkTitleBarAttribute = 20;
    private const int ArrowCursor = 32512;
    private const int HandCursor = 32649;

    private static bool _classRegistered;

    private readonly Action<uint, UIntPtr, IntPtr> _handler;
    private readonly uint _style;
    private readonly uint _extendedStyle;
    private GCHandle _self;

    private NativeWindow(string title, uint style, uint extendedStyle, NativeWindow? owner,
        Action<uint, UIntPtr, IntPtr> handler)
    {
        _handler = handler;
        _style = style;
        _extendedStyle = extendedStyle;
        var instance = GetModuleHandleW(IntPtr.Zero);
        if (!_classRegistered)
        {
            fixed (char* className = ClassName)
            {
                var description = new WindowClassDescription
                {
                    Size = (uint)sizeof(WindowClassDescription),
                    Procedure = &Process,
                    Instance = instance,
                    ClassName = className,
                };
                if (RegisterClassExW(in description) == 0)
                    throw new Win32Exception();
            }
            _classRegistered = true;
        }
        _self = GCHandle.Alloc(this);
        Handle = CreateWindowExW(extendedStyle, ClassName, title, style, 0, 0, 0, 0,
            owner?.Handle ?? IntPtr.Zero, IntPtr.Zero, instance, GCHandle.ToIntPtr(_self));
        if (Handle == IntPtr.Zero)
            throw new Win32Exception();
    }

    /// <summary>Zero once the window is destroyed.</summary>
    public IntPtr Handle { get; private set; }

    /// <summary>The dots per inch of the monitor that shows the window.</summary>
    public int Dpi => (int)GetDpiForWindow(Handle);

    public static NativeWindow CreateHidden(Action<uint, UIntPtr, IntPtr> handler) =>
        new(ClassName, 0, 0, null, handler);

    /// <summary>Creates an invisible window with a caption and a close button. An owned one stays off the taskbar.</summary>
    public static NativeWindow CreateDialog(string title, NativeWindow? owner, Action<uint, UIntPtr, IntPtr> handler) =>
        new(title, CaptionStyle | SystemMenuStyle, DialogFrameStyle, owner, handler);

    /// <summary>Dispatches the messages of the current thread until <see cref="QuitMessageLoop"/>.</summary>
    public static void RunMessageLoop()
    {
        while (true)
        {
            var result = GetMessageW(out var message, IntPtr.Zero, 0, 0);
            if (result == 0)
                return;
            if (result < 0)
                throw new Win32Exception();
            DispatchMessageW(in message);
        }
    }

    public static void QuitMessageLoop() => PostQuitMessage(0);

    /// <summary>The identifier the system assigns to a message name shared between programs.</summary>
    public static uint RegisterMessage(string name)
    {
        var message = RegisterWindowMessageW(name);
        return message == 0 ? throw new Win32Exception() : message;
    }

    public void Post(uint message)
    {
        if (!PostMessageW(Handle, message, UIntPtr.Zero, IntPtr.Zero))
            throw new Win32Exception();
    }

    public void StartTimer(uint id, TimeSpan interval)
    {
        if (SetTimer(Handle, id, (uint)interval.TotalMilliseconds, IntPtr.Zero) == UIntPtr.Zero)
            throw new Win32Exception();
    }

    /// <summary>Gives the client area the size in pixels and centers the window on the work area.</summary>
    public void ResizeClient(int width, int height)
    {
        var frame = new PixelRectangle { Right = width, Bottom = height };
        if (!AdjustWindowRectExForDpi(ref frame, _style, false, _extendedStyle, (uint)Dpi))
            throw new Win32Exception();
        if (!SystemParametersInfoW(WorkAreaParameter, 0, out var workArea, 0))
            throw new Win32Exception();
        var outerWidth = frame.Right - frame.Left;
        var outerHeight = frame.Bottom - frame.Top;
        var x = workArea.Left + (workArea.Right - workArea.Left - outerWidth) / 2;
        var y = workArea.Top + (workArea.Bottom - workArea.Top - outerHeight) / 2;
        if (!SetWindowPos(Handle, IntPtr.Zero, x, y, outerWidth, outerHeight, NoZOrder | NoActivate))
            throw new Win32Exception();
    }

    /// <summary>Draws the caption in the dark or the light colors of the system.</summary>
    public void UseDarkTitleBar(bool dark)
    {
        var value = dark ? 1 : 0;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle, DarkTitleBarAttribute, in value, sizeof(int)));
    }

    /// <summary>Shows the window and brings it in front of the other windows.</summary>
    public void Activate()
    {
        ShowWindow(Handle, ShowNormal);
        SetForegroundWindow(Handle);
    }

    /// <summary>Asks for a repaint of the whole client area.</summary>
    public void Invalidate() => InvalidateRect(Handle, IntPtr.Zero, false);

    /// <summary>Shows the hand over a link and the arrow elsewhere, for the current mouse position.</summary>
    public void ShowLinkCursor(bool overLink) =>
        SetCursor(LoadCursorW(IntPtr.Zero, overLink ? HandCursor : ArrowCursor));

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
            DestroyWindow(Handle);
        GC.SuppressFinalize(this);
    }

    [UnmanagedCallersOnly]
    private static IntPtr Process(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam)
    {
        if (message == WindowMessages.NonClientCreate)
        {
            // CREATESTRUCTW starts with the parameter given to CreateWindowExW.
            SetWindowLongPtrW(window, UserData, *(IntPtr*)lParam);
        }
        var data = GetWindowLongPtrW(window, UserData);
        if (data == IntPtr.Zero || GCHandle.FromIntPtr(data).Target is not NativeWindow target)
            return DefWindowProcW(window, message, wParam, lParam);

        target._handler(message, wParam, lParam);
        var result = DefWindowProcW(window, message, wParam, lParam);
        if (message == WindowMessages.NonClientDestroy)
        {
            // The last message of a window. The user's close button and Dispose both end here.
            SetWindowLongPtrW(window, UserData, IntPtr.Zero);
            target.Handle = IntPtr.Zero;
            target._self.Free();
        }
        return result;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr GetModuleHandleW(IntPtr moduleName);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial ushort RegisterClassExW(in WindowClassDescription description);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateWindowExW(uint extendedStyle, string className, string windowName, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DefWindowProcW(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindowLongPtrW(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWindowLongPtrW(IntPtr window, int index, IntPtr value);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int GetMessageW(out QueuedMessage message, IntPtr window, uint filterMin, uint filterMax);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DispatchMessageW(in QueuedMessage message);

    [LibraryImport("user32.dll")]
    private static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial UIntPtr SetTimer(IntPtr window, UIntPtr id, uint milliseconds, IntPtr callback);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(IntPtr window);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustWindowRectExForDpi(ref PixelRectangle rectangle, uint style,
        [MarshalAs(UnmanagedType.Bool)] bool hasMenu, uint extendedStyle, uint dpi);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfoW(uint action, uint parameter, out PixelRectangle value,
        uint update);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height,
        uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InvalidateRect(IntPtr window, IntPtr rectangle, [MarshalAs(UnmanagedType.Bool)] bool erase);

    [LibraryImport("user32.dll")]
    private static partial IntPtr LoadCursorW(IntPtr instance, IntPtr cursor);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetCursor(IntPtr cursor);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr window, int attribute, in int value, int size);
}
