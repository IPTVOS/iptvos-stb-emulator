using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Tests;

public class RemoteKeysTests
{
    [Fact]
    public void Every_button_has_a_key()
    {
        foreach (var b in Enum.GetValues<RemoteButton>())
        {
            var k = RemoteKeys.For(b);
            Assert.InRange(k.KeyCode, 1, 255);
        }
    }

    // From Infomir's "RC/keyboard key codes" table.
    [Theory]
    [InlineData(RemoteButton.Ok, 13, false, false, false)]
    [InlineData(RemoteButton.Back, 8, false, false, false)]
    [InlineData(RemoteButton.Exit, 27, false, false, false)]
    [InlineData(RemoteButton.Left, 37, false, false, false)]
    [InlineData(RemoteButton.Down, 40, false, false, false)]
    [InlineData(RemoteButton.ChannelNext, 9, false, false, false)]
    [InlineData(RemoteButton.ChannelPrev, 9, false, false, true)]
    [InlineData(RemoteButton.VolumeUp, 107, false, false, false)]
    [InlineData(RemoteButton.VolumeDown, 109, false, false, false)]
    [InlineData(RemoteButton.Red, 112, true, false, false)]
    [InlineData(RemoteButton.Blue, 115, true, false, false)]
    [InlineData(RemoteButton.Refresh, 116, true, false, false)]
    [InlineData(RemoteButton.Menu, 122, true, false, false)]
    [InlineData(RemoteButton.App, 123, true, false, false)]
    [InlineData(RemoteButton.Rewind, 66, false, true, false)]
    [InlineData(RemoteButton.Forward, 70, false, true, false)]
    [InlineData(RemoteButton.PlayPause, 82, false, true, false)]
    [InlineData(RemoteButton.Stop, 83, false, true, false)]
    [InlineData(RemoteButton.Power, 85, false, true, false)]
    [InlineData(RemoteButton.Info, 89, false, true, false)]
    [InlineData(RemoteButton.Mute, 192, false, true, false)]
    [InlineData(RemoteButton.Digit0, 48, false, false, false)]
    [InlineData(RemoteButton.Digit9, 57, false, false, false)]
    public void Matches_the_documented_codes(RemoteButton button, int code, bool ctrl, bool alt, bool shift)
    {
        var k = RemoteKeys.For(button);

        Assert.Equal(code, k.KeyCode);
        Assert.Equal(ctrl, k.Ctrl);
        Assert.Equal(alt, k.Alt);
        Assert.Equal(shift, k.Shift);
    }

    [Theory]
    [InlineData(0x70, false, RemoteButton.Red)]
    [InlineData(0x70, true, RemoteButton.Red)]
    [InlineData(0x73, false, RemoteButton.Blue)]
    [InlineData(0x74, false, RemoteButton.Refresh)]
    [InlineData(0x7A, false, RemoteButton.Menu)]
    [InlineData(0x7B, true, RemoteButton.App)]
    [InlineData(0xB3, false, RemoteButton.PlayPause)]
    [InlineData(0xB2, false, RemoteButton.Stop)]
    [InlineData(0xAD, false, RemoteButton.Mute)]
    [InlineData(0xA6, false, RemoteButton.Back)]
    public void Maps_pc_keys_to_remote_buttons(int vk, bool ctrl, RemoteButton expected)
    {
        Assert.True(KeyboardMap.TryMap(vk, ctrl, alt: false, shift: false, out var b));
        Assert.Equal(expected, b);
    }

    [Theory]
    [InlineData(0x0D)] // Enter: passes through
    [InlineData(0x25)] // Left
    [InlineData(0x30)] // 0
    [InlineData(0x76)] // F7: no remote button
    [InlineData(0x7B)] // F12 alone: developer tools
    public void Leaves_native_keys_alone(int vk)
    {
        Assert.False(KeyboardMap.TryMap(vk, ctrl: false, alt: false, shift: false, out _));
    }

    [Fact]
    public void Alt_or_shift_combinations_pass_through()
    {
        Assert.False(KeyboardMap.TryMap(0x70, ctrl: false, alt: true, shift: false, out _));
        Assert.False(KeyboardMap.TryMap(0x70, ctrl: false, alt: false, shift: true, out _));
    }

    [Fact]
    public void F12_alone_is_the_dev_tools_key()
    {
        Assert.True(KeyboardMap.IsDevToolsKey(0x7B, false, false, false));
        Assert.False(KeyboardMap.IsDevToolsKey(0x7B, true, false, false));
        Assert.False(KeyboardMap.IsDevToolsKey(0x7A, false, false, false));
    }

    [Theory]
    [InlineData('S', HostShortcut.Settings)]
    [InlineData('K', HostShortcut.Remote)]
    [InlineData('R', HostShortcut.Reload)]
    [InlineData('D', HostShortcut.DeveloperMode)]
    [InlineData('F', HostShortcut.FullScreen)]
    public void Ctrl_shift_letters_are_window_commands(char key, HostShortcut expected)
    {
        Assert.True(KeyboardMap.TryHostShortcut(key, ctrl: true, alt: false, shift: true, out var s));
        Assert.Equal(expected, s);
        Assert.False(KeyboardMap.TryMap(key, ctrl: true, alt: false, shift: true, out _));
    }

    [Fact]
    public void Window_commands_need_ctrl_and_shift_only()
    {
        Assert.False(KeyboardMap.TryHostShortcut('S', ctrl: true, alt: false, shift: false, out _));
        Assert.False(KeyboardMap.TryHostShortcut('S', ctrl: false, alt: false, shift: true, out _));
        Assert.False(KeyboardMap.TryHostShortcut('S', ctrl: true, alt: true, shift: true, out _));
        Assert.False(KeyboardMap.TryHostShortcut('Q', ctrl: true, alt: false, shift: true, out _));
    }

    [Fact]
    public void No_remote_button_uses_ctrl_and_shift_together()
    {
        Assert.DoesNotContain(RemoteKeys.All.Values, k => k.Ctrl && k.Shift);
    }
}
