using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BasaltTray.Interop;

/// <summary>A font handle for drawing on a <see cref="Canvas"/>.</summary>
public partial class GdiFont : SafeHandleZeroOrMinusOneIsInvalid
{
    private const int RegularWeight = 400;
    private const int BoldWeight = 700;
    private const uint DefaultCharacterSet = 1;
    private const uint ClearTypeQuality = 5;

    public GdiFont() : base(true)
    {
    }

    /// <param name="pixelHeight">The height of the characters, without the internal leading.</param>
    public static GdiFont Create(string face, int pixelHeight, bool bold)
    {
        // A negative height selects the character height.
        var font = CreateFontW(-pixelHeight, 0, 0, 0, bold ? BoldWeight : RegularWeight, 0, 0, 0,
            DefaultCharacterSet, 0, 0, ClearTypeQuality, 0, face);
        return font.IsInvalid ? throw new Win32Exception() : font;
    }

    protected override bool ReleaseHandle() => DeleteObject(handle);

    [LibraryImport("gdi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial GdiFont CreateFontW(int height, int width, int escapement, int orientation, int weight,
        uint italic, uint underline, uint strikeOut, uint characterSet, uint outputPrecision, uint clipPrecision,
        uint quality, uint pitchAndFamily, string face);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);
}
