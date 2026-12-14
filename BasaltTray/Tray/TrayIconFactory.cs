using System.Numerics;
using BasaltTray.Interop;

namespace BasaltTray.Tray;

/// <summary>Draws basalt columns with their upper faces colored by server state.</summary>
public static class TrayIconFactory
{
    private const uint LimeGreen = 0x32CD32;
    private const uint DeepSkyBlue = 0x00BFFF;
    private const uint Orange = 0xFFA500;
    private const uint Crimson = 0xDC143C;
    private const uint Gray = 0x808080;
    private const uint LeftFace = 0x5E738D;
    private const uint RightFace = 0x354860;
    private const double ColumnRadius = 0.26;
    private const double LeftColumnX = -0.25;
    private const double LeftColumnY = 0.12;
    private const double LeftColumnHeight = 0.10;
    private const double RightColumnX = 0.22;
    private const double RightColumnY = 0.015;
    private const double RightColumnHeight = 0.17;
    private const double RearColumnX = -0.10;
    private const double RearColumnY = -0.19;
    private const double RearColumnHeight = 0.23;
    // Each pixel is sampled on a grid of this side to smooth the edges.
    private const int SampleGrid = 4;
    private const int AlphaShift = 24;
    private const double OpaqueAlpha = 255;

    /// <summary>The icon in the size of the notification area.</summary>
    public static NativeIcon Create(ServerState state) => Create(state, NativeIcon.SmallSize);

    /// <param name="size">The side of the square image in pixels.</param>
    public static NativeIcon Create(ServerState state, int size)
    {
        var color = state switch
        {
            ServerState.Loaded => LimeGreen,
            ServerState.Unloaded => DeepSkyBlue,
            ServerState.Starting or ServerState.Stopping or ServerState.Loading => Orange,
            ServerState.Faulted => Crimson,
            _ => Gray,
        };
        var pixels = new uint[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                pixels[y * size + x] = SamplePixel(x, y, size, color);
            }
        }
        return NativeIcon.Create(size, pixels);
    }

    private static uint SamplePixel(int x, int y, int size, uint topColor)
    {
        var rgb = Vector3.Zero;
        var inside = 0;
        for (var sampleY = 0; sampleY < SampleGrid; sampleY++)
        {
            for (var sampleX = 0; sampleX < SampleGrid; sampleX++)
            {
                var dx = (x + (sampleX + 0.5) / SampleGrid) / size - 0.5;
                var dy = (y + (sampleY + 0.5) / SampleGrid) / size - 0.5;
                var color = ColumnColor(dx - LeftColumnX, dy - LeftColumnY, LeftColumnHeight, topColor)
                    ?? ColumnColor(dx - RightColumnX, dy - RightColumnY, RightColumnHeight, topColor)
                    ?? ColumnColor(dx - RearColumnX, dy - RearColumnY, RearColumnHeight, topColor);
                if (color is not uint face)
                    continue;

                rgb += ToRgb(face);
                inside++;
            }
        }
        if (inside == 0)
            return 0;

        rgb /= inside;
        var alpha = (uint)Math.Round(OpaqueAlpha * inside / (SampleGrid * SampleGrid));
        return alpha << AlphaShift
            | (uint)MathF.Round(rgb.X) << 16
            | (uint)MathF.Round(rgb.Y) << 8
            | (uint)MathF.Round(rgb.Z);
    }

    private static uint? ColumnColor(double x, double y, double height, uint topColor)
    {
        var sqrt3 = Math.Sqrt(3);
        var slope = Math.Abs(x) / sqrt3;
        if (slope > ColumnRadius / 2 || y < slope - ColumnRadius || y > ColumnRadius + height - slope)
            return null;
        if (y <= -slope)
            return topColor;
        return x < 0 ? LeftFace : RightFace;
    }

    private static Vector3 ToRgb(uint color) =>
        new(color >> 16, (color >> 8) & 0xFF, color & 0xFF);
}
