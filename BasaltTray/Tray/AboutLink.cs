using BasaltTray.Interop;

namespace BasaltTray.Tray;

/// <summary>Where a link of the About window was drawn in the last layout.</summary>
public class AboutLink
{
    public required string Target { get; init; }

    public required PixelRectangle Bounds { get; init; }
}
