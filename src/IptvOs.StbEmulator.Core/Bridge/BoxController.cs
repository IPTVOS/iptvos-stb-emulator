using System.Globalization;
using IptvOs.StbEmulator.Core.Player;
using IptvOs.StbEmulator.Core.Security;

namespace IptvOs.StbEmulator.Core.Bridge;

/// <summary>The video player behind <c>gSTB.Play</c> (libmpv in the app).</summary>
public interface IMediaEngine
{
    bool IsAvailable { get; }

    /// <summary>
    /// Opens a stream. Events about it must carry <paramref name="generation"/>,
    /// so late events of a file that was replaced can be told apart.
    /// </summary>
    void Load(PlayCommand command, long generation);

    void StopPlayback();

    void SetPaused(bool paused);

    void Seek(double seconds);

    void SetVolume(int volume);

    void SetMute(bool mute);

    void SetLoop(bool enabled);

    void SetSpeed(double speed);
}

/// <summary>What the controller needs from the window around the portal.</summary>
public interface IBoxHost
{
    void SetVideoRect(VideoRect rect);

    void SendToPage(string json);

    void Navigate(string url);

    void Log(string category, string text);
}

public enum EngineEventKind
{
    /// <summary>The stream was opened and its tracks are known.</summary>
    FileLoaded,

    /// <summary>The decoder knows the video format.</summary>
    VideoFormat,

    /// <summary>Frames/sound are being output (also after a seek).</summary>
    PlaybackStarted,

    Position,
    Duration,
    PauseChanged,
    EndOfFile,
    Error,
}

public sealed record EngineEvent(EngineEventKind Kind)
{
    /// <summary>The <c>Load</c> generation the event belongs to.</summary>
    public long Generation { get; init; }

    public double Value { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public double FrameRate { get; init; }

    public string Text { get; init; } = string.Empty;
}

/// <summary>
/// Turns box API calls from the page into player and window actions, and
/// player events into <c>stbEvent.onEvent</c> codes (Infomir's list: 1 end of
/// content, 2 track info, 4 playback started, 5 open error, 7 video info).
/// Runs on one thread (the UI thread in the app).
/// </summary>
public sealed class BoxController
{
    public const int EventEndOfStream = 1;
    public const int EventTracksInfo = 2;
    public const int EventPlaybackStarted = 4;
    public const int EventOpenError = 5;
    public const int EventVideoInfo = 7;

    private static readonly TimeSpan PositionPushInterval = TimeSpan.FromMilliseconds(250);

    private readonly IMediaEngine _engine;
    private readonly IBoxHost _host;
    private readonly Resolution _screen;
    private readonly TimeProvider _time;
    private readonly SourcePolicy _policy;

    private PlayerState _state;
    private bool _loop;
    private bool _sentTracks;
    private bool _sentVideo;
    private bool _sentStarted;
    private long _lastPush;
    private long _generation;

    public BoxController(IMediaEngine engine, IBoxHost host, Resolution screen, SourcePolicy policy, int volume = 100, TimeProvider? time = null)
    {
        _engine = engine;
        _host = host;
        _screen = screen;
        _policy = policy;
        _time = time ?? TimeProvider.System;
        _state = new PlayerState { Volume = Math.Clamp(volume, 0, 100) };
    }

    public PlayerState State => _state;

    /// <summary>The last URL given to <c>Play</c> (for logs and tests).</summary>
    public PlayCommand? Current { get; private set; }

    /// <summary>Generation of the current <c>Play</c>; engine events of other generations are ignored.</summary>
    public long Generation => _generation;

    public VideoRect VideoRect { get; private set; } = VideoRect.FullScreen;

    /// <summary>Raised for every stbEvent code sent to the page.</summary>
    public event Action<int>? EventSent;

    public void Handle(PageMessage message)
    {
        if (message.Kind != PageMessageKind.Call)
        {
            return;
        }

        switch (message.Name)
        {
            case "Play":
                Play(message.StringArg(0));
                break;
            case "Stop":
                Current = null;
                _generation++;
                _engine.StopPlayback();
                Update(_state with { Playing = false, Paused = false, Position = 0, Duration = 0, VideoInfo = string.Empty });
                break;
            case "Pause":
                _engine.SetPaused(true);
                Update(_state with { Paused = _state.Playing });
                break;
            case "Continue":
                _engine.SetPaused(false);
                Update(_state with { Paused = false });
                break;
            case "SetPosTime":
                var t = Math.Max(0, message.NumberArg(0));
                _engine.Seek(t);
                Update(_state with { Position = t });
                break;
            case "SetVolume":
                var v = Math.Clamp(message.IntArg(0, _state.Volume), 0, 100);
                _engine.SetVolume(v);
                Update(_state with { Volume = v });
                break;
            case "SetMute":
                var m = message.IntArg(0) != 0;
                _engine.SetMute(m);
                Update(_state with { Mute = m });
                break;
            case "SetLoop":
                _loop = message.IntArg(0) != 0;
                _engine.SetLoop(_loop);
                break;
            case "SetSpeed":
                _engine.SetSpeed(SpeedFromBox(message.NumberArg(0, 1)));
                break;
            case "SetViewport":
                SetVideoRect(VideoLayout.FromViewport(message.IntArg(0), message.IntArg(1), message.IntArg(2), message.IntArg(3), _screen));
                break;
            case "SetPIG":
                SetVideoRect(VideoLayout.FromPig(message.IntArg(0), message.NumberArg(1), message.IntArg(2), message.IntArg(3), _screen));
                break;
            case "LoadURL":
                var url = message.StringArg(0);
                if (url.Length > 0)
                {
                    // The host resolves relative URLs against the page and
                    // checks the result with SourcePolicy.IsNavigable.
                    _host.Navigate(url);
                }

                break;
            case "InitPlayer":
            case "SetAspect":
            case "ExecAction":
            case "StandBy":
                _host.Log("api", message.Name + " " + message.StringArg(0));
                break;
            default:
                _host.Log("api", "unhandled call " + message.Name);
                break;
        }
    }

    public void OnEngineEvent(EngineEvent e)
    {
        if (e.Generation != _generation)
        {
            return; // about a file that was stopped or replaced since
        }

        switch (e.Kind)
        {
            case EngineEventKind.FileLoaded:
                if (!_sentTracks)
                {
                    _sentTracks = true;
                    Send(EventTracksInfo);
                }

                break;
            case EngineEventKind.VideoFormat:
                Update(_state with { VideoInfo = VideoInfoString(e.FrameRate, e.Width, e.Height) });
                if (!_sentVideo)
                {
                    _sentVideo = true;
                    Send(EventVideoInfo);
                }

                break;
            case EngineEventKind.PlaybackStarted:
                if (!_sentStarted && Current is not null)
                {
                    _sentStarted = true;
                    Update(_state with { Playing = true }, force: true);
                    Send(EventPlaybackStarted);
                }

                break;
            case EngineEventKind.Position:
                Update(_state with { Position = Math.Max(0, e.Value) });
                break;
            case EngineEventKind.Duration:
                Update(_state with { Duration = Math.Max(0, e.Value) }, force: true);
                break;
            case EngineEventKind.PauseChanged:
                Update(_state with { Paused = e.Value != 0 && _state.Playing }, force: true);
                break;
            case EngineEventKind.EndOfFile:
                if (Current is null)
                {
                    break;
                }

                Current = null;
                Update(_state with { Playing = false, Paused = false }, force: true);
                Send(EventEndOfStream);
                break;
            case EngineEventKind.Error:
                if (Current is null)
                {
                    break;
                }

                _host.Log("player", "error: " + e.Text);
                Current = null;
                Update(_state with { Playing = false, Paused = false }, force: true);
                Send(EventOpenError);
                break;
        }
    }

    /// <summary>
    /// The box format for <c>GetVideoInfo</c>, e.g.
    /// <c>{frameRate:25000,pictureWidth:704,pictureHeight:576,hPAR:1,vPAR:1}</c>
    /// (frame rate × 1000, square pixels).
    /// </summary>
    public static string VideoInfoString(double frameRate, int width, int height) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{{frameRate:{(int)Math.Round(frameRate * 1000)},pictureWidth:{width},pictureHeight:{height},hPAR:1,vPAR:1}}");

    private void Play(string playString)
    {
        if (!PlayCommand.TryParse(playString, out var cmd))
        {
            _host.Log("player", "Play without a URL");
            Send(EventOpenError);
            return;
        }

        _generation++;
        _sentTracks = _sentVideo = _sentStarted = false;
        if (!_policy.IsPlayable(cmd.Url))
        {
            _host.Log("player", "refused to open " + cmd.Url + " (only network streams may be played)");
            _engine.StopPlayback();
            Current = null;
            Update(_state with { Playing = false, Paused = false }, force: true);
            Send(EventOpenError);
            return;
        }

        Update(_state with { Playing = true, Paused = false, Position = cmd.StartPosition, Duration = 0, VideoInfo = string.Empty }, force: true);
        if (!_engine.IsAvailable)
        {
            _host.Log("player", "no video engine (libmpv-2.dll missing)");
            Current = null;
            Update(_state with { Playing = false }, force: true);
            Send(EventOpenError);
            return;
        }

        Current = cmd;
        _engine.SetLoop(_loop);
        _engine.Load(cmd, _generation);
    }

    private void SetVideoRect(VideoRect rect)
    {
        VideoRect = rect;
        _host.SetVideoRect(rect);
    }

    /// <summary>
    /// <c>SetSpeed</c> takes the box's speed codes; 1 is normal speed. Codes
    /// beyond that are mapped to a plain multiplier (good enough for v0.1).
    /// </summary>
    private static double SpeedFromBox(double code) => code is >= 0.25 and <= 8 ? code : 1;

    private void Send(int code)
    {
        _host.SendToPage(HostMessage.Event(code));
        EventSent?.Invoke(code);
    }

    private void Update(PlayerState next, bool force = false)
    {
        var positionOnly = next with { Position = _state.Position } == _state;
        _state = next;
        var nowTicks = _time.GetTimestamp();
        if (positionOnly && !force && _time.GetElapsedTime(_lastPush, nowTicks) < PositionPushInterval)
        {
            return;
        }

        _lastPush = nowTicks;
        _host.SendToPage(HostMessage.State(_state));
    }
}
