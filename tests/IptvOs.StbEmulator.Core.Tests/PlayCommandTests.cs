using IptvOs.StbEmulator.Core.Player;

namespace IptvOs.StbEmulator.Core.Tests;

public class PlayCommandTests
{
    [Theory]
    [InlineData("ffmpeg http://portal.example/live/u/p/1.ts", "ffmpeg", "http://portal.example/live/u/p/1.ts")]
    [InlineData("auto http://portal.example/movie/u/p/2.mp4", "auto", "http://portal.example/movie/u/p/2.mp4")]
    [InlineData("http://portal.example/x.m3u8", "auto", "http://portal.example/x.m3u8")]
    [InlineData("  ffrt   http://portal.example/a.ts  ", "ffrt", "http://portal.example/a.ts")]
    [InlineData("FFMPEG http://portal.example/a.ts", "ffmpeg", "http://portal.example/a.ts")]
    [InlineData("rtp 224.10.0.30:5004", "rtp", "udp://224.10.0.30:5004")]
    [InlineData("rtp rtp://224.10.0.30:5004", "rtp", "rtp://224.10.0.30:5004")]
    [InlineData("mpegts /media/1.mpg", "mpegts", "/media/1.mpg")]
    [InlineData("custom http://portal.example/a.ts", "custom", "http://portal.example/a.ts")]
    public void Splits_solution_and_url(string play, string solution, string url)
    {
        Assert.True(PlayCommand.TryParse(play, out var cmd));
        Assert.Equal(solution, cmd.Solution);
        Assert.Equal(url, cmd.Url);
    }

    [Fact]
    public void Reads_track_and_position_options()
    {
        Assert.True(PlayCommand.TryParse("rtpmpeg4_aac 224.10.0.32:5004 atrack:930 vtrack:920 strack:5 position:12.5", out var cmd));

        Assert.Equal("udp://224.10.0.32:5004", cmd.Url);
        Assert.Equal(930, cmd.AudioTrack);
        Assert.Equal(920, cmd.VideoTrack);
        Assert.Equal(5, cmd.SubtitleTrack);
        Assert.Equal(12.5, cmd.StartPosition);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ffmpeg")]
    public void Rejects_a_play_string_without_url(string? play)
    {
        Assert.False(PlayCommand.TryParse(play, out _));
    }

    [Theory]
    [InlineData("ffrt http://p.example/a.ts", true)]
    [InlineData("auto udp://239.0.0.1:1234", true)]
    [InlineData("ffmpeg http://p.example/a.mp4", false)]
    public void Knows_realtime_content(string play, bool realtime)
    {
        Assert.True(PlayCommand.TryParse(play, out var cmd));
        Assert.Equal(realtime, cmd.IsRealtime);
    }
}
