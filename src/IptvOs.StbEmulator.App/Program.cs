using Velopack;

namespace IptvOs.StbEmulator.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Must run first: Setup.exe and Update.exe start the app with their own
        // arguments on install, update and uninstall; Run() handles those and
        // exits before any window opens. In a normal start it applies an update
        // downloaded earlier ("Later"), except in automation runs.
        VelopackApp.Build()
            .SetAutoApplyOnStartup(!args.Contains("--automation", StringComparer.Ordinal))
            .Run();

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
