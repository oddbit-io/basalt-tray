using System.Diagnostics;
using BasaltTray.Interop;
using Microsoft.Win32;

namespace BasaltTray.Tray;

/// <summary>
/// The About window: logo, name, version, a description and links. It follows the light or dark app theme of
/// Windows and paints itself.
/// </summary>
public class AboutWindow : IDisposable
{
    private const string FontFace = "Segoe UI";
    private const int DesignDpi = 96;
    private const int EscapeKey = 0x1B;
    private const int EnterKey = 0x0D;

    // Sizes in pixels at 96 dots per inch.
    private const int ClientWidth = 350;
    private const int Margin = 20;
    private const int BlockSpacing = 16;
    private const int LineSpacing = 4;
    private const int LicenseLineSpacing = 2;
    private const int RunSpacing = 4;
    private const int LogoSize = 128;
    private const int TitleFontSize = 20;
    private const int BodyFontSize = 12;
    private const int SecondaryFontSize = 11;

    private const string Description =
        "Basalt Tray keeps a Basalt inference server running as a Windows service. Start and stop the server, " +
        "load and unload the model, and open the web UI and the server log from the notification area.";

    private readonly NativeWindow _window;
    private readonly Action _closed;
    private readonly ServerState _logoState;
    private readonly uint _background;
    private readonly uint _text;
    private readonly uint _secondaryText;
    private readonly uint _faintText;
    private readonly uint _link;
    private readonly uint _hoveredLink;
    private readonly List<AboutLink> _links = [];
    private NativeIcon? _logo;
    private int _logoPixels;
    private string? _hoveredTarget;

    /// <param name="owner">The window that keeps this one off the taskbar, or null for a window of its own.</param>
    /// <param name="logoState">The server state whose color the logo shows.</param>
    /// <param name="closed">Called once after the window is gone.</param>
    public AboutWindow(NativeWindow? owner, ServerState logoState, Action closed)
    {
        _closed = closed;
        _logoState = logoState;
        var dark = UsesDarkTheme();
        _background = dark ? 0x1C1C1Eu : 0xF5F5F7u;
        _text = dark ? 0xDEDEDEu : 0x000000u;
        _secondaryText = dark ? 0x98989Du : 0x8F8F94u;
        _faintText = 0x808080;
        _link = dark ? 0x3D9BFFu : 0x2857B8u;
        _hoveredLink = dark ? 0x7CBBFFu : 0x3D9BFFu;

        _window = NativeWindow.CreateDialog($"About {ProductInfo.Name}", owner, HandleMessage);
        _window.UseDarkTitleBar(dark);
        FitToContent();
        _window.Activate();
    }

    public void Activate() => _window.Activate();

    public void Dispose()
    {
        _window.Dispose();
        _logo?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Reads the app theme the user picked in the Windows settings.</summary>
    private static bool UsesDarkTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }

    private static void Open(string target)
    {
        using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }

    private void HandleMessage(uint message, UIntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case WindowMessages.Paint:
                using (var canvas = Canvas.BeginPaint(_window))
                    Lay(canvas, draw: true);
                break;
            case WindowMessages.MouseMove:
                Hover(FindLink(lParam));
                break;
            case WindowMessages.LeftButtonUp:
                if (FindLink(lParam) is { } target)
                    Open(target);
                break;
            case WindowMessages.KeyDown when (int)wParam is EscapeKey or EnterKey:
                _window.Dispose();
                break;
            case WindowMessages.DpiChanged:
                FitToContent();
                break;
            case WindowMessages.NonClientDestroy:
                _closed();
                break;
        }
    }

    /// <summary>The link under the mouse position that a mouse message carries in its <c>lParam</c>.</summary>
    private string? FindLink(IntPtr position)
    {
        var x = (short)(position.ToInt64() & 0xFFFF);
        var y = (short)(position.ToInt64() >> 16 & 0xFFFF);
        foreach (var link in _links)
        {
            if (link.Bounds.Contains(x, y))
                return link.Target;
        }
        return null;
    }

    private void Hover(string? target)
    {
        _window.ShowLinkCursor(target is not null);
        if (target == _hoveredTarget)
            return;
        _hoveredTarget = target;
        _window.Invalidate();
    }

    private void FitToContent()
    {
        int height;
        using (var canvas = Canvas.BeginMeasure(_window))
            height = Lay(canvas, draw: false);
        _window.ResizeClient(Scale(ClientWidth), height);
        _window.Invalidate();
    }

    private int Scale(int designPixels) => designPixels * _window.Dpi / DesignDpi;

    /// <summary>
    /// Places every element from the top down and returns the height the content takes. With
    /// <paramref name="draw"/> it also paints the elements and records where the links are.
    /// </summary>
    private int Lay(Canvas canvas, bool draw)
    {
        using var titleFont = GdiFont.Create(FontFace, Scale(TitleFontSize), bold: true);
        using var bodyFont = GdiFont.Create(FontFace, Scale(BodyFontSize), bold: false);
        using var secondaryFont = GdiFont.Create(FontFace, Scale(SecondaryFontSize), bold: false);
        var width = Scale(ClientWidth);
        var y = Scale(Margin);
        if (draw)
        {
            _links.Clear();
            canvas.Fill(_background);
            canvas.DrawIcon(Logo(Scale(LogoSize)), (width - Scale(LogoSize)) / 2, y, Scale(LogoSize));
        }
        y += Scale(LogoSize) + Scale(BlockSpacing);

        Row(LineSpacing, Plain(ProductInfo.Name, titleFont, _text));
        Row(LineSpacing, Plain(ProductInfo.Tagline, secondaryFont, _secondaryText));
        Row(LineSpacing, Plain($"Version {ProductInfo.Version}", secondaryFont, _secondaryText));
        Row(BlockSpacing, Link("Release Notes", bodyFont, ProductInfo.ReleaseNotes));

        var textWidth = width - 2 * Scale(Margin);
        var descriptionHeight = canvas.MeasureWrappedHeight(Description, bodyFont, textWidth);
        if (draw)
        {
            canvas.DrawWrappedCentered(Description, bodyFont, _faintText, new PixelRectangle
            {
                Left = Scale(Margin), Top = y, Right = Scale(Margin) + textWidth, Bottom = y + descriptionHeight,
            });
        }
        y += descriptionHeight + Scale(BlockSpacing);

        Row(LineSpacing, Plain("Website:", secondaryFont, _secondaryText),
            Link(new Uri(ProductInfo.Website).Host, bodyFont, ProductInfo.Website));
        Row(BlockSpacing, Plain("Made by", secondaryFont, _secondaryText),
            Link("ODDBIT STUDIO", bodyFont, ProductInfo.Studio));

        Row(LicenseLineSpacing, Plain("Licensed under GPL-3.0", secondaryFont, _faintText));
        Row(Margin, Link("GPL-3.0", secondaryFont, ProductInfo.LicensePath),
            Plain("·", secondaryFont, _secondaryText),
            Link("Third-Party Notices", secondaryFont, ProductInfo.ThirdPartyNoticesPath),
            Plain("·", secondaryFont, _secondaryText),
            Link(ProductInfo.ContactAddress, secondaryFont, $"mailto:{ProductInfo.ContactAddress}"));
        return y;

        // Centers the runs on one line and moves down by the line and the space after it.
        void Row(int spacingAfter, params AboutRun[] runs)
        {
            var sizes = runs.Select(run => canvas.Measure(run.Text, run.Font)).ToArray();
            var rowWidth = sizes.Sum(size => size.Width) + Scale(RunSpacing) * (runs.Length - 1);
            var rowHeight = sizes.Max(size => size.Height);
            var x = (width - rowWidth) / 2;
            for (var i = 0; i < runs.Length; i++)
            {
                var top = y + (rowHeight - sizes[i].Height) / 2;
                if (draw)
                    Draw(runs[i], x, top, sizes[i]);
                x += sizes[i].Width + Scale(RunSpacing);
            }
            y += rowHeight + Scale(spacingAfter);
        }

        void Draw(AboutRun run, int x, int top, PixelSize size)
        {
            var color = run.Target is null ? run.Color : run.Target == _hoveredTarget ? _hoveredLink : _link;
            canvas.DrawText(run.Text, run.Font, color, x, top);
            if (run.Target is null)
                return;
            _links.Add(new AboutLink
            {
                Target = run.Target,
                Bounds = new PixelRectangle { Left = x, Top = top, Right = x + size.Width, Bottom = top + size.Height },
            });
        }
    }

    private static AboutRun Plain(string text, GdiFont font, uint color) =>
        new() { Text = text, Font = font, Color = color };

    private static AboutRun Link(string text, GdiFont font, string target) =>
        new() { Text = text, Font = font, Target = target };

    private NativeIcon Logo(int pixels)
    {
        if (_logo is not null && _logoPixels == pixels)
            return _logo;
        _logo?.Dispose();
        _logoPixels = pixels;
        return _logo = TrayIconFactory.Create(_logoState, pixels);
    }
}
