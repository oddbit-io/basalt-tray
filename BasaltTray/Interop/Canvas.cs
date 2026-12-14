using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>
/// One pass of drawing on the client area of a window. A painting pass draws into a bitmap in memory and
/// copies it to the window when disposed, which keeps repaints free of flicker. A measuring pass only
/// measures text.
/// </summary>
public unsafe partial class Canvas : IDisposable
{
    // PAINTSTRUCT is 72 bytes on x64. Only the system reads it.
    private const int PaintStateBytes = 72;
    private const int TransparentBackground = 1;
    private const uint SourceCopy = 0x00CC0020;
    private const uint NormalIcon = 0x0003;
    private const uint WordBreak = 0x0010;
    private const uint Center = 0x0001;
    private const uint CalculateRectangle = 0x0400;
    private const uint NoPrefix = 0x0800;

    private readonly IntPtr _window;
    private readonly IntPtr _windowContext;
    private readonly IntPtr _context;
    private readonly IntPtr _bitmap;
    private readonly IntPtr _previousBitmap;
    private readonly byte[]? _paintState;

    private Canvas(NativeWindow window, bool painting)
    {
        _window = window.Handle;
        if (!GetClientRect(_window, out var client))
            throw new Win32Exception();
        Width = client.Right;
        Height = client.Bottom;
        if (!painting)
        {
            _windowContext = GetDC(_window);
            _context = _windowContext;
            return;
        }

        _paintState = new byte[PaintStateBytes];
        _windowContext = BeginPaint(_window, _paintState);
        _context = CreateCompatibleDC(_windowContext);
        _bitmap = CreateCompatibleBitmap(_windowContext, Width, Height);
        if (_context == IntPtr.Zero || _bitmap == IntPtr.Zero)
            throw new Win32Exception();
        _previousBitmap = SelectObject(_context, _bitmap);
        SetBkMode(_context, TransparentBackground);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Starts the answer to a paint message of the window.</summary>
    public static Canvas BeginPaint(NativeWindow window) => new(window, true);

    public static Canvas BeginMeasure(NativeWindow window) => new(window, false);

    public void Fill(uint rgb)
    {
        var brush = CreateSolidBrush(ToColorReference(rgb));
        var area = new PixelRectangle { Right = Width, Bottom = Height };
        FillRect(_context, in area, brush);
        DeleteObject(brush);
    }

    public PixelSize Measure(string text, GdiFont font)
    {
        var previous = SelectObject(_context, font.DangerousGetHandle());
        if (!GetTextExtentPoint32W(_context, text, text.Length, out var size))
            throw new Win32Exception();
        SelectObject(_context, previous);
        return size;
    }

    /// <summary>The height of the text broken into lines of at most <paramref name="width"/> pixels.</summary>
    public int MeasureWrappedHeight(string text, GdiFont font, int width)
    {
        var area = new PixelRectangle { Right = width };
        DrawWrapped(text, font, ref area, CalculateRectangle);
        return area.Bottom;
    }

    public void DrawText(string text, GdiFont font, uint rgb, int x, int y)
    {
        var previous = SelectObject(_context, font.DangerousGetHandle());
        SetTextColor(_context, ToColorReference(rgb));
        TextOutW(_context, x, y, text, text.Length);
        SelectObject(_context, previous);
    }

    /// <summary>Draws the text in centered lines inside the area.</summary>
    public void DrawWrappedCentered(string text, GdiFont font, uint rgb, PixelRectangle area)
    {
        SetTextColor(_context, ToColorReference(rgb));
        DrawWrapped(text, font, ref area, 0);
    }

    public void DrawIcon(NativeIcon icon, int x, int y, int size)
    {
        if (!DrawIconEx(_context, x, y, icon.DangerousGetHandle(), size, size, 0, IntPtr.Zero, NormalIcon))
            throw new Win32Exception();
    }

    public void Dispose()
    {
        if (_paintState is null)
        {
            ReleaseDC(_window, _windowContext);
        }
        else
        {
            BitBlt(_windowContext, 0, 0, Width, Height, _context, 0, 0, SourceCopy);
            SelectObject(_context, _previousBitmap);
            DeleteObject(_bitmap);
            DeleteDC(_context);
            EndPaint(_window, _paintState);
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>Turns <c>0xRRGGBB</c> into the <c>0x00BBGGRR</c> of a <c>COLORREF</c>.</summary>
    private static uint ToColorReference(uint rgb) =>
        (rgb & 0xFF) << 16 | (rgb & 0xFF00) | (rgb >> 16 & 0xFF);

    private void DrawWrapped(string text, GdiFont font, ref PixelRectangle area, uint extraFlags)
    {
        var previous = SelectObject(_context, font.DangerousGetHandle());
        if (DrawTextW(_context, text, text.Length, ref area, WordBreak | Center | NoPrefix | extraFlags) == 0)
            throw new Win32Exception();
        SelectObject(_context, previous);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr window, out PixelRectangle rectangle);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr context);

    [LibraryImport("user32.dll")]
    private static partial IntPtr BeginPaint(IntPtr window, byte[] paintState);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EndPaint(IntPtr window, byte[] paintState);

    [LibraryImport("user32.dll")]
    private static partial int FillRect(IntPtr context, in PixelRectangle rectangle, IntPtr brush);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int DrawTextW(IntPtr context, string text, int length, ref PixelRectangle rectangle,
        uint format);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DrawIconEx(IntPtr context, int x, int y, IntPtr icon, int width, int height,
        uint animationStep, IntPtr flickerFreeBrush, uint flags);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    private static partial IntPtr CreateCompatibleDC(IntPtr context);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    private static partial IntPtr CreateCompatibleBitmap(IntPtr context, int width, int height);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr context, IntPtr handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr context);

    [LibraryImport("gdi32.dll")]
    private static partial int SetBkMode(IntPtr context, int mode);

    [LibraryImport("gdi32.dll")]
    private static partial uint SetTextColor(IntPtr context, uint color);

    [LibraryImport("gdi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTextExtentPoint32W(IntPtr context, string text, int length, out PixelSize size);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TextOutW(IntPtr context, int x, int y, string text, int length);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source,
        int sourceX, int sourceY, uint operation);
}
