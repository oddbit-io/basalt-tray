using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>The system message box.</summary>
public static partial class MessageDialog
{
    private const uint ErrorIcon = 0x10;
    private const uint InformationIcon = 0x40;

    public static void ShowError(string title, string text) => MessageBoxW(IntPtr.Zero, text, title, ErrorIcon);

    public static void ShowInformation(string title, string text) =>
        MessageBoxW(IntPtr.Zero, text, title, InformationIcon);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}
