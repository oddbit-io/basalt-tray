using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>The shell dialog that asks the user for a folder.</summary>
public static unsafe partial class FolderPicker
{
    private const uint FileSystemFoldersOnly = 0x0001;
    private const uint NewDialogStyle = 0x0040;
    private const int PathCapacity = 260;

    /// <summary>Returns the chosen folder, or null when the user cancels.</summary>
    public static string? Pick(NativeWindow owner, string title)
    {
        // The new dialog style runs on OLE.
        Marshal.ThrowExceptionForHR(OleInitialize(IntPtr.Zero));
        try
        {
            var path = stackalloc char[PathCapacity];
            fixed (char* titlePointer = title)
            {
                var description = new FolderBrowseDescription
                {
                    Owner = owner.Handle,
                    DisplayName = path,
                    Title = titlePointer,
                    Flags = FileSystemFoldersOnly | NewDialogStyle,
                };
                var item = SHBrowseForFolderW(in description);
                if (item == IntPtr.Zero)
                    return null;
                try
                {
                    return SHGetPathFromIDListW(item, path)
                        ? new string(path)
                        : throw new InvalidOperationException("Path of the chosen folder is missing.");
                }
                finally
                {
                    CoTaskMemFree(item);
                }
            }
        }
        finally
        {
            OleUninitialize();
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int OleInitialize(IntPtr reserved);

    [LibraryImport("ole32.dll")]
    private static partial void OleUninitialize();

    [LibraryImport("ole32.dll")]
    private static partial void CoTaskMemFree(IntPtr memory);

    [LibraryImport("shell32.dll")]
    private static partial IntPtr SHBrowseForFolderW(in FolderBrowseDescription description);

    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SHGetPathFromIDListW(IntPtr item, char* path);
}
