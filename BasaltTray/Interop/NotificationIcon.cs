using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>An icon in the notification area. Mouse input on it arrives at the window as a callback message.</summary>
/// <remarks>
/// The shell refuses the icon while its taskbar is absent, at sign-in and during a shell restart.
/// The shell broadcasts <c>TaskbarCreated</c> once the taskbar exists, and the owner answers with <see cref="Restore"/>.
/// </remarks>
public unsafe partial class NotificationIcon : IDisposable
{
    private const uint AddCommand = 0;
    private const uint ModifyCommand = 1;
    private const uint DeleteCommand = 2;
    private const uint MessageFlag = 0x01;
    private const uint IconFlag = 0x02;
    private const uint TipFlag = 0x04;
    private const uint InfoFlag = 0x10;
    private const uint InformationInfo = 0x01;
    private const uint ErrorInfo = 0x03;
    private const uint IconId = 1;

    private readonly IntPtr _window;
    private readonly uint _callbackMessage;
    private NativeIcon _image;
    private string _tip;

    /// <param name="callbackMessage">The message the window receives. Its <c>lParam</c> holds the mouse message.</param>
    public NotificationIcon(NativeWindow window, uint callbackMessage, NativeIcon image, string tip)
    {
        _window = window.Handle;
        _callbackMessage = callbackMessage;
        _image = image;
        _tip = tip;
        Restore();
    }

    /// <summary>Adds the icon to a taskbar that lacks it.</summary>
    public void Restore()
    {
        var data = Describe();
        Shell_NotifyIconW(AddCommand, in data);
    }

    /// <summary>Replaces the image and the tooltip. The previous image is disposed.</summary>
    public void Update(NativeIcon image, string tip)
    {
        var previous = _image;
        _image = image;
        _tip = tip;
        Modify(Describe());
        if (!ReferenceEquals(previous, image))
            previous.Dispose();
    }

    public void ShowError(string title, string text) => ShowBalloon(title, text, ErrorInfo);

    public void ShowInformation(string title, string text) => ShowBalloon(title, text, InformationInfo);

    private void ShowBalloon(string title, string text, uint kind)
    {
        var data = Describe();
        data.Flags |= InfoFlag;
        data.InfoFlags = kind;
        Copy(title, new Span<char>(data.InfoTitle, NotificationIconData.InfoTitleCapacity));
        Copy(text, new Span<char>(data.Info, NotificationIconData.InfoCapacity));
        Modify(data);
    }

    public void Dispose()
    {
        var data = Describe();
        Shell_NotifyIconW(DeleteCommand, in data);
        _image.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Copies as much of the text as the buffer holds together with its terminating zero.</summary>
    private static void Copy(string text, Span<char> buffer)
    {
        var length = Math.Min(text.Length, buffer.Length - 1);
        text.AsSpan(0, length).CopyTo(buffer);
        buffer[length] = '\0';
    }

    private static void Modify(NotificationIconData data) => Shell_NotifyIconW(ModifyCommand, in data);

    private NotificationIconData Describe()
    {
        var data = new NotificationIconData
        {
            Size = (uint)sizeof(NotificationIconData),
            Window = _window,
            Id = IconId,
            Flags = MessageFlag | IconFlag | TipFlag,
            CallbackMessage = _callbackMessage,
            Icon = _image.DangerousGetHandle(),
        };
        Copy(_tip, new Span<char>(data.Tip, NotificationIconData.TipCapacity));
        return data;
    }

    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Shell_NotifyIconW(uint command, in NotificationIconData data);
}
