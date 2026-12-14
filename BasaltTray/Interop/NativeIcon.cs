using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BasaltTray.Interop;

/// <summary>An icon handle built from pixels in memory.</summary>
public partial class NativeIcon : SafeHandleZeroOrMinusOneIsInvalid
{
    private const int SmallIconWidthMetric = 49;
    private const int ColorBitsPerPixel = 32;
    private const int MaskBitsPerPixel = 1;
    // Rows of a bitmap are padded to whole 16-bit words.
    private const int MaskRowAlignmentBits = 16;

    public NativeIcon() : base(true)
    {
    }

    /// <summary>The side in pixels of the icons the notification area shows.</summary>
    public static int SmallSize => GetSystemMetrics(SmallIconWidthMetric);

    /// <param name="size">The side of the square image.</param>
    /// <param name="pixels">Rows of <c>0xAARRGGBB</c> values with straight alpha, <paramref name="size"/> values a row.</param>
    public static NativeIcon Create(int size, uint[] pixels)
    {
        var maskRowBytes = (size + MaskRowAlignmentBits - 1) / MaskRowAlignmentBits * (MaskRowAlignmentBits / 8);
        // A zero mask leaves every pixel to the alpha channel of the colour bitmap.
        var mask = CreateBitmap(size, size, 1, MaskBitsPerPixel, new byte[maskRowBytes * size]);
        var color = CreateBitmap(size, size, 1, ColorBitsPerPixel, MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray());
        try
        {
            if (mask == IntPtr.Zero || color == IntPtr.Zero)
                throw new Win32Exception();
            var description = new IconDescription { IsIcon = 1, Mask = mask, Color = color };
            var icon = CreateIconIndirect(in description);
            return icon.IsInvalid ? throw new Win32Exception() : icon;
        }
        finally
        {
            DeleteObject(mask);
            DeleteObject(color);
        }
    }

    protected override bool ReleaseHandle() => DestroyIcon(handle);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    private static partial IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[] bits);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial NativeIcon CreateIconIndirect(in IconDescription description);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr handle);
}
