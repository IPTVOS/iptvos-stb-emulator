using System.Runtime.InteropServices;

namespace IptvOs.StbEmulator.App.Native;

/// <summary>
/// A DirectComposition target on a window, with one visual that WebView2
/// draws into (<c>CoreWebView2CompositionController.RootVisualTarget</c>).
/// The target is created with topmost = TRUE, so DWM composes the page
/// above the child windows of that window, i.e. above the video window.
/// Only the calls the emulator needs are bound, through the vtable.
/// </summary>
internal sealed unsafe partial class DirectComposition : IDisposable
{
    // IDCompositionDevice
    private static readonly Guid IidDCompositionDevice = new("C37EA93A-E7AA-450D-B16F-9746CB0407F3");

    // IDCompositionDevice vtable: IUnknown (0-2), Commit 3, WaitForCommitCompletion 4,
    // GetFrameStatistics 5, CreateTargetForHwnd 6, CreateVisual 7.
    private const int SlotCommit = 3;
    private const int SlotCreateTargetForHwnd = 6;
    private const int SlotCreateVisual = 7;

    // IDCompositionTarget vtable: IUnknown (0-2), SetRoot 3.
    private const int SlotSetRoot = 3;

    private nint _device;
    private nint _target;
    private nint _visual;

    public DirectComposition(nint hwnd)
    {
        Check(DCompositionCreateDevice2(0, IidDCompositionDevice, out _device), "DCompositionCreateDevice2");

        nint target;
        Check(((delegate* unmanaged[Stdcall]<nint, nint, int, nint*, int>)VTable(_device, SlotCreateTargetForHwnd))(_device, hwnd, 1, &target), "CreateTargetForHwnd");
        _target = target;

        nint visual;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)VTable(_device, SlotCreateVisual))(_device, &visual), "CreateVisual");
        _visual = visual;

        Check(((delegate* unmanaged[Stdcall]<nint, nint, int>)VTable(_target, SlotSetRoot))(_target, _visual), "SetRoot");
        Commit();
    }

    /// <summary>The visual as a COM object, for <c>RootVisualTarget</c>.</summary>
    public object RootVisual => Marshal.GetObjectForIUnknown(_visual);

    public void Commit() =>
        Check(((delegate* unmanaged[Stdcall]<nint, int>)VTable(_device, SlotCommit))(_device), "Commit");

    public void Dispose()
    {
        Release(ref _visual);
        Release(ref _target);
        Release(ref _device);
    }

    private static nint VTable(nint comObject, int slot) => (*(nint**)comObject)[slot];

    private static void Release(ref nint p)
    {
        if (p != 0)
        {
            Marshal.Release(p);
            p = 0;
        }
    }

    private static void Check(int hr, string what)
    {
        if (hr < 0)
        {
            throw new InvalidOperationException($"DirectComposition {what} failed (HRESULT 0x{hr:X8}).", Marshal.GetExceptionForHR(hr));
        }
    }

    [LibraryImport("dcomp.dll")]
    private static partial int DCompositionCreateDevice2(nint renderingDevice, in Guid iid, out nint device);
}
