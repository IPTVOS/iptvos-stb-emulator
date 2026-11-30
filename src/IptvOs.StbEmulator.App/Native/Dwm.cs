using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace IptvOs.StbEmulator.App.Native;

/// <summary>Dark title bars, so the frame matches the dark box screen and settings.</summary>
internal static partial class Dwm
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19; // Windows 10 1809–1909
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20; // Windows 10 2004 and later
    private const int DWMWA_CAPTION_COLOR = 35; // Windows 11

    /// <summary>
    /// Asks for a dark title bar and, on Windows 11, a caption in
    /// <paramref name="caption"/>. Older Windows ignore what they do not know.
    /// </summary>
    public static void UseDarkTitleBar(Window window, System.Windows.Media.Color? caption = null)
    {
        void Apply()
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == 0)
            {
                return;
            }

            var on = 1;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int)) != 0)
            {
                _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref on, sizeof(int));
            }

            if (caption is { } c)
            {
                var colorRef = c.R | (c.G << 8) | (c.B << 16);
                _ = DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref colorRef, sizeof(int));
            }
        }

        if (new WindowInteropHelper(window).Handle != 0)
        {
            Apply();
        }
        else
        {
            window.SourceInitialized += (_, _) => Apply();
        }
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
