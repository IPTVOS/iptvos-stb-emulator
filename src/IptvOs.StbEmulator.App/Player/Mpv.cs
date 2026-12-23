using System.IO;
using System.Runtime.InteropServices;

namespace IptvOs.StbEmulator.App.Player;

/// <summary>
/// The parts of the libmpv client API (client.h, API 2.x) the emulator uses.
/// libmpv-2.dll is loaded at run time from the application folder; it is a
/// separate, replaceable LGPL library (see THIRD_PARTY_NOTICES.md).
/// </summary>
internal sealed unsafe class Mpv
{
    public const string LibraryName = "libmpv-2.dll";

    public const int EventNone = 0;
    public const int EventShutdown = 1;
    public const int EventLogMessage = 2;
    public const int EventStartFile = 6;
    public const int EventEndFile = 7;
    public const int EventFileLoaded = 8;
    public const int EventVideoReconfig = 17;
    public const int EventPlaybackRestart = 21;
    public const int EventPropertyChange = 22;

    public const int FormatNone = 0;
    public const int FormatString = 1;
    public const int FormatFlag = 3;
    public const int FormatInt64 = 4;
    public const int FormatDouble = 5;

    public const int EndReasonEof = 0;
    public const int EndReasonError = 4;

    [StructLayout(LayoutKind.Sequential)]
    public struct Event
    {
        public int EventId;
        public int Error;
        public ulong ReplyUserdata;
        public nint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyData
    {
        public nint Name;
        public int Format;
        public nint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct StartFileData
    {
        public long PlaylistEntryId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct EndFileData
    {
        public int Reason;
        public int Error;
        public long PlaylistEntryId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LogMessageData
    {
        public nint Prefix;
        public nint Level;
        public nint Text;
        public int LogLevel;
    }

    private readonly delegate* unmanaged[Cdecl]<ulong> _clientApiVersion;
    private readonly delegate* unmanaged[Cdecl]<nint> _create;
    private readonly delegate* unmanaged[Cdecl]<nint, int> _initialize;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _terminateDestroy;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, byte*, int> _setOptionString;
    private readonly delegate* unmanaged[Cdecl]<nint, ulong, byte**, int> _commandAsync;
    private readonly delegate* unmanaged[Cdecl]<nint, ulong, byte*, int, int> _observeProperty;
    private readonly delegate* unmanaged[Cdecl]<nint, double, Event*> _waitEvent;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _wakeup;
    private readonly delegate* unmanaged[Cdecl]<int, nint> _errorString;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, nint> _getPropertyString;
    private readonly delegate* unmanaged[Cdecl]<nint, void> _free;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, int> _requestLogMessages;

    private Mpv(nint lib)
    {
        nint F(string name) => NativeLibrary.GetExport(lib, name);
        _clientApiVersion = (delegate* unmanaged[Cdecl]<ulong>)F("mpv_client_api_version");
        _create = (delegate* unmanaged[Cdecl]<nint>)F("mpv_create");
        _initialize = (delegate* unmanaged[Cdecl]<nint, int>)F("mpv_initialize");
        _terminateDestroy = (delegate* unmanaged[Cdecl]<nint, void>)F("mpv_terminate_destroy");
        _setOptionString = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, int>)F("mpv_set_option_string");
        _commandAsync = (delegate* unmanaged[Cdecl]<nint, ulong, byte**, int>)F("mpv_command_async");
        _observeProperty = (delegate* unmanaged[Cdecl]<nint, ulong, byte*, int, int>)F("mpv_observe_property");
        _waitEvent = (delegate* unmanaged[Cdecl]<nint, double, Event*>)F("mpv_wait_event");
        _wakeup = (delegate* unmanaged[Cdecl]<nint, void>)F("mpv_wakeup");
        _errorString = (delegate* unmanaged[Cdecl]<int, nint>)F("mpv_error_string");
        _getPropertyString = (delegate* unmanaged[Cdecl]<nint, byte*, nint>)F("mpv_get_property_string");
        _free = (delegate* unmanaged[Cdecl]<nint, void>)F("mpv_free");
        _requestLogMessages = (delegate* unmanaged[Cdecl]<nint, byte*, int>)F("mpv_request_log_messages");
    }

    /// <summary>Loads libmpv from the application folder; null when it is missing or unusable.</summary>
    public static Mpv? TryLoad(out string problem)
    {
        var path = Path.Combine(AppContext.BaseDirectory, LibraryName);
        if (!File.Exists(path))
        {
            problem = LibraryName + " not found next to the application";
            return null;
        }

        if (!NativeLibrary.TryLoad(path, out var lib))
        {
            problem = LibraryName + " could not be loaded";
            return null;
        }

        try
        {
            var mpv = new Mpv(lib);
            var version = mpv.ClientApiVersion;
            if (version >> 16 != 2)
            {
                problem = $"{LibraryName} has client API {version >> 16}.{version & 0xFFFF}, 2.x is needed";
                return null;
            }

            problem = string.Empty;
            return mpv;
        }
        catch (EntryPointNotFoundException e)
        {
            problem = LibraryName + " is missing a function: " + e.Message;
            return null;
        }
    }

    public ulong ClientApiVersion => _clientApiVersion();

    public nint Create() => _create();

    public int Initialize(nint ctx) => _initialize(ctx);

    public void TerminateDestroy(nint ctx) => _terminateDestroy(ctx);

    public int SetOption(nint ctx, string name, string value)
    {
        using var n = new Utf8(name);
        using var v = new Utf8(value);
        return _setOptionString(ctx, n.Ptr, v.Ptr);
    }

    public int CommandAsync(nint ctx, params string[] args)
    {
        var strings = args.Select(a => new Utf8(a)).ToArray();
        try
        {
            var argv = stackalloc byte*[strings.Length + 1];
            for (var i = 0; i < strings.Length; i++)
            {
                argv[i] = strings[i].Ptr;
            }

            argv[strings.Length] = null;
            return _commandAsync(ctx, 0, argv);
        }
        finally
        {
            foreach (var s in strings)
            {
                s.Dispose();
            }
        }
    }

    public int ObserveProperty(nint ctx, ulong id, string name, int format)
    {
        using var n = new Utf8(name);
        return _observeProperty(ctx, id, n.Ptr, format);
    }

    public Event* WaitEvent(nint ctx, double timeout) => _waitEvent(ctx, timeout);

    public void Wakeup(nint ctx) => _wakeup(ctx);

    public string ErrorString(int error) => Marshal.PtrToStringUTF8(_errorString(error)) ?? error.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public string? GetPropertyString(nint ctx, string name)
    {
        using var n = new Utf8(name);
        var p = _getPropertyString(ctx, n.Ptr);
        if (p == 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUTF8(p);
        }
        finally
        {
            _free(p);
        }
    }

    public int RequestLogMessages(nint ctx, string level)
    {
        using var l = new Utf8(level);
        return _requestLogMessages(ctx, l.Ptr);
    }

    private readonly struct Utf8 : IDisposable
    {
        public Utf8(string s) => Ptr = (byte*)Marshal.StringToCoTaskMemUTF8(s);

        public byte* Ptr { get; }

        public void Dispose() => Marshal.FreeCoTaskMem((nint)Ptr);
    }
}
