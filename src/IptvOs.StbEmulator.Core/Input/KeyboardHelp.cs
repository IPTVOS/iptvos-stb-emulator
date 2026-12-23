namespace IptvOs.StbEmulator.Core.Input;

/// <summary>One line of the key list in the settings window.</summary>
public sealed record KeyHelp(string Keys, string Action);

/// <summary>
/// The keyboard as a remote and the window commands, for the "Remote control"
/// page of the settings. Kept next to <see cref="KeyboardMap"/>; a test checks
/// that every window command is listed with the key that runs it.
/// </summary>
public static class KeyboardHelp
{
    public static IReadOnlyList<KeyHelp> Remote { get; } =
    [
        new("Arrow keys", "Up, down, left, right"),
        new("Enter", "OK"),
        new("Backspace", "Back"),
        new("Esc", "Exit"),
        new("0 – 9", "Digits"),
        new("Page Up / Page Down", "Page up / page down"),
        new("Tab / Shift+Tab", "Channel + / channel −"),
        new("Numpad + / Numpad −", "Volume + / volume −"),
        new("Alt+`", "Mute"),
        new("F1  F2  F3  F4", "Red, green, yellow, blue"),
        new("F5", "Refresh"),
        new("F6", "Frame"),
        new("F8", "Phone"),
        new("F9", "Set"),
        new("F10", "TV"),
        new("F11", "Menu"),
        new("Ctrl+F12", "App"),
        new("Alt+R", "Play / pause"),
        new("Alt+S", "Stop"),
        new("Alt+B / Alt+F", "Rewind / forward"),
        new("Alt+W", "Record"),
        new("Alt+G", "Audio track"),
        new("Alt+Y", "Info"),
        new("Alt+U", "Power"),
        new("Media keys", "Play / pause, stop, previous, next, volume, mute"),
    ];

    public static IReadOnlyList<(HostShortcut Shortcut, KeyHelp Help)> Window { get; } =
    [
        (HostShortcut.Settings, new("Ctrl+Shift+S", "Settings")),
        (HostShortcut.Remote, new("Ctrl+Shift+K", "On-screen remote")),
        (HostShortcut.Reload, new("Ctrl+Shift+R", "Reload the portal")),
        (HostShortcut.FullScreen, new("Ctrl+Shift+F", "Full screen on / off")),
        (HostShortcut.DeveloperMode, new("Ctrl+Shift+D", "Developer mode on / off (toolbar, F12 developer tools)")),
    ];
}
