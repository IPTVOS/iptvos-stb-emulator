using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IptvOs.StbEmulator.App.Native;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Input;
using IptvOs.StbEmulator.Core.Updates;

namespace IptvOs.StbEmulator.App;

internal enum SettingsPage
{
    Profiles,
    Portal,
    Device,
    Video,
    Remote,
    Updates,
    About,
}

/// <summary>
/// The settings: box profiles (portal, MAC, model, …), app options, updates
/// and about. Profiles are edited in memory; <see cref="ResultFile"/> and
/// <see cref="ResultSettings"/> carry what "Save and open" saved. The update
/// buttons act at once through the shared <see cref="Updater"/>.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly List<DeviceProfile> _profiles;
    private readonly ObservableCollection<ProfileRow> _rows = [];
    private readonly ProfileFile _file;
    private readonly AppSettings _settings;
    private readonly Updater? _updater;
    private readonly IReadOnlyList<Choice> _timeZones = SettingChoices.TimeZones();
    private int _selected = -1;
    private bool _filling;

    internal SettingsWindow(ProfileFile file, DeviceProfile? running, AppSettings settings, Updater? updater, SettingsPage page = SettingsPage.Profiles)
    {
        InitializeComponent();
        Dwm.UseDarkTitleBar(this, Color.FromRgb(0x0B, 0x0F, 0x17));
        _file = file;
        _settings = settings;
        _updater = updater;

        // The list as saved; a first start (or a run with only command-line
        // settings) begins with the running profile or a new one.
        _profiles = [.. file.Profiles];
        if (_profiles.Count == 0)
        {
            _profiles.Add(running ?? DeviceProfile.CreateNew());
        }

        var openName = running?.Name;
        foreach (var p in _profiles)
        {
            _rows.Add(new ProfileRow(p, p.Name == openName));
        }

        ProfileList.ItemsSource = _rows;
        foreach (var m in DeviceModels.All)
        {
            ModelBox.Items.Add(new Choice(m.Id, $"{m.Id}   ·   {m.DefaultResolution.Height}p"));
        }

        LanguageBox.ItemsSource = SettingChoices.Languages;
        TimeZoneBox.ItemsSource = _timeZones;
        WindowKeys.ItemsSource = KeyboardHelp.Window.Select(w => w.Help).ToList();
        RemoteKeysList.ItemsSource = KeyboardHelp.Remote;

        FullScreenToggle.IsChecked = settings.StartFullScreen;
        CheckOnStartToggle.IsChecked = settings.CheckForUpdatesOnStart;
        PreReleaseToggle.IsChecked = settings.IncludePreReleases;

        NavVersion.Text = "Version " + AppInfo.Version;
        AboutName.Text = ProductInfo.Name;
        AboutVersion.Text = "Version " + AppInfo.Version;
        AboutTagline.Text = ProductInfo.Tagline + ". It opens an IPTV portal the way a set-top box does, with the box's JavaScript API, remote keys and a video layer under the page.";
        AboutDisclaimer.Text = ProductInfo.Disclaimer;
        ShowUpdateState();

        var start = _profiles.FindIndex(p => p.Name == openName);
        if (start < 0)
        {
            start = Math.Max(0, _profiles.FindIndex(p => p.Name == file.ActiveProfile));
        }

        ProfileList.SelectedIndex = start;
        ShowPage(page);
        Loaded += (_, _) =>
        {
            if (page == SettingsPage.Portal)
            {
                PortalBox.Focus();
            }
        };
    }

    /// <summary>The saved profile list, its active profile being the one to open; null when only app settings changed.</summary>
    internal ProfileFile? ResultFile { get; private set; }

    internal AppSettings? ResultSettings { get; private set; }

    /// <summary>The user chose "Restart and update".</summary>
    internal bool RestartForUpdate { get; private set; }

    internal static IReadOnlyList<SettingsPage> AllPages { get; } = Enum.GetValues<SettingsPage>();

    internal void ShowPage(SettingsPage page)
    {
        var nav = page switch
        {
            SettingsPage.Portal => NavPortal,
            SettingsPage.Device => NavDevice,
            SettingsPage.Video => NavVideo,
            SettingsPage.Remote => NavRemote,
            SettingsPage.Updates => NavUpdates,
            SettingsPage.About => NavAbout,
            _ => NavProfiles,
        };
        if (nav.IsChecked == true)
        {
            OnNav(nav, new RoutedEventArgs());
        }
        else
        {
            nav.IsChecked = true; // runs OnNav
        }
    }

    private SettingsPage CurrentPage { get; set; }

    private DeviceProfile Selected => _profiles[_selected];

    private void OnNav(object sender, RoutedEventArgs e)
    {
        var (page, panel, title) = sender switch
        {
            _ when sender == NavPortal => (SettingsPage.Portal, PagePortal, "Portal"),
            _ when sender == NavDevice => (SettingsPage.Device, PageDevice, "Device"),
            _ when sender == NavVideo => (SettingsPage.Video, PageVideo, "Video and screen"),
            _ when sender == NavRemote => (SettingsPage.Remote, PageRemote, "Remote control"),
            _ when sender == NavUpdates => (SettingsPage.Updates, PageUpdates, "Updates"),
            _ when sender == NavAbout => (SettingsPage.About, PageAbout, "About"),
            _ => (SettingsPage.Profiles, PageProfiles, "Profiles"),
        };
        foreach (var p in new[] { PageProfiles, PagePortal, PageDevice, PageVideo, PageRemote, PageUpdates, PageAbout })
        {
            p.Visibility = p == panel ? Visibility.Visible : Visibility.Collapsed;
        }

        CurrentPage = page;
        PageTitle.Text = title;
        UpdateSubtitle();
        PageScroller.ScrollToTop();
    }

    private void UpdateSubtitle()
    {
        var name = _selected >= 0 && Selected.Name.Trim().Length > 0 ? Selected.Name.Trim() : "new profile";
        PageSubtitle.Text = CurrentPage switch
        {
            SettingsPage.Profiles => "Boxes you can open, each with its own portal and MAC address.",
            SettingsPage.Portal or SettingsPage.Device or SettingsPage.Video => "Profile: " + name,
            SettingsPage.Remote => "Keys of the box remote on your keyboard, and the window's own commands.",
            SettingsPage.Updates => "New versions come from GitHub and install when you restart.",
            _ => string.Empty,
        };
    }

    // ---- Profiles ----

    private void OnProfileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (ProfileList.SelectedIndex < 0)
        {
            return;
        }

        if (_selected >= 0 && _selected < _profiles.Count)
        {
            Capture();
        }

        _selected = ProfileList.SelectedIndex;
        Fill(Selected);
        DeleteButton.IsEnabled = _profiles.Count > 1;
        UpdateSubtitle();
    }

    private void OnNewProfile(object sender, RoutedEventArgs e)
    {
        Capture();
        var p = DeviceProfile.CreateNew() with { Name = ProfileFile.UniqueName("Box", _profiles.Select(x => x.Name)) };
        Add(p);
        ShowPage(SettingsPage.Portal);
        PortalBox.Focus();
    }

    private void OnDuplicateProfile(object sender, RoutedEventArgs e)
    {
        Capture();
        Add(Selected with { Name = ProfileFile.UniqueName(Selected.Name.Trim() + " copy", _profiles.Select(x => x.Name)) });
    }

    private void Add(DeviceProfile p)
    {
        _profiles.Add(p);
        _rows.Add(new ProfileRow(p, openNow: false));
        ProfileList.SelectedIndex = _profiles.Count - 1;
    }

    private void OnDeleteProfile(object sender, RoutedEventArgs e)
    {
        if (_profiles.Count <= 1)
        {
            return;
        }

        var name = Selected.Name.Trim();
        var answer = MessageBox.Show(this, $"Delete the profile \"{name}\"?", "Delete profile", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        var index = _selected;
        _selected = -1; // nothing to capture from the removed profile
        _profiles.RemoveAt(index);
        _rows.RemoveAt(index);
        ProfileList.SelectedIndex = Math.Min(index, _profiles.Count - 1);
    }

    /// <summary>Shows a profile in the fields of the Portal, Device and Video pages.</summary>
    private void Fill(DeviceProfile p)
    {
        _filling = true;
        try
        {
            NameBox.Text = p.Name;
            PortalBox.Text = p.PortalUrl;
            MacBox.Text = p.Mac;
            SerialBox.Text = p.SerialNumber;
            ModelBox.SelectedItem = ModelBox.Items.Cast<Choice>().FirstOrDefault(c => c.Value == p.DeviceModel.Id);
            FillResolutions(p.DeviceModel, p.Resolution);
            LanguageBox.Text = SettingChoices.LanguageLabel(p.Language);
            TimeZoneBox.Text = _timeZones.FirstOrDefault(z => z.Value == p.TimeZone)?.Label ?? p.TimeZone;
            UserAgentBox.Text = p.UserAgent;
            UpdatePlaceholders();
        }
        finally
        {
            _filling = false;
        }
    }

    private void FillResolutions(DeviceModel model, string value)
    {
        var items = new List<Choice> { new(string.Empty, $"Model default ({model.DefaultResolution})") };
        items.AddRange(Resolution.Choices.Select(r => new Choice(r.ToString(), $"{r}   ·   {r.Height}{(r.Height == 576 ? "i" : "p")}")));
        if (value.Length > 0 && !items.Any(c => c.Value == value))
        {
            items.Add(new Choice(value, value));
        }

        ResolutionBox.ItemsSource = items;
        ResolutionBox.SelectedItem = items.First(c => c.Value == value || (value.Length == 0 && c.Value.Length == 0));
    }

    /// <summary>Reads the fields back into the selected profile.</summary>
    private void Capture()
    {
        if (_selected < 0 || _selected >= _profiles.Count)
        {
            return;
        }

        var p = Selected with
        {
            Name = NameBox.Text.Trim(),
            PortalUrl = PortalBox.Text.Trim(),
            Mac = MacAddress.TryParse(MacBox.Text, out var mac) ? mac.ToString() : MacBox.Text.Trim(),
            SerialNumber = SerialBox.Text.Trim(),
            Model = (ModelBox.SelectedItem as Choice)?.Value ?? DeviceModels.Default.Id,
            Resolution = (ResolutionBox.SelectedItem as Choice)?.Value ?? string.Empty,
            Language = SettingChoices.LanguageValue(LanguageBox.Text),
            TimeZone = SettingChoices.TimeZoneValue(TimeZoneBox.Text),
            UserAgent = UserAgentBox.Text.Trim(),
        };
        _profiles[_selected] = p;
        _rows[_selected].Update(p);
    }

    private void OnProfileFieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_filling)
        {
            return;
        }

        Capture();
        UpdatePlaceholders();
        UpdateSubtitle();
        ErrorText.Text = string.Empty;
    }

    private void OnModelChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || ModelBox.SelectedItem is not Choice c || DeviceModels.Find(c.Value) is not { } model)
        {
            return;
        }

        var resolution = (ResolutionBox.SelectedItem as Choice)?.Value ?? string.Empty;
        _filling = true;
        try
        {
            FillResolutions(model, resolution);
        }
        finally
        {
            _filling = false;
        }

        Capture();
        UpdatePlaceholders();
    }

    /// <summary>Grey text in empty fields: the serial number and user agent used when they stay empty.</summary>
    private void UpdatePlaceholders()
    {
        SerialBox.Tag = MacAddress.TryParse(MacBox.Text, out var mac) ? DeviceProfile.DeriveSerialNumber(mac) : "Made from the MAC address";
        var model = (ModelBox.SelectedItem as Choice) is { } c ? DeviceModels.Find(c.Value) ?? DeviceModels.Default : DeviceModels.Default;
        UserAgentBox.Tag = model.UserAgent;
    }

    private void OnRandomMac(object sender, RoutedEventArgs e) => MacBox.Text = DeviceProfile.CreateNew().Mac;

    private void OnCopyMac(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(MacBox.Text.Trim());
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // the clipboard is busy; nothing to do
        }
    }

    private void OnLocalTimeZone(object sender, RoutedEventArgs e)
    {
        if (SettingChoices.LocalTimeZone() is { } iana)
        {
            TimeZoneBox.Text = _timeZones.FirstOrDefault(z => z.Value == iana)?.Label ?? iana;
        }
    }

    // ---- Save ----

    private AppSettings EditedSettings() => _settings with
    {
        StartFullScreen = FullScreenToggle.IsChecked == true,
        CheckForUpdatesOnStart = CheckOnStartToggle.IsChecked == true,
        IncludePreReleases = PreReleaseToggle.IsChecked == true,
    };

    /// <summary>The edited list, or null with the problems shown.</summary>
    private ProfileFile? EditedFile()
    {
        Capture();
        var file = _file with { ActiveProfile = Selected.Name, Profiles = [.. _profiles] };
        var errors = file.Validate();
        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join(Environment.NewLine, errors.Take(3)) + (errors.Count > 3 ? $"{Environment.NewLine}… and {errors.Count - 3} more." : string.Empty);
            return null;
        }

        return file;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var file = EditedFile();
        if (file is null)
        {
            return;
        }

        ResultFile = file;
        ResultSettings = EditedSettings();
        DialogResult = true;
    }

    // ---- Updates ----

    private void ShowUpdateState()
    {
        var mode = _updater?.Mode ?? UpdateMode.NotInstalled;
        CheckUpdatesButton.IsEnabled = mode == UpdateMode.Enabled;
        DownloadLink.Visibility = mode is UpdateMode.NotInstalled or UpdateMode.Portable ? Visibility.Visible : Visibility.Collapsed;
        if (_updater?.ReadyVersion is { } ready)
        {
            UpdateHeadline.Text = $"Version {ready} is ready";
            UpdateDetail.Text = "Restart the app to install it, or it installs the next time you start the app.";
            RestartButton.Visibility = Visibility.Visible;
        }
        else if (mode == UpdateMode.Enabled)
        {
            UpdateHeadline.Text = "Version " + AppInfo.Version;
            UpdateDetail.Text = "Updates are on.";
        }
        else
        {
            UpdateHeadline.Text = "Version " + AppInfo.Version;
            UpdateDetail.Text = UpdatePolicy.Explain(mode);
        }
    }

    private async void OnCheckForUpdates(object sender, RoutedEventArgs e)
    {
        if (_updater is null)
        {
            return;
        }

        CheckUpdatesButton.IsEnabled = false;
        UpdateHeadline.Text = "Checking for updates…";
        UpdateDetail.Text = string.Empty;
        var result = await _updater.CheckAndDownloadAsync(EditedSettings());
        CheckUpdatesButton.IsEnabled = true;
        if (result.State == UpdateState.Ready)
        {
            ShowUpdateState();
            return;
        }

        UpdateHeadline.Text = result.State switch
        {
            UpdateState.UpToDate => "You're up to date",
            UpdateState.Failed => "Could not check for updates",
            _ => "Version " + AppInfo.Version,
        };
        UpdateDetail.Text = result.Message;
    }

    private void OnRestartToUpdate(object sender, RoutedEventArgs e)
    {
        // Saves the profiles when they are complete; an unfinished first
        // profile does not stop the update.
        Capture();
        var file = _file with { ActiveProfile = Selected.Name, Profiles = [.. _profiles] };
        ResultFile = file.Validate().Count == 0 ? file : null;
        ResultSettings = EditedSettings();
        RestartForUpdate = true;
        DialogResult = true;
    }

    // ---- Links ----

    private void OnReleases(object sender, RoutedEventArgs e) => Open(ProductInfo.SourceCode.AbsoluteUri + "/releases");

    private void OnWebsite(object sender, RoutedEventArgs e) => Open(ProductInfo.Website.AbsoluteUri);

    private void OnSourceCode(object sender, RoutedEventArgs e) => Open(ProductInfo.SourceCode.AbsoluteUri);

    private void OnLicence(object sender, RoutedEventArgs e) => Open(ProductInfo.SourceCode.AbsoluteUri + "/blob/main/LICENSE");

    private void OnPrivacy(object sender, RoutedEventArgs e) => Open(ProductInfo.SourceCode.AbsoluteUri + "/blob/main/PRIVACY.md");

    private void OnNotices(object sender, RoutedEventArgs e) => Open(ProductInfo.SourceCode.AbsoluteUri + "/blob/main/THIRD_PARTY_NOTICES.md");

    private void OnIssues(object sender, RoutedEventArgs e) => Open(ProductInfo.SourceCode.AbsoluteUri + "/issues");

    private static void Open(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // no browser registered
        }
    }

    /// <summary>One entry of the profile list.</summary>
    private sealed class ProfileRow : INotifyPropertyChanged
    {
        public ProfileRow(DeviceProfile profile, bool openNow)
        {
            OpenNowVisibility = openNow ? Visibility.Visible : Visibility.Collapsed;
            Update(profile);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name { get; private set; } = string.Empty;

        public string Detail { get; private set; } = string.Empty;

        public Visibility OpenNowVisibility { get; }

        public void Update(DeviceProfile p)
        {
            Name = p.Name.Trim().Length > 0 ? p.Name.Trim() : "(no name)";
            var portal = Uri.TryCreate(p.PortalUrl, UriKind.Absolute, out var uri) ? uri.Host : "no portal yet";
            Detail = $"{portal}   ·   {p.DeviceModel.Id}   ·   {p.Mac}";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Detail)));
        }
    }
}
