using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Tests;

public sealed class SettingsModelTests
{
    private static DeviceProfile Valid(string name, string mac = "00:1A:79:00:00:01") =>
        new() { Name = name, PortalUrl = "https://portal.example/c/", Mac = mac };

    [Fact]
    public void UniqueName_keeps_a_free_name_and_numbers_a_taken_one()
    {
        Assert.Equal("Kitchen", ProfileFile.UniqueName("Kitchen", ["Default"]));
        Assert.Equal("Default 2", ProfileFile.UniqueName("Default", ["Default"]));
        Assert.Equal("default 3", ProfileFile.UniqueName("default", ["Default", "DEFAULT 2"]));
        Assert.Equal("Box", ProfileFile.UniqueName("  ", []));
    }

    [Fact]
    public void A_list_of_valid_profiles_with_distinct_names_validates()
    {
        var file = new ProfileFile { ActiveProfile = "B", Profiles = [Valid("A"), Valid("B", "00:1A:79:00:00:02")] };

        Assert.Empty(file.Validate());
    }

    [Fact]
    public void Names_that_differ_only_in_case_are_a_clash()
    {
        var file = new ProfileFile { Profiles = [Valid("Box"), Valid("box")] };

        Assert.Contains(file.Validate(), e => e.Contains("Two profiles are called", StringComparison.Ordinal));
    }

    [Fact]
    public void Profile_errors_carry_the_profile_name()
    {
        var file = new ProfileFile { Profiles = [Valid("Good"), Valid("Bad") with { PortalUrl = "portal" }] };

        var error = Assert.Single(file.Validate());
        Assert.StartsWith("Bad: Portal URL", error, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_list_or_a_missing_active_profile_does_not_validate()
    {
        Assert.NotEmpty(new ProfileFile().Validate());
        Assert.NotEmpty(new ProfileFile { ActiveProfile = "Gone", Profiles = [Valid("A")] }.Validate());
    }

    [Fact]
    public void Languages_are_valid_profile_languages_and_round_trip_through_their_label()
    {
        foreach (var lang in SettingChoices.Languages)
        {
            Assert.Empty(new DeviceProfile { Name = "x", PortalUrl = "https://p.example/c/", Mac = "00:1A:79:00:00:01", Language = lang.Value }.Validate());
            Assert.Equal(lang.Value, SettingChoices.LanguageValue(lang.Label));
            Assert.Equal(lang.Label, SettingChoices.LanguageLabel(lang.Value));
        }

        Assert.Equal("xx", SettingChoices.LanguageValue(" XX "));
        Assert.Equal("xx", SettingChoices.LanguageLabel("xx"));
    }

    [Fact]
    public void Time_zones_are_iana_names_ordered_by_offset()
    {
        var zones = SettingChoices.TimeZones();

        Assert.NotEmpty(zones);
        Assert.All(zones, z => Assert.Contains('/', z.Value));
        Assert.Equal(zones.Count, zones.Select(z => z.Value).Distinct(StringComparer.Ordinal).Count());
        var berlin = Assert.Single(zones, z => z.Value == "Europe/Berlin");
        Assert.Matches(@"^\(UTC\+0[12]:00\) Europe/Berlin$", berlin.Label);
        Assert.True(zones.ToList().FindIndex(z => z.Value == "America/New_York") < zones.ToList().FindIndex(z => z.Value == "Europe/Berlin"));
    }

    [Theory]
    [InlineData("(UTC+01:00) Europe/Berlin", "Europe/Berlin")]
    [InlineData("(UTC-05:00) America/New_York", "America/New_York")]
    [InlineData("  Europe/Istanbul ", "Europe/Istanbul")]
    public void A_time_zone_label_or_typed_name_gives_the_iana_name(string text, string expected)
    {
        Assert.Equal(expected, SettingChoices.TimeZoneValue(text));
    }

    [Fact]
    public void Every_window_command_is_listed_with_its_key()
    {
        foreach (var shortcut in Enum.GetValues<HostShortcut>())
        {
            var (_, help) = Assert.Single(KeyboardHelp.Window, w => w.Shortcut == shortcut);
            var letter = help.Keys[^1];
            Assert.StartsWith("Ctrl+Shift+", help.Keys, StringComparison.Ordinal);
            Assert.True(KeyboardMap.TryHostShortcut(letter, ctrl: true, alt: false, shift: true, out var mapped));
            Assert.Equal(shortcut, mapped);
        }
    }

    [Fact]
    public void Full_screen_on_start_is_off_by_default_and_saved()
    {
        Assert.False(new AppSettings().StartFullScreen);
        Assert.True(AppSettings.Parse(AppSettings.Serialize(new AppSettings { StartFullScreen = true })).StartFullScreen);
    }
}
