using System.Windows;
using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.App;

public partial class SettingsWindow : Window
{
    private readonly DeviceProfile _original;

    internal SettingsWindow(DeviceProfile profile)
    {
        InitializeComponent();
        _original = profile;
        NameBox.Text = profile.Name;
        PortalBox.Text = profile.PortalUrl;
        MacBox.Text = profile.Mac;
        SerialBox.Text = profile.SerialNumber;
        foreach (var m in DeviceModels.All)
        {
            ModelBox.Items.Add(m.Id);
        }

        ModelBox.SelectedItem = profile.DeviceModel.Id;
        ResolutionBox.Items.Add(string.Empty);
        foreach (var r in Resolution.Choices)
        {
            ResolutionBox.Items.Add(r.ToString());
        }

        ResolutionBox.Text = profile.Resolution;
        LanguageBox.Text = profile.Language;
        TimeZoneBox.Text = profile.TimeZone;
        UserAgentBox.Text = profile.UserAgent;
        Loaded += (_, _) => (PortalBox.Text.Length == 0 ? PortalBox : NameBox).Focus();
    }

    internal DeviceProfile? Result { get; private set; }

    private void OnRandomMac(object sender, RoutedEventArgs e) => MacBox.Text = DeviceProfile.CreateNew().Mac;

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var p = _original with
        {
            Name = NameBox.Text.Trim().Length > 0 ? NameBox.Text.Trim() : "Default",
            PortalUrl = PortalBox.Text.Trim(),
            Mac = MacAddress.TryParse(MacBox.Text, out var mac) ? mac.ToString() : MacBox.Text.Trim(),
            SerialNumber = SerialBox.Text.Trim(),
            Model = ModelBox.SelectedItem as string ?? DeviceModels.Default.Id,
            Resolution = ResolutionBox.Text.Trim(),
            Language = LanguageBox.Text.Trim().ToLowerInvariant(),
            TimeZone = TimeZoneBox.Text.Trim(),
            UserAgent = UserAgentBox.Text.Trim(),
        };
        var errors = p.Validate();
        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join(Environment.NewLine, errors);
            return;
        }

        Result = p;
        DialogResult = true;
    }
}
