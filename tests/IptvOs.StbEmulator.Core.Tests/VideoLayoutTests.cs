using IptvOs.StbEmulator.Core.Player;

namespace IptvOs.StbEmulator.Core.Tests;

public class VideoLayoutTests
{
    private static readonly Resolution Screen = Resolution.Hd720;

    [Fact]
    public void Viewport_is_width_height_then_offset()
    {
        // The IPTV OS portal's preview box: 480x270 at (760, 96).
        var r = VideoLayout.FromViewport(480, 270, 760, 96, Screen);

        Assert.Equal(760 / 1280.0, r.X, 6);
        Assert.Equal(96 / 720.0, r.Y, 6);
        Assert.Equal(480 / 1280.0, r.Width, 6);
        Assert.Equal(270 / 720.0, r.Height, 6);
        Assert.False(r.IsFullScreen);
    }

    [Fact]
    public void Full_size_viewport_is_full_screen()
    {
        Assert.True(VideoLayout.FromViewport(1280, 720, 0, 0, Screen).IsFullScreen);
    }

    [Fact]
    public void Viewport_is_clipped_to_the_screen()
    {
        var r = VideoLayout.FromViewport(800, 600, 1000, 500, Screen);

        Assert.Equal(1.0, r.X + r.Width, 6);
        Assert.Equal(1.0, r.Y + r.Height, 6);
    }

    [Fact]
    public void Zero_size_viewport_hides_the_video()
    {
        Assert.True(VideoLayout.FromViewport(0, 0, 10, 10, Screen).IsEmpty);
        Assert.True(VideoLayout.FromViewport(-5, 100, 10, 10, Screen).IsEmpty);
    }

    [Fact]
    public void Pig_state_1_is_full_screen()
    {
        Assert.True(VideoLayout.FromPig(1, -1, 0, 0, Screen).IsFullScreen);
    }

    [Fact]
    public void Pig_state_0_scales_by_256ths()
    {
        var r = VideoLayout.FromPig(0, 128, 640, 0, Screen);

        Assert.Equal(0.5, r.X, 6);
        Assert.Equal(0.5, r.Width, 6);
        Assert.Equal(0.5, r.Height, 6);
    }

    [Fact]
    public void Screen_is_letterboxed_inside_the_window()
    {
        Assert.Equal(new PixelRect(0, 60, 1000, 562), VideoLayout.FitScreen(1000, 683, Screen));
        Assert.Equal(new PixelRect(140, 0, 1280, 720), VideoLayout.FitScreen(1560, 720, Screen));
        Assert.True(VideoLayout.FitScreen(0, 720, Screen).IsEmpty);
    }

    [Fact]
    public void Maps_video_rect_into_the_screen_area()
    {
        var area = new PixelRect(100, 50, 1920, 1080);
        var r = VideoLayout.ToPixels(VideoLayout.FromViewport(640, 360, 640, 0, Screen), area);

        Assert.Equal(new PixelRect(1060, 50, 960, 540), r);
        Assert.Equal(area, VideoLayout.ToPixels(VideoRect.FullScreen, area));
    }
}
