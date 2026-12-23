using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.App;

/// <summary>
/// The on-screen remote. It never takes activation, so keyboard focus stays
/// in the portal page while its buttons are clicked.
/// </summary>
public partial class RemoteWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private readonly MainWindow _main;

    internal RemoteWindow(MainWindow main)
    {
        InitializeComponent();
        _main = main;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, GetWindowLongPtr(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
        };
    }

    private void OnButton(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse<RemoteButton>(tag, out var button))
        {
            _main.PressButton(button);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hwnd, int index);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
}
