namespace IptvOs.StbEmulator.Core.Input;

/// <summary>Buttons of the remote control.</summary>
public enum RemoteButton
{
    Ok, Back, Exit, Up, Down, Left, Right, PageUp, PageDown, ChannelNext, ChannelPrev,
    VolumeUp, VolumeDown, Mute,
    Red, Green, Yellow, Blue,
    Refresh, Frame, Phone, Set, Tv, Menu, App,
    Rewind, Forward, Audio, Standby, Keyboard, PlayPause, Stop, Power, Record, Info,
    Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,
}

/// <summary>Commands of the emulator window itself (not remote buttons).</summary>
public enum HostShortcut
{
    Settings,
    Remote,
    Reload,
    DeveloperMode,
    FullScreen,
}

/// <summary>The <c>keydown</c> a portal receives for a button.</summary>
public readonly record struct KeyStroke(int KeyCode, bool Ctrl, bool Alt, bool Shift, string Key, string Code);

/// <summary>
/// Key codes and modifiers per Infomir's "RC/keyboard key codes" table: the
/// remote sends the same events as the listed PC key.
/// </summary>
public static class RemoteKeys
{
    private static readonly Dictionary<RemoteButton, KeyStroke> Map = Build();

    public static IReadOnlyDictionary<RemoteButton, KeyStroke> All => Map;

    public static KeyStroke For(RemoteButton button) => Map[button];

    private static Dictionary<RemoteButton, KeyStroke> Build()
    {
        var m = new Dictionary<RemoteButton, KeyStroke>
        {
            [RemoteButton.Ok] = Plain(13, "Enter", "Enter"),
            [RemoteButton.Back] = Plain(8, "Backspace", "Backspace"),
            [RemoteButton.Exit] = Plain(27, "Escape", "Escape"),
            [RemoteButton.Left] = Plain(37, "ArrowLeft", "ArrowLeft"),
            [RemoteButton.Up] = Plain(38, "ArrowUp", "ArrowUp"),
            [RemoteButton.Right] = Plain(39, "ArrowRight", "ArrowRight"),
            [RemoteButton.Down] = Plain(40, "ArrowDown", "ArrowDown"),
            [RemoteButton.PageUp] = Plain(33, "PageUp", "PageUp"),
            [RemoteButton.PageDown] = Plain(34, "PageDown", "PageDown"),
            [RemoteButton.ChannelNext] = Plain(9, "Tab", "Tab"),
            [RemoteButton.ChannelPrev] = new(9, Ctrl: false, Alt: false, Shift: true, "Tab", "Tab"),
            [RemoteButton.VolumeUp] = Plain(107, "+", "NumpadAdd"),
            [RemoteButton.VolumeDown] = Plain(109, "-", "NumpadSubtract"),
            [RemoteButton.Red] = Ctrl(112, "F1"),
            [RemoteButton.Green] = Ctrl(113, "F2"),
            [RemoteButton.Yellow] = Ctrl(114, "F3"),
            [RemoteButton.Blue] = Ctrl(115, "F4"),
            [RemoteButton.Refresh] = Ctrl(116, "F5"),
            [RemoteButton.Frame] = Ctrl(117, "F6"),
            [RemoteButton.Phone] = Ctrl(119, "F8"),
            [RemoteButton.Set] = Ctrl(120, "F9"),
            [RemoteButton.Tv] = Ctrl(121, "F10"),
            [RemoteButton.Menu] = Ctrl(122, "F11"),
            [RemoteButton.App] = Ctrl(123, "F12"),
            [RemoteButton.Rewind] = Alt(66, "b", "KeyB"),
            [RemoteButton.Forward] = Alt(70, "f", "KeyF"),
            [RemoteButton.Audio] = Alt(71, "g", "KeyG"),
            [RemoteButton.Standby] = Alt(74, "j", "KeyJ"),
            [RemoteButton.Keyboard] = Alt(76, "l", "KeyL"),
            [RemoteButton.PlayPause] = Alt(82, "r", "KeyR"),
            [RemoteButton.Stop] = Alt(83, "s", "KeyS"),
            [RemoteButton.Power] = Alt(85, "u", "KeyU"),
            [RemoteButton.Record] = Alt(87, "w", "KeyW"),
            [RemoteButton.Info] = Alt(89, "y", "KeyY"),
            [RemoteButton.Mute] = Alt(192, "`", "Backquote"),
        };
        for (var d = 0; d <= 9; d++)
        {
            m[RemoteButton.Digit0 + d] = Plain(48 + d, d.ToString(System.Globalization.CultureInfo.InvariantCulture), "Digit" + d);
        }

        return m;
    }

    private static KeyStroke Plain(int code, string key, string domCode) => new(code, Ctrl: false, Alt: false, Shift: false, key, domCode);

    private static KeyStroke Ctrl(int code, string fkey) => new(code, Ctrl: true, Alt: false, Shift: false, fkey, fkey);

    private static KeyStroke Alt(int code, string key, string domCode) => new(code, Ctrl: false, Alt: true, Shift: false, key, domCode);
}

/// <summary>
/// PC keys the host turns into remote buttons. Everything else (arrows,
/// Enter, Backspace, Esc, digits, Tab, PageUp/Down, Alt+letter, numpad +/-)
/// already produces the box's key code in the browser and is passed through.
/// </summary>
public static class KeyboardMap
{
    // Windows virtual-key codes.
    private const int VkF1 = 0x70;
    private const int VkF12 = 0x7B;
    private const int VkBrowserBack = 0xA6;
    private const int VkVolumeMute = 0xAD;
    private const int VkVolumeDown = 0xAE;
    private const int VkVolumeUp = 0xAF;
    private const int VkMediaNext = 0xB0;
    private const int VkMediaPrev = 0xB1;
    private const int VkMediaStop = 0xB2;
    private const int VkMediaPlayPause = 0xB3;

    /// <summary>F12 without modifiers opens the developer tools (developer mode only); it is not a remote key.</summary>
    public static bool IsDevToolsKey(int virtualKey, bool ctrl, bool alt, bool shift) =>
        virtualKey == VkF12 && !ctrl && !alt && !shift;

    /// <summary>
    /// Ctrl+Shift+letter commands of the emulator window. No button in the
    /// remote key table uses Ctrl and Shift together, so the portal loses nothing.
    /// </summary>
    public static bool TryHostShortcut(int virtualKey, bool ctrl, bool alt, bool shift, out HostShortcut shortcut)
    {
        shortcut = default;
        if (!ctrl || !shift || alt)
        {
            return false;
        }

        HostShortcut? s = virtualKey switch
        {
            'S' => HostShortcut.Settings,
            'K' => HostShortcut.Remote,
            'R' => HostShortcut.Reload,
            'D' => HostShortcut.DeveloperMode,
            'F' => HostShortcut.FullScreen,
            _ => null,
        };
        if (s is { } found)
        {
            shortcut = found;
            return true;
        }

        return false;
    }

    public static bool TryMap(int virtualKey, bool ctrl, bool alt, bool shift, out RemoteButton button)
    {
        button = default;
        if (alt || shift)
        {
            return false;
        }

        switch (virtualKey)
        {
            case VkBrowserBack: button = RemoteButton.Back; return true;
            case VkVolumeMute: button = RemoteButton.Mute; return true;
            case VkVolumeDown: button = RemoteButton.VolumeDown; return true;
            case VkVolumeUp: button = RemoteButton.VolumeUp; return true;
            case VkMediaNext: button = RemoteButton.Forward; return true;
            case VkMediaPrev: button = RemoteButton.Rewind; return true;
            case VkMediaStop: button = RemoteButton.Stop; return true;
            case VkMediaPlayPause: button = RemoteButton.PlayPause; return true;
        }

        // F1–F11 with or without Ctrl, Ctrl+F12: colour and function keys
        // (the box sends them with Ctrl). F7 has no remote button.
        if (virtualKey >= VkF1 && virtualKey <= VkF12)
        {
            var n = virtualKey - VkF1 + 1;
            if (n == 12 && !ctrl)
            {
                return false;
            }

            RemoteButton? b = n switch
            {
                1 => RemoteButton.Red,
                2 => RemoteButton.Green,
                3 => RemoteButton.Yellow,
                4 => RemoteButton.Blue,
                5 => RemoteButton.Refresh,
                6 => RemoteButton.Frame,
                8 => RemoteButton.Phone,
                9 => RemoteButton.Set,
                10 => RemoteButton.Tv,
                11 => RemoteButton.Menu,
                12 => RemoteButton.App,
                _ => null,
            };
            if (b is { } found)
            {
                button = found;
                return true;
            }
        }

        return false;
    }
}
