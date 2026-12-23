using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using IptvOs.StbEmulator.App.Native;
using IptvOs.StbEmulator.Core;
using IptvOs.StbEmulator.Core.Player;
using Microsoft.Web.WebView2.Core;

namespace IptvOs.StbEmulator.App.Portal;

/// <summary>
/// The box screen: one native window that holds the video window (libmpv,
/// bottom) and, above it through a topmost DirectComposition target, the
/// portal page (WebView2 visual hosting, transparent background).
/// See docs/adr/0001-stack.md, "Layer model".
/// </summary>
internal sealed class PortalSurface : HwndHost
{
    private const string SurfaceClass = "IptvOsStbSurface";
    private const string VideoClass = "IptvOsStbVideo";

    // Window procedures must stay alive as long as the classes exist.
    private static readonly Win32.WndProc DefProc = Win32.DefWindowProc;
    private static bool _classesRegistered;

    private readonly Resolution _screen;
    private nint _hwnd;
    private nint _video;
    private DirectComposition? _dcomp;
    private CoreWebView2CompositionController? _controller;
    private VideoRect _videoRect = VideoRect.FullScreen;
    private bool _trackingMouse;

    public PortalSurface(Resolution screen) => _screen = screen;

    public nint VideoWindow => _video;

    public CoreWebView2CompositionController? Controller => _controller;

    public CoreWebView2? WebView => _controller?.CoreWebView2;

    /// <summary>Creates the WebView2 inside the surface; call once the window exists.</summary>
    public async Task<CoreWebView2> CreateWebViewAsync(CoreWebView2Environment environment)
    {
        if (_hwnd == 0)
        {
            throw new InvalidOperationException("The surface window does not exist yet.");
        }

        _dcomp = new DirectComposition(_hwnd);
        var controller = await environment.CreateCoreWebView2CompositionControllerAsync(_hwnd);
        controller.RootVisualTarget = _dcomp.RootVisual;
        _dcomp.Commit();
        controller.DefaultBackgroundColor = Color.Transparent;
        controller.ShouldDetectMonitorScaleChanges = false;
        controller.CursorChanged += (_, _) => UpdateCursor();
        controller.IsVisible = true;
        _controller = controller;
        Layout();
        return controller.CoreWebView2;
    }

    public void SetVideoRect(VideoRect rect)
    {
        _videoRect = rect;
        Layout();
    }

    /// <summary>Keyboard focus to the page (WebView2 takes it from the surface).</summary>
    public void FocusPage()
    {
        if (_hwnd != 0)
        {
            Win32.SetFocus(_hwnd);
        }

        _controller?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
    }

    /// <summary>
    /// libmpv creates its own window inside the video window; keep it from
    /// taking mouse input meant for the page.
    /// </summary>
    public void DisableVideoChildren()
    {
        if (_video == 0)
        {
            return;
        }

        Win32.EnumChildWindows(_video, (child, _) =>
        {
            Win32.EnableWindow(child, false);
            return true;
        }, 0);
    }

    /// <summary>The surface position on screen in device pixels (for screenshots).</summary>
    public Win32.RECT ScreenRect()
    {
        Win32.GetWindowRect(_hwnd, out var r);
        return r;
    }

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        RegisterClasses();
        var instance = Win32.GetModuleHandle(null);
        _hwnd = Win32.CreateWindowEx(0, SurfaceClass, string.Empty,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_CLIPCHILDREN,
            0, 0, 1, 1, hwndParent.Handle, 0, instance, 0);
        if (_hwnd == 0)
        {
            throw new InvalidOperationException("CreateWindowEx (surface) failed: " + Marshal.GetLastPInvokeError());
        }

        // Disabled: mouse input over the video goes to the surface and from
        // there to the page.
        _video = Win32.CreateWindowEx(0, VideoClass, string.Empty,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_DISABLED | Win32.WS_CLIPSIBLINGS,
            0, 0, 1, 1, _hwnd, 0, instance, 0);
        if (_video == 0)
        {
            throw new InvalidOperationException("CreateWindowEx (video) failed: " + Marshal.GetLastPInvokeError());
        }

        return new HandleRef(this, _hwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        _controller?.Close();
        _controller = null;
        _dcomp?.Dispose();
        _dcomp = null;
        if (_video != 0)
        {
            Win32.DestroyWindow(_video);
            _video = 0;
        }

        Win32.DestroyWindow(hwnd.Handle);
        _hwnd = 0;
    }

    protected override nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        var m = (uint)msg;
        switch (m)
        {
            case Win32.WM_SIZE:
                Layout();
                break;
            case Win32.WM_SETFOCUS:
                _controller?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
                break;
            case Win32.WM_MOUSEACTIVATE:
                handled = true;
                return Win32.MA_ACTIVATE;
            case Win32.WM_SETCURSOR when Win32.LoWord(lParam) == Win32.HTCLIENT && _controller is not null:
                UpdateCursor();
                handled = true;
                return 1;
            case >= Win32.WM_MOUSEMOVE and <= Win32.WM_MOUSEHWHEEL:
            case Win32.WM_MOUSELEAVE:
                if (_controller is not null)
                {
                    ForwardMouse(m, wParam, lParam);
                    handled = true;
                    return 0;
                }

                break;
        }

        return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
    }

    private void ForwardMouse(uint msg, nint wParam, nint lParam)
    {
        var point = new Win32.POINT { X = Win32.LoWord(lParam), Y = Win32.HiWord(lParam) };
        uint mouseData = 0;
        switch (msg)
        {
            case Win32.WM_MOUSEWHEEL:
            case Win32.WM_MOUSEHWHEEL:
                // Wheel messages carry screen coordinates.
                Win32.ScreenToClient(_hwnd, ref point);
                mouseData = unchecked((uint)Win32.HiWord(wParam));
                break;
            case Win32.WM_XBUTTONDOWN:
            case Win32.WM_XBUTTONUP:
            case Win32.WM_XBUTTONDBLCLK:
                mouseData = unchecked((uint)Win32.HiWord(wParam));
                break;
            case Win32.WM_MOUSELEAVE:
                _trackingMouse = false;
                point = default;
                break;
            case Win32.WM_MOUSEMOVE when !_trackingMouse:
                var tme = new Win32.TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf<Win32.TRACKMOUSEEVENT>(), dwFlags = Win32.TME_LEAVE, hwndTrack = _hwnd };
                _trackingMouse = Win32.TrackMouseEvent(ref tme);
                break;
        }

        if (msg is Win32.WM_LBUTTONDOWN or Win32.WM_RBUTTONDOWN or Win32.WM_MBUTTONDOWN or Win32.WM_XBUTTONDOWN)
        {
            Win32.SetFocus(_hwnd);
            Win32.SetCapture(_hwnd);
        }
        else if (msg is Win32.WM_LBUTTONUP or Win32.WM_RBUTTONUP or Win32.WM_MBUTTONUP or Win32.WM_XBUTTONUP
                 && (Win32.LoWord(wParam) & 0x73) == 0 && Win32.GetCapture() == _hwnd)
        {
            Win32.ReleaseCapture();
        }

        var keys = (CoreWebView2MouseEventVirtualKeys)(Win32.LoWord(wParam) & 0xFFFF);
        if (msg is Win32.WM_MOUSEWHEEL or Win32.WM_MOUSEHWHEEL or Win32.WM_MOUSELEAVE)
        {
            keys = msg == Win32.WM_MOUSELEAVE ? CoreWebView2MouseEventVirtualKeys.None : keys;
        }

        _controller!.SendMouseInput((CoreWebView2MouseEventKind)msg, keys, mouseData, new Point(point.X, point.Y));
    }

    private void UpdateCursor()
    {
        if (_controller is null)
        {
            return;
        }

        var cursor = _controller.Cursor;
        Win32.SetCursor(cursor != 0 ? cursor : Win32.LoadCursor(0, Win32.IDC_ARROW));
    }

    private void Layout()
    {
        if (_hwnd == 0 || !Win32.GetClientRect(_hwnd, out var rc))
        {
            return;
        }

        var w = rc.Right - rc.Left;
        var h = rc.Bottom - rc.Top;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        if (_controller is not null)
        {
            _controller.Bounds = new Rectangle(0, 0, w, h);
            // One CSS pixel of the page is one pixel of the box screen, so the
            // portal sees window.innerWidth == the box resolution, as on a box.
            _controller.RasterizationScale = (double)w / _screen.Width;
        }

        var v = VideoLayout.ToPixels(_videoRect, new PixelRect(0, 0, w, h));
        Win32.SetWindowPos(_video, 0, v.X, v.Y, Math.Max(1, v.Width), Math.Max(1, v.Height),
            Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE | (v.IsEmpty ? Win32.SWP_HIDEWINDOW : Win32.SWP_SHOWWINDOW));
    }

    private static void RegisterClasses()
    {
        if (_classesRegistered)
        {
            return;
        }

        var instance = Win32.GetModuleHandle(null);
        var proc = Marshal.GetFunctionPointerForDelegate(DefProc);
        var black = Win32.GetStockObject(Win32.BLACK_BRUSH);
        foreach (var name in new[] { SurfaceClass, VideoClass })
        {
            var className = Marshal.StringToHGlobalUni(name); // kept for the process lifetime
            var wc = new Win32.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<Win32.WNDCLASSEX>(),
                style = Win32.CS_DBLCLKS,
                lpfnWndProc = proc,
                hInstance = instance,
                hCursor = Win32.LoadCursor(0, Win32.IDC_ARROW),
                hbrBackground = black,
                lpszClassName = className,
            };
            if (Win32.RegisterClassEx(ref wc) == 0)
            {
                throw new InvalidOperationException("RegisterClassEx failed: " + Marshal.GetLastPInvokeError());
            }
        }

        _classesRegistered = true;
    }
}
