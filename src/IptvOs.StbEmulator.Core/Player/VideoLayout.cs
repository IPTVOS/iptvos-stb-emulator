namespace IptvOs.StbEmulator.Core.Player;

/// <summary>A rectangle in device pixels.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;
}

/// <summary>
/// Where the video window is, as fractions of the box screen (0..1), so it
/// does not depend on the size of the emulator window.
/// </summary>
public readonly record struct VideoRect(double X, double Y, double Width, double Height)
{
    public static readonly VideoRect FullScreen = new(0, 0, 1, 1);

    public bool IsFullScreen => this == FullScreen;

    public bool IsEmpty => Width <= 0 || Height <= 0;
}

public static class VideoLayout
{
    /// <summary>
    /// <c>gSTB.SetViewport(sizeX, sizeY, offsetX, offsetY)</c> in screen
    /// coordinates of the box. The rectangle is clipped to the screen.
    /// </summary>
    public static VideoRect FromViewport(int sizeX, int sizeY, int offsetX, int offsetY, Resolution screen) =>
        Clip(offsetX, offsetY, sizeX, sizeY, screen);

    /// <summary>
    /// <c>gSTB.SetPIG(state, scale, offsetX, offsetY)</c>: state 1 is full
    /// screen; state 0 shows the video at scale/256 of the screen size with its
    /// top-left corner at the offset.
    /// </summary>
    public static VideoRect FromPig(int state, double scale, int offsetX, int offsetY, Resolution screen)
    {
        if (state == 1 || scale <= 0)
        {
            return VideoRect.FullScreen;
        }

        var f = Math.Min(scale / 256.0, 1.0);
        return Clip(offsetX, offsetY, screen.Width * f, screen.Height * f, screen);
    }

    /// <summary>
    /// The largest rectangle with the aspect ratio of <paramref name="screen"/>
    /// that fits the client area, centred (the rest stays black).
    /// </summary>
    public static PixelRect FitScreen(int clientWidth, int clientHeight, Resolution screen)
    {
        if (clientWidth <= 0 || clientHeight <= 0)
        {
            return new PixelRect(0, 0, 0, 0);
        }

        var scale = Math.Min((double)clientWidth / screen.Width, (double)clientHeight / screen.Height);
        var w = Math.Max(1, (int)Math.Round(screen.Width * scale));
        var h = Math.Max(1, (int)Math.Round(screen.Height * scale));
        return new PixelRect((clientWidth - w) / 2, (clientHeight - h) / 2, w, h);
    }

    /// <summary>Maps the video rectangle into the screen area of the window.</summary>
    public static PixelRect ToPixels(VideoRect video, PixelRect screenArea)
    {
        var x = screenArea.X + (int)Math.Round(video.X * screenArea.Width);
        var y = screenArea.Y + (int)Math.Round(video.Y * screenArea.Height);
        var right = screenArea.X + (int)Math.Round((video.X + video.Width) * screenArea.Width);
        var bottom = screenArea.Y + (int)Math.Round((video.Y + video.Height) * screenArea.Height);
        return new PixelRect(x, y, Math.Max(0, right - x), Math.Max(0, bottom - y));
    }

    private static VideoRect Clip(double x, double y, double w, double h, Resolution screen)
    {
        var left = Math.Clamp(x, 0, screen.Width);
        var top = Math.Clamp(y, 0, screen.Height);
        var right = Math.Clamp(x + Math.Max(0, w), 0, screen.Width);
        var bottom = Math.Clamp(y + Math.Max(0, h), 0, screen.Height);
        var rect = new VideoRect(left / screen.Width, top / screen.Height, (right - left) / screen.Width, (bottom - top) / screen.Height);
        return rect.Width >= 0.999 && rect.Height >= 0.999 ? VideoRect.FullScreen : rect;
    }
}
