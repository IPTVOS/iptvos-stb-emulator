namespace IptvOs.StbEmulator.Core;

/// <summary>
/// Command line of the app. Everything is optional; without arguments the app
/// opens the active profile from the user's settings.
/// </summary>
public sealed record CommandLineOptions
{
    /// <summary>Profile file to use instead of the user's settings (not saved back).</summary>
    public string? ProfilePath { get; init; }

    public string? PortalUrl { get; init; }

    public string? Mac { get; init; }

    public string? Model { get; init; }

    /// <summary>Open a local folder as the portal (served as https://fixture.iptvos.test/).</summary>
    public string? FixtureFolder { get; init; }

    public string? AutomationScript { get; init; }

    /// <summary>Where automation writes result.json, logs and screenshots.</summary>
    public string? OutputFolder { get; init; }

    /// <summary>WebView2 user data folder (cookies, local storage). Default: per user.</summary>
    public string? UserDataFolder { get; init; }

    /// <summary>mpv video output list, e.g. "gpu,null" on machines without a GPU.</summary>
    public string? MpvVideoOutput { get; init; }

    /// <summary>Start in developer mode: toolbar, status line and F12 developer tools.</summary>
    public bool DeveloperMode { get; init; }

    public static string Usage => """
        IptvOsStbEmulator [options]
          --profile <file>          use this profile file (JSON) instead of the saved settings
          --portal <url>            portal URL for this run
          --portal-env <NAME>       read the portal URL from environment variable NAME
          --mac <mac>               MAC address for this run
          --mac-env <NAME>          read the MAC address from environment variable NAME
          --model <id>              MAG250, MAG322, MAG324, MAG420, MAG424 or MAG524
          --fixture <folder>        open a local test portal from this folder
          --automation <file>       run an automation script and exit (0 = passed)
          --output <folder>         automation output (result.json, log, screenshots)
          --user-data <folder>      browser data folder (cookies, storage)
          --mpv-vo <list>           mpv video output, e.g. gpu,null
          --dev                     developer mode: toolbar, status line, F12 developer tools
        """;

    /// <param name="getEnv">Environment lookup (injected for tests).</param>
    public static CommandLineOptions Parse(IReadOnlyList<string> args, Func<string, string?>? getEnv = null)
    {
        getEnv ??= Environment.GetEnvironmentVariable;
        var o = new CommandLineOptions();
        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            string Next()
            {
                if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"{a} needs a value.");
                }

                return args[++i];
            }

            string FromEnv()
            {
                var name = Next();
                var value = getEnv(name);
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new ArgumentException($"Environment variable {name} is not set.");
                }

                return value.Trim();
            }

            o = a switch
            {
                "--profile" => o with { ProfilePath = Next() },
                "--portal" => o with { PortalUrl = Next() },
                "--portal-env" => o with { PortalUrl = FromEnv() },
                "--mac" => o with { Mac = Next() },
                "--mac-env" => o with { Mac = FromEnv() },
                "--model" => o with { Model = Next() },
                "--fixture" => o with { FixtureFolder = Next() },
                "--automation" => o with { AutomationScript = Next() },
                "--output" => o with { OutputFolder = Next() },
                "--user-data" => o with { UserDataFolder = Next() },
                "--mpv-vo" => o with { MpvVideoOutput = Next() },
                "--dev" => o with { DeveloperMode = true },
                _ => throw new ArgumentException($"Unknown option {a}."),
            };
        }

        return o;
    }

    /// <summary>The profile for this run: <paramref name="saved"/> with the command-line overrides.</summary>
    public DeviceProfile Apply(DeviceProfile saved)
    {
        var p = saved;
        if (PortalUrl is not null)
        {
            p = p with { PortalUrl = PortalUrl };
        }

        if (FixtureFolder is not null)
        {
            p = p with { PortalUrl = FixtureUrl };
        }

        if (Mac is not null)
        {
            p = p with { Mac = Mac };
        }

        if (Model is not null)
        {
            p = p with { Model = Model };
        }

        return p;
    }

    public const string FixtureHost = "fixture.iptvos.test";

    /// <summary>A second host for the fixture folder: a frame from another origin, which must get no box API.</summary>
    public const string FixtureForeignHost = "foreign.iptvos.test";

    public static readonly string FixtureUrl = "https://" + FixtureHost + "/index.html";
}
