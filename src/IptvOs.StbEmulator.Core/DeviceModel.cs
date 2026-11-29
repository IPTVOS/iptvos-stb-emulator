namespace IptvOs.StbEmulator.Core;

/// <summary>
/// What the emulated box tells the portal about itself: the strings behind
/// <c>gSTB.GetDeviceModel</c>, <c>GetDeviceModelExt</c>,
/// <c>GetDeviceImageVersion</c> and the browser user agent.
/// </summary>
public sealed record DeviceModel(
    string Id,
    string ModelName,
    string ModelExt,
    string ImageVersion,
    string ImageVersionCurrent,
    string HardwareVersion,
    string UserAgent,
    Resolution DefaultResolution);

/// <summary>The box models a profile can pretend to be.</summary>
public static class DeviceModels
{
    // The MAG250 user agent is the one portals commonly see from that box
    // (its QtEmbedded WebKit browser). Portals look for "MAG200"/"stbapp" in it. Image and
    // hardware version strings follow the format of the examples in Infomir's
    // public JS API documentation.
    private static string QtWebKitAgent(int ver, string rev) =>
        "Mozilla/5.0 (QtEmbedded; U; Linux; C) AppleWebKit/533.3 (KHTML, like Gecko) MAG200 stbapp ver: " + ver.ToString(System.Globalization.CultureInfo.InvariantCulture) + " rev: " + rev + " Safari/533.3";

    public static readonly DeviceModel Mag250 = new(
        Id: "MAG250",
        ModelName: "MAG250",
        ModelExt: "MAG250",
        ImageVersion: "218",
        ImageVersionCurrent: "0.2.18-250",
        HardwareVersion: "1.7-BD-00",
        UserAgent: QtWebKitAgent(2, "250"),
        DefaultResolution: Resolution.Hd720);

    // The models below are offered as user-agent/model strings only (Phase 1).
    // Their image versions and user agents follow the MAG250 pattern and are
    // NOT taken from real boxes; they are refined in Phase 2 from observed
    // devices. A profile can override the user agent.
    public static readonly DeviceModel Mag322 = Newer("MAG322", Resolution.Hd1080);
    public static readonly DeviceModel Mag324 = Newer("MAG324", Resolution.Hd1080);
    public static readonly DeviceModel Mag420 = Newer("MAG420", Resolution.Hd1080);
    public static readonly DeviceModel Mag424 = Newer("MAG424", Resolution.Hd1080);
    public static readonly DeviceModel Mag524 = Newer("MAG524", Resolution.Hd1080);

    public static IReadOnlyList<DeviceModel> All { get; } = [Mag250, Mag322, Mag324, Mag420, Mag424, Mag524];

    public static DeviceModel Default => Mag250;

    public static DeviceModel? Find(string? id) =>
        All.FirstOrDefault(m => string.Equals(m.Id, id?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static DeviceModel Newer(string id, Resolution resolution)
    {
        var rev = id[3..];
        return new DeviceModel(
            Id: id,
            ModelName: id,
            ModelExt: id,
            ImageVersion: "218",
            ImageVersionCurrent: "0.2.18-" + rev,
            HardwareVersion: "1.0-BD-00",
            UserAgent: QtWebKitAgent(2, rev),
            DefaultResolution: resolution);
    }
}
