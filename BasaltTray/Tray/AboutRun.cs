using BasaltTray.Interop;

namespace BasaltTray.Tray;

/// <summary>One piece of text in a row of the About window, plain or a link.</summary>
public class AboutRun
{
    public required string Text { get; init; }

    public required GdiFont Font { get; init; }

    /// <summary>The color of plain text as <c>0xRRGGBB</c>. A link takes the accent color.</summary>
    public uint Color { get; init; }

    /// <summary>What the shell opens on a click: an address or a file. Null for plain text.</summary>
    public string? Target { get; init; }
}
