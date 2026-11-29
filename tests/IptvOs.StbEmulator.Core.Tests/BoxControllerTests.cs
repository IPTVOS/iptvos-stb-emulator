using System.Text.Json;
using IptvOs.StbEmulator.Core.Bridge;
using IptvOs.StbEmulator.Core.Player;
using IptvOs.StbEmulator.Core.Security;

namespace IptvOs.StbEmulator.Core.Tests;

public class BoxControllerTests
{
    private sealed class FakeEngine : IMediaEngine
    {
        public bool IsAvailable { get; set; } = true;
        public List<string> Calls { get; } = [];
        public long LastGeneration { get; private set; }
        public void Load(PlayCommand command, long generation)
        {
            LastGeneration = generation;
            Calls.Add("load " + command.Url + " @" + command.StartPosition);
        }
        public void StopPlayback() => Calls.Add("stop");
        public void SetPaused(bool paused) => Calls.Add("pause " + paused);
        public void Seek(double seconds) => Calls.Add("seek " + seconds);
        public void SetVolume(int volume) => Calls.Add("volume " + volume);
        public void SetMute(bool mute) => Calls.Add("mute " + mute);
        public void SetLoop(bool enabled) => Calls.Add("loop " + enabled);
        public void SetSpeed(double speed) => Calls.Add("speed " + speed);
    }

    private sealed class FakeHost : IBoxHost
    {
        public List<string> Sent { get; } = [];
        public List<VideoRect> Rects { get; } = [];
        public List<string> Navigations { get; } = [];
        public void SetVideoRect(VideoRect rect) => Rects.Add(rect);
        public void SendToPage(string json) => Sent.Add(json);
        public void Navigate(string url) => Navigations.Add(url);
        public void Log(string category, string text) { }

        public List<int> Events => Sent
            .Select(s => JsonDocument.Parse(s).RootElement)
            .Where(e => e.GetProperty("t").GetString() == "event")
            .Select(e => e.GetProperty("code").GetInt32())
            .ToList();

        public JsonElement LastState => Sent
            .Select(s => JsonDocument.Parse(s).RootElement)
            .Last(e => e.GetProperty("t").GetString() == "state");
    }

    private readonly FakeEngine _engine = new();
    private readonly FakeHost _host = new();
    private readonly BoxController _box;

    private static readonly SourcePolicy Policy = new("https://portal.example/c/");

    public BoxControllerTests() => _box = new BoxController(_engine, _host, Resolution.Hd720, Policy);

    // An engine event about the stream the controller is playing now.
    private EngineEvent Now(EngineEventKind kind) => new(kind) { Generation = _box.Generation };

    private static PageMessage Call(string method, params object[] args)
    {
        var json = JsonSerializer.Serialize(new { t = "call", m = method, a = args });
        Assert.True(PageMessage.TryParse(json, out var msg));
        return msg;
    }

    [Fact]
    public void Play_strips_the_solution_and_loads_the_url()
    {
        _box.Handle(Call("Play", "ffmpeg http://portal.example/live/u/t/1.ts", ""));

        Assert.Equal(["loop False", "load http://portal.example/live/u/t/1.ts @0"], _engine.Calls);
        Assert.True(_host.LastState.GetProperty("playing").GetBoolean());
    }

    [Fact]
    public void Player_events_become_stb_event_codes_once_per_play()
    {
        _box.Handle(Call("Play", "auto http://portal.example/a.ts"));
        _box.OnEngineEvent(Now(EngineEventKind.FileLoaded));
        _box.OnEngineEvent(Now(EngineEventKind.VideoFormat) with { Width = 1280, Height = 720, FrameRate = 25 });
        _box.OnEngineEvent(Now(EngineEventKind.PlaybackStarted));
        _box.OnEngineEvent(Now(EngineEventKind.PlaybackStarted)); // after a seek
        _box.OnEngineEvent(Now(EngineEventKind.EndOfFile));
        _box.OnEngineEvent(Now(EngineEventKind.EndOfFile)); // nothing playing any more

        Assert.Equal([2, 7, 4, 1], _host.Events);
        Assert.Equal("{frameRate:25000,pictureWidth:1280,pictureHeight:720,hPAR:1,vPAR:1}", _box.State.VideoInfo);
        Assert.False(_box.State.Playing);
    }

    [Fact]
    public void Open_error_is_event_5()
    {
        _box.Handle(Call("Play", "ffmpeg http://portal.example/missing.ts"));
        _box.OnEngineEvent(Now(EngineEventKind.Error) with { Text = "404" });

        Assert.Equal([5], _host.Events);
        Assert.False(_box.State.Playing);
    }

    [Fact]
    public void Play_without_video_engine_reports_event_5()
    {
        _engine.IsAvailable = false;

        _box.Handle(Call("Play", "ffmpeg http://portal.example/a.ts"));

        Assert.Equal([5], _host.Events);
        Assert.DoesNotContain(_engine.Calls, c => c.StartsWith("load", StringComparison.Ordinal));
    }

    [Fact]
    public void Play_without_url_reports_event_5()
    {
        _box.Handle(Call("Play", "ffmpeg"));

        Assert.Equal([5], _host.Events);
    }

    [Fact]
    public void Stop_does_not_raise_end_of_stream()
    {
        _box.Handle(Call("Play", "ffmpeg http://portal.example/a.ts"));
        _box.Handle(Call("Stop"));
        _box.OnEngineEvent(Now(EngineEventKind.EndOfFile));

        Assert.Empty(_host.Events);
        Assert.Contains("stop", _engine.Calls);
    }

    [Fact]
    public void Position_and_volume_commands_reach_the_engine()
    {
        _box.Handle(Call("Play", "ffmpeg http://portal.example/movie.mp4 position:30"));
        _box.Handle(Call("SetPosTime", 120));
        _box.Handle(Call("SetVolume", 150));
        _box.Handle(Call("SetMute", 1));
        _box.Handle(Call("Pause"));
        _box.Handle(Call("Continue"));

        Assert.Contains("load http://portal.example/movie.mp4 @30", _engine.Calls);
        Assert.Contains("seek 120", _engine.Calls);
        Assert.Contains("volume 100", _engine.Calls);
        Assert.Contains("mute True", _engine.Calls);
        Assert.Contains("pause True", _engine.Calls);
        Assert.Contains("pause False", _engine.Calls);
        Assert.Equal(100, _box.State.Volume);
        Assert.True(_box.State.Mute);
    }

    [Fact]
    public void Viewport_and_pig_move_the_video()
    {
        _box.Handle(Call("SetViewport", 480, 270, 760, 96));
        _box.Handle(Call("SetPIG", 1, -1, 0, 0));

        Assert.Equal(2, _host.Rects.Count);
        Assert.Equal(480 / 1280.0, _host.Rects[0].Width, 6);
        Assert.True(_host.Rects[1].IsFullScreen);
        Assert.True(_box.VideoRect.IsFullScreen);
    }

    [Fact]
    public void Viewport_accepts_numbers_sent_as_strings()
    {
        Assert.True(PageMessage.TryParse("""{"t":"call","m":"SetViewport","a":["640","360","0","0"]}""", out var msg));

        _box.Handle(msg);

        Assert.Equal(0.5, _host.Rects.Single().Width, 6);
    }

    [Fact]
    public void LoadURL_navigates_the_page()
    {
        _box.Handle(Call("LoadURL", "https://portal.example/other/"));

        Assert.Equal(["https://portal.example/other/"], _host.Navigations);
    }

    [Fact]
    public void Position_updates_are_throttled()
    {
        var time = new ManualTime();
        var host = new FakeHost();
        var box = new BoxController(_engine, host, Resolution.Hd720, Policy, time: time);
        box.Handle(Call("Play", "ffmpeg http://portal.example/a.ts"));
        var before = host.Sent.Count;

        box.OnEngineEvent(new EngineEvent(EngineEventKind.Position) { Value = 1, Generation = box.Generation });
        box.OnEngineEvent(new EngineEvent(EngineEventKind.Position) { Value = 1.1, Generation = box.Generation });
        time.Advance(TimeSpan.FromMilliseconds(300));
        box.OnEngineEvent(new EngineEvent(EngineEventKind.Position) { Value = 1.4, Generation = box.Generation });

        Assert.Equal(1, host.Sent.Count - before);
        Assert.Equal(1.4, host.LastState.GetProperty("position").GetDouble());
        Assert.Equal(1.4, box.State.Position);
    }

    [Theory]
    [InlineData(@"ffmpeg \\host\share\a.ts")]
    [InlineData("ffmpeg file:///C:/Windows/win.ini")]
    [InlineData("auto av://dshow:video=cam")]
    [InlineData("auto av://lavfi:testsrc")]
    [InlineData("auto edl://a.ts")]
    [InlineData("mpegts /media/1.mpg")]
    public void Refuses_non_network_streams(string play)
    {
        _box.Handle(Call("Play", play));

        Assert.Equal([5], _host.Events);
        Assert.DoesNotContain(_engine.Calls, c => c.StartsWith("load", StringComparison.Ordinal));
        Assert.False(_box.State.Playing);
    }

    [Fact]
    public void Test_mode_allows_generated_streams()
    {
        var box = new BoxController(_engine, _host, Resolution.Hd720, new SourcePolicy("https://fixture.example/", allowLocalSources: true));

        box.Handle(Call("Play", "auto av://lavfi:testsrc"));

        Assert.Contains("load av://lavfi:testsrc @0", _engine.Calls);
    }

    [Fact]
    public void Late_events_of_a_replaced_stream_are_ignored()
    {
        _box.Handle(Call("Play", "ffmpeg http://portal.example/a.ts"));
        var first = _box.Generation;
        _box.Handle(Call("Play", "ffmpeg http://portal.example/b.ts"));

        _box.OnEngineEvent(new EngineEvent(EngineEventKind.EndOfFile) { Generation = first });
        _box.OnEngineEvent(Now(EngineEventKind.PlaybackStarted));

        Assert.Equal([4], _host.Events);
        Assert.True(_box.State.Playing);
        Assert.Equal(_box.Generation, _engine.LastGeneration);
    }

    [Fact]
    public void Events_after_stop_are_ignored()
    {
        _box.Handle(Call("Play", "ffmpeg http://portal.example/a.ts"));
        var generation = _box.Generation;
        _box.Handle(Call("Stop"));

        _box.OnEngineEvent(new EngineEvent(EngineEventKind.PlaybackStarted) { Generation = generation });

        Assert.Empty(_host.Events);
    }

    private sealed class ManualTime : TimeProvider
    {
        private long _ticks = 1_000_000;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }
}
