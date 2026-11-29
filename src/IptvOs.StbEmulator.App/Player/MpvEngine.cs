using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using IptvOs.StbEmulator.Core.Bridge;
using IptvOs.StbEmulator.Core.Player;

namespace IptvOs.StbEmulator.App.Player;

/// <summary>
/// <see cref="IMediaEngine"/> on libmpv, rendering into a child window
/// (<c>--wid</c>). Commands are sent asynchronously, so the UI thread never
/// waits for the player; events are read on a background thread and handed to
/// <paramref name="onEvent"/> through the UI synchronisation context.
/// </summary>
internal sealed unsafe class MpvEngine : IMediaEngine, IDisposable
{
    private const ulong PropTimePos = 1;
    private const ulong PropDuration = 2;
    private const ulong PropPause = 3;

    private readonly Mpv? _mpv;
    private readonly nint _ctx;
    private readonly Action<EngineEvent> _onEvent;
    private readonly Action<string> _log;
    private readonly SynchronizationContext _ui;
    private readonly Thread? _thread;
    private readonly ConcurrentQueue<long> _pendingLoads = new();
    private long _currentEntry = -1;
    private long _activeGeneration;
    private long _reportedOutput = -1;
    private volatile bool _disposed;

    public MpvEngine(nint videoWindow, MpvSettings settings, Action<EngineEvent> onEvent, Action<string> log)
    {
        _onEvent = onEvent;
        _log = log;
        _ui = SynchronizationContext.Current ?? new SynchronizationContext();
        _mpv = Mpv.TryLoad(out var problem);
        if (_mpv is null)
        {
            Problem = problem;
            log("video engine unavailable: " + problem);
            return;
        }

        _ctx = _mpv.Create();
        if (_ctx == 0)
        {
            Problem = "mpv_create failed";
            log(Problem);
            _mpv = null;
            return;
        }

        var options = new (string Name, string Value)[]
        {
            ("wid", ((long)videoWindow).ToString(CultureInfo.InvariantCulture)),
            ("vo", settings.VideoOutput),
            ("hwdec", "auto-safe"),
            ("idle", "yes"),
            ("keep-open", "no"),
            ("force-window", "no"),
            ("config", "no"),
            ("load-scripts", "no"),
            ("ytdl", "no"),
            ("osc", "no"),
            ("osd-level", "0"),
            ("terminal", "no"),
            ("input-default-bindings", "no"),
            ("input-vo-keyboard", "no"),
            ("input-cursor", "no"),
            ("cursor-autohide", "no"),
            ("volume", settings.Volume.ToString(CultureInfo.InvariantCulture)),
            ("volume-max", "100"),
            ("user-agent", settings.UserAgent),
            ("network-timeout", "20"),
        };
        foreach (var (name, value) in options)
        {
            var err = _mpv.SetOption(_ctx, name, value);
            if (err < 0)
            {
                log($"mpv option {name}: {_mpv.ErrorString(err)}");
            }
        }

        var init = _mpv.Initialize(_ctx);
        if (init < 0)
        {
            Problem = "mpv_initialize: " + _mpv.ErrorString(init);
            log(Problem);
            _mpv.TerminateDestroy(_ctx);
            _mpv = null;
            return;
        }

        _mpv.RequestLogMessages(_ctx, "info");
        _mpv.ObserveProperty(_ctx, PropTimePos, "time-pos", Mpv.FormatDouble);
        _mpv.ObserveProperty(_ctx, PropDuration, "duration", Mpv.FormatDouble);
        _mpv.ObserveProperty(_ctx, PropPause, "pause", Mpv.FormatFlag);
        Version = _mpv.GetPropertyString(_ctx, "mpv-version") ?? string.Empty;
        FfmpegVersion = _mpv.GetPropertyString(_ctx, "ffmpeg-version") ?? string.Empty;
        log($"video engine: {Version}, FFmpeg {FfmpegVersion}, vo={settings.VideoOutput}");

        _thread = new Thread(EventLoop) { IsBackground = true, Name = "mpv events" };
        _thread.Start();
    }

    public bool IsAvailable => _mpv is not null && !_disposed;

    public string Problem { get; } = string.Empty;

    public string Version { get; } = string.Empty;

    public string FfmpegVersion { get; } = string.Empty;

    public void Load(PlayCommand command, long generation)
    {
        if (!IsAvailable)
        {
            return;
        }

        if (command.AudioTrack is not null || command.VideoTrack is not null || command.SubtitleTrack is not null)
        {
            _log("track options in the play string are not supported yet; playing default tracks");
        }

        Command("set", "start", command.StartPosition > 0 ? command.StartPosition.ToString("0.###", CultureInfo.InvariantCulture) : "none");
        Command("set", "pause", "no");

        // mpv starts files in the order of the loadfile commands; each
        // START_FILE takes the next generation, so events of a replaced file
        // keep its old generation and the controller ignores them.
        _pendingLoads.Enqueue(generation);
        if (Command("loadfile", command.Url, "replace") < 0)
        {
            Raise(new EngineEvent(EngineEventKind.Error) { Text = "loadfile was not accepted", Generation = generation });
        }
    }

    public void StopPlayback() => Command("stop");

    public void SetPaused(bool paused) => Command("set", "pause", paused ? "yes" : "no");

    public void Seek(double seconds) => Command("seek", seconds.ToString("0.###", CultureInfo.InvariantCulture), "absolute");

    public void SetVolume(int volume) => Command("set", "volume", Math.Clamp(volume, 0, 100).ToString(CultureInfo.InvariantCulture));

    public void SetMute(bool mute) => Command("set", "mute", mute ? "yes" : "no");

    public void SetLoop(bool enabled) => Command("set", "loop-file", enabled ? "inf" : "no");

    public void SetSpeed(double speed) => Command("set", "speed", speed.ToString("0.###", CultureInfo.InvariantCulture));

    public void Dispose()
    {
        if (_disposed || _mpv is null)
        {
            return;
        }

        _disposed = true;
        _mpv.Wakeup(_ctx);
        if (_thread is not null && !_thread.Join(TimeSpan.FromSeconds(5)))
        {
            // The event thread may still be inside mpv_wait_event; destroying
            // the handle now would free memory it uses. Leak it instead.
            _log("mpv event thread did not stop; the player is left running until the app exits");
            return;
        }

        _mpv.TerminateDestroy(_ctx);
    }

    private int Command(params string[] args)
    {
        if (!IsAvailable)
        {
            return -1;
        }

        var err = _mpv!.CommandAsync(_ctx, args);
        if (err < 0)
        {
            _log($"mpv {args[0]}: {_mpv.ErrorString(err)}");
        }

        return err;
    }

    private void EventLoop()
    {
        while (!_disposed)
        {
            var e = _mpv!.WaitEvent(_ctx, 1.0);
            if (_disposed)
            {
                return;
            }

            switch (e->EventId)
            {
                case Mpv.EventNone:
                    break;
                case Mpv.EventShutdown:
                    return;
                case Mpv.EventLogMessage:
                    var lm = (Mpv.LogMessageData*)e->Data;
                    // Copy now: the event memory is reused by the next mpv_wait_event.
                    var line = "mpv [" + Marshal.PtrToStringUTF8(lm->Prefix) + "] " + (Marshal.PtrToStringUTF8(lm->Text) ?? string.Empty).TrimEnd();
                    Post(() => _log(line), alwaysLog: true);
                    break;
                case Mpv.EventStartFile:
                    Interlocked.Exchange(ref _currentEntry, ((Mpv.StartFileData*)e->Data)->PlaylistEntryId);
                    if (_pendingLoads.TryDequeue(out var generation))
                    {
                        Interlocked.Exchange(ref _activeGeneration, generation);
                    }

                    break;
                case Mpv.EventFileLoaded:
                    Raise(new EngineEvent(EngineEventKind.FileLoaded));
                    break;
                case Mpv.EventVideoReconfig:
                    RaiseVideoFormat();
                    break;
                case Mpv.EventPlaybackRestart:
                    if (Interlocked.Exchange(ref _reportedOutput, Interlocked.Read(ref _currentEntry)) != Interlocked.Read(ref _currentEntry))
                    {
                        // Which video output and decoder really run (CI has no GPU).
                        var vo = _mpv.GetPropertyString(_ctx, "current-vo") ?? "none";
                        var hw = _mpv.GetPropertyString(_ctx, "hwdec-current") ?? "no";
                        var codec = _mpv.GetPropertyString(_ctx, "video-codec") ?? "-";
                        Post(() => _log($"playing: vo={vo}, hwdec={hw}, codec={codec}"), alwaysLog: true);
                    }

                    Raise(new EngineEvent(EngineEventKind.PlaybackStarted));
                    break;
                case Mpv.EventEndFile:
                    var ef = (Mpv.EndFileData*)e->Data;
                    if (ef->PlaylistEntryId != Interlocked.Read(ref _currentEntry))
                    {
                        break; // a file that was replaced by a newer Play
                    }

                    if (ef->Reason == Mpv.EndReasonEof)
                    {
                        Raise(new EngineEvent(EngineEventKind.EndOfFile));
                    }
                    else if (ef->Reason == Mpv.EndReasonError)
                    {
                        Raise(new EngineEvent(EngineEventKind.Error) { Text = _mpv.ErrorString(ef->Error) });
                    }

                    break;
                case Mpv.EventPropertyChange:
                    OnProperty(e->ReplyUserdata, (Mpv.PropertyData*)e->Data);
                    break;
            }
        }
    }

    private void OnProperty(ulong id, Mpv.PropertyData* p)
    {
        if (p->Format == Mpv.FormatNone || p->Data == 0)
        {
            return;
        }

        switch (id)
        {
            case PropTimePos when p->Format == Mpv.FormatDouble:
                Raise(new EngineEvent(EngineEventKind.Position) { Value = *(double*)p->Data });
                break;
            case PropDuration when p->Format == Mpv.FormatDouble:
                Raise(new EngineEvent(EngineEventKind.Duration) { Value = *(double*)p->Data });
                break;
            case PropPause when p->Format == Mpv.FormatFlag:
                Raise(new EngineEvent(EngineEventKind.PauseChanged) { Value = *(int*)p->Data });
                break;
        }
    }

    private void RaiseVideoFormat()
    {
        static int Int(string? s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        static double Dbl(string? s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

        var w = Int(_mpv!.GetPropertyString(_ctx, "video-params/w"));
        var h = Int(_mpv.GetPropertyString(_ctx, "video-params/h"));
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var fps = Dbl(_mpv.GetPropertyString(_ctx, "container-fps"));
        Raise(new EngineEvent(EngineEventKind.VideoFormat) { Width = w, Height = h, FrameRate = fps });
    }

    private void Raise(EngineEvent e)
    {
        // Tag with the generation of the file mpv is playing now (unless set).
        var tagged = e.Generation != 0 ? e : e with { Generation = Interlocked.Read(ref _activeGeneration) };
        Post(() => _onEvent(tagged), alwaysLog: false);
    }

    private void Post(Action action, bool alwaysLog)
    {
        _ui.Post(_ =>
        {
            if (!_disposed || alwaysLog)
            {
                action();
            }
        }, null);
    }
}

internal sealed record MpvSettings(string VideoOutput, int Volume, string UserAgent);
